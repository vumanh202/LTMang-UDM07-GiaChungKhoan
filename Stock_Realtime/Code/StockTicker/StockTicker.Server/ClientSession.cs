using System;
using System.IO;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using StockTicker.Shared;

namespace StockTicker.Server
{
    public class ClientSession : IAsyncDisposable
    {
        private readonly TcpClient _tcpClient;
        private readonly NetworkStream _stream;
        private readonly Func<StockItem[]> _getSnapshot;
        private readonly Action<ClientSession> _onDisconnected;
        private readonly Channel<byte[]> _sendQueue;
        private readonly CancellationTokenSource _cts = new();

        private readonly TimeSpan _heartbeatInterval = TimeSpan.FromSeconds(5);
        private readonly TimeSpan _timeout = TimeSpan.FromSeconds(15);
        private long _lastActivityUtcTicks;

        public string SessionId { get; } = Guid.NewGuid().ToString("N")[..8];
        public string ClientName { get; private set; } = "Unknown";
        public bool IsHandshakeDone { get; private set; }
        public string RemoteEndPoint => _tcpClient.Client.RemoteEndPoint?.ToString() ?? "Unknown";

        private Task? _receiveTask;
        private Task? _sendTask;
        private Task? _heartbeatTask;
        private int _disposed;

        public ClientSession(
            TcpClient tcpClient,
            Func<StockItem[]> getSnapshot,
            Action<ClientSession> onDisconnected)
        {
            _tcpClient = tcpClient;
            _stream = tcpClient.GetStream();
            _getSnapshot = getSnapshot;
            _onDisconnected = onDisconnected;
            _lastActivityUtcTicks = DateTime.UtcNow.Ticks;

            _sendQueue = Channel.CreateBounded<byte[]>(new BoundedChannelOptions(200)
            {
                SingleReader = true,
                SingleWriter = false,
                FullMode = BoundedChannelFullMode.DropOldest
            });
        }

        public void Start()
        {
            _receiveTask = Task.Run(() => ReceiveLoopAsync(_cts.Token));
            _sendTask = Task.Run(() => SendLoopAsync(_cts.Token));
            _heartbeatTask = Task.Run(() => HeartbeatLoopAsync(_cts.Token));
        }

        public void EnqueueFrame(byte[] frame)
        {
            if (_disposed == 1 || !IsHandshakeDone) return;
            _sendQueue.Writer.TryWrite(frame);
        }

        private void SendError(string code, string message)
        {
            if (_disposed == 1) return;
            var err = new MessageEnvelope
            {
                type = MessageTypes.Error,
                serverTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                code = code,
                message = message
            };
            _sendQueue.Writer.TryWrite(MessageFramer.EncodeFrame(err));
            ServerLogger.Warn($"[{SessionId}] Gui ERROR ({code}): {message}");
        }

        private void MarkActivity()
        {
            Interlocked.Exchange(ref _lastActivityUtcTicks, DateTime.UtcNow.Ticks);
        }

        private async Task HeartbeatLoopAsync(CancellationToken ct)
        {
            try
            {
                while (!ct.IsCancellationRequested)
                {
                    await Task.Delay(_heartbeatInterval, ct);

                    var lastActivity = new DateTime(Interlocked.Read(ref _lastActivityUtcTicks), DateTimeKind.Utc);
                    if (DateTime.UtcNow - lastActivity > _timeout)
                    {
                        ServerLogger.Warn($"[{SessionId}] Client '{ClientName}' timeout > 15s -> Dong phien.");
                        break;
                    }

                    var ping = new MessageEnvelope
                    {
                        type = MessageTypes.Ping,
                        serverTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
                    };
                    _sendQueue.Writer.TryWrite(MessageFramer.EncodeFrame(ping));
                }
            }
            catch (OperationCanceledException) { }
            finally
            {
                await DisposeAsync();
            }
        }

        private async Task ReceiveLoopAsync(CancellationToken ct)
        {
            try
            {
                while (!ct.IsCancellationRequested)
                {
                    MessageEnvelope? msg = await MessageFramer.ReadMessageAsync(_stream, ct);
                    if (msg == null)
                    {
                        ServerLogger.Info($"[{SessionId}] Client '{ClientName}' da dong ket noi.");
                        break;
                    }

                    MarkActivity();

                    // Validation: loai message khong duoc rong
                    if (string.IsNullOrWhiteSpace(msg.type))
                    {
                        SendError("INVALID_TYPE", "Thieu truong 'type'.");
                        continue;
                    }

                    switch (msg.type)
                    {
                        case MessageTypes.Hello:
                            if (IsHandshakeDone)
                            {
                                SendError("DUPLICATE_HELLO", "Da hoan tat HELLO truoc do.");
                                continue;
                            }
                            if (string.IsNullOrWhiteSpace(msg.clientName) || string.IsNullOrWhiteSpace(msg.version))
                            {
                                SendError("MISSING_FIELDS", "HELLO yeu cau 'clientName' va 'version'.");
                                continue;
                            }

                            ClientName = msg.clientName.Trim();
                            IsHandshakeDone = true;

                            var snapshot = new MessageEnvelope
                            {
                                type = MessageTypes.Snapshot,
                                seq = 0,
                                serverTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                                items = _getSnapshot()
                            };
                            _sendQueue.Writer.TryWrite(MessageFramer.EncodeFrame(snapshot));
                            ServerLogger.Info($"[{SessionId}] HELLO tu '{ClientName}' v{msg.version} ({RemoteEndPoint}) -> Da gui SNAPSHOT.");
                            break;

                        case MessageTypes.Pong:
                            // Da cap nhat MarkActivity() o tren
                            break;

                        case MessageTypes.Ping:
                            var pong = new MessageEnvelope
                            {
                                type = MessageTypes.Pong,
                                serverTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
                            };
                            _sendQueue.Writer.TryWrite(MessageFramer.EncodeFrame(pong));
                            break;

                        case MessageTypes.Bye:
                            ServerLogger.Info($"[{SessionId}] Client '{ClientName}' gui BYE.");
                            return;

                        default:
                            SendError("UNKNOWN_TYPE", $"Loai message khong ho tro: {msg.type}");
                            break;
                    }
                }
            }
            catch (InvalidDataException ex)
            {
                SendError("INVALID_FRAME", ex.Message);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                ServerLogger.Error($"[{SessionId}] Loi nhan du lieu: {ex.Message}");
            }
            finally
            {
                await DisposeAsync();
            }
        }

        private async Task SendLoopAsync(CancellationToken ct)
        {
            try
            {
                await foreach (byte[] frame in _sendQueue.Reader.ReadAllAsync(ct))
                {
                    await _stream.WriteAsync(frame, ct);
                    await _stream.FlushAsync(ct);
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                ServerLogger.Error($"[{SessionId}] Loi gui du lieu: {ex.Message}");
            }
            finally
            {
                await DisposeAsync();
            }
        }

        public async ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 1) return;

            _cts.Cancel();
            _sendQueue.Writer.TryComplete();

            try { _stream.Dispose(); } catch { }
            try { _tcpClient.Close(); _tcpClient.Dispose(); } catch { }

            _onDisconnected(this);
            _cts.Dispose();
            await Task.CompletedTask;
        }
    }
}
