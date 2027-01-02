using System;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using StockTicker.Shared.Protocol;

namespace StockTicker.Server;

public class ClientSession : IAsyncDisposable
{
    private readonly TcpClient _client;
    private readonly NetworkStream _stream;
    private readonly Func<List<StockItem>> _getSnapshot;
    private readonly Func<long> _getSeq;
    private readonly Action<ClientSession> _onDisconnected;
    private readonly Channel<BaseMessage> _sendQueue = Channel.CreateUnbounded<BaseMessage>();
    private readonly CancellationTokenSource _cts = new();

    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private DateTime _lastActivityUtc = DateTime.UtcNow;
    private bool _disposed;

    public string Id { get; } = Guid.NewGuid().ToString("N")[..8];
    public string RemoteEndPoint { get; }
    public string ClientName { get; private set; } = "Unknown";

    public ClientSession(
        TcpClient client,
        Func<List<StockItem>> getSnapshot,
        Func<long> getSeq,
        Action<ClientSession> onDisconnected)
    {
        _client = client;
        _stream = client.GetStream();
        _getSnapshot = getSnapshot;
        _getSeq = getSeq;
        _onDisconnected = onDisconnected;
        RemoteEndPoint = client.Client.RemoteEndPoint?.ToString() ?? "Unknown";
    }

    public void Start()
    {
        _ = Task.Run(() => ReceiveLoopAsync(_cts.Token));
        _ = Task.Run(() => SendLoopAsync(_cts.Token));
        _ = Task.Run(() => HeartbeatLoopAsync(_cts.Token));
    }

    public void Enqueue(BaseMessage message)
    {
        if (!_disposed && message is not null)
        {
            _sendQueue.Writer.TryWrite(message);
        }
    }

    private async Task SendLoopAsync(CancellationToken ct)
    {
        try
        {
            await foreach (var message in _sendQueue.Reader.ReadAllAsync(ct))
            {
                await FrameWriter.WriteMessageAsync(_stream, message, ct);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            ServerLogger.Info($"[Client {Id}] SendLoop error: {ex.Message}");
        }
        finally
        {
            await DisposeAsync();
        }
    }

    private async Task HeartbeatLoopAsync(CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromSeconds(5), ct);

                var idle = DateTime.UtcNow - _lastActivityUtc;
                if (idle > TimeSpan.FromSeconds(15))
                {
                    ServerLogger.Info($"[Client {Id}] Timeout ({idle.TotalSeconds:F1}s khong phan hoi) -> ngat ket noi.");
                    Enqueue(new ByeMessage { Reason = "Heartbeat timeout" });
                    await DisposeAsync();
                    break;
                }

                Enqueue(new PingMessage());
            }
        }
        catch (OperationCanceledException) { }
    }

    private async Task ReceiveLoopAsync(CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                string? json = await FrameReader.ReadFrameAsync(_stream, ct);
                if (json is null)
                {
                    ServerLogger.Info($"[Client {Id}] Da dong ket noi sach.");
                    break;
                }

                _lastActivityUtc = DateTime.UtcNow;

                var validation = MessageValidator.ValidateJson(json);
                if (!validation.IsValid)
                {
                    ServerLogger.Info($"[Client {Id}] Du lieu khong hop le: {validation.ErrorMessage}");
                    Enqueue(new ErrorMessage
                    {
                        Code = "INVALID_MESSAGE",
                        Message = validation.ErrorMessage ?? "Invalid JSON message"
                    });
                    continue;
                }

                switch (validation.MessageType)
                {
                    case MessageTypes.Hello:
                        var hello = JsonSerializer.Deserialize<HelloMessage>(json, _jsonOptions);
                        if (hello is not null && !string.IsNullOrWhiteSpace(hello.ClientName))
                        {
                            ClientName = hello.ClientName;
                        }
                        ServerLogger.Info($"[Client {Id}] HELLO tu '{ClientName}' ({RemoteEndPoint}) -> gui SNAPSHOT.");
                        Enqueue(new SnapshotMessage
                        {
                            Seq = _getSeq(),
                            ServerTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                            Items = _getSnapshot()
                        });
                        break;

                    case MessageTypes.Ping:
                        Enqueue(new PongMessage());
                        break;

                    case MessageTypes.Pong:
                        // Da cap nhat _lastActivityUtc o tren
                        break;

                    case MessageTypes.Bye:
                        var bye = JsonSerializer.Deserialize<ByeMessage>(json, _jsonOptions);
                        ServerLogger.Info($"[Client {Id}] BYE: {bye?.Reason}");
                        return;

                    default:
                        Enqueue(new ErrorMessage
                        {
                            Code = "UNSUPPORTED_TYPE",
                            Message = $"Message type '{validation.MessageType}' khong duoc server ho tro."
                        });
                        break;
                }
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            ServerLogger.Info($"[Client {Id}] ReceiveLoop error: {ex.Message}");
        }
        finally
        {
            await DisposeAsync();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;

        _cts.Cancel();
        _sendQueue.Writer.TryComplete();

        try { _stream.Close(); } catch { }
        try { _client.Close(); } catch { }
        _cts.Dispose();

        _onDisconnected(this);
        await Task.CompletedTask;
    }
}
