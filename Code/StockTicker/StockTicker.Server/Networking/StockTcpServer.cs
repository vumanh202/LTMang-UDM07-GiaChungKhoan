
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using StockTicker.Server.Data;
using StockTicker.Shared.Protocol;

namespace StockTicker.Server.Networking;

/// <summary>
/// TCP Server phát dữ liệu chứng khoán đến nhiều Client.
/// Mỗi thông điệp gồm 4 byte độ dài Big Endian và JSON UTF-8.
/// </summary>
public sealed class StockTcpServer : IAsyncDisposable
{
    private const int DefaultMaxFrameSize = 65_536;

    private readonly MarketDataGenerator _generator;
    private readonly ConcurrentDictionary<TcpClient, ClientConnection> _clients = new();
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly int _maxFrameSize;
    private TcpListener? _listener;
    private CancellationTokenSource? _serverCts;
    private Task? _acceptTask;
    private Task? _broadcastTask;
    private long _sequence;
    private int _intervalMs = 500;
    private bool _disposed;

    public StockTcpServer(
        MarketDataGenerator generator,
        int port = 5000,
        int intervalMs = 500,
        int maxFrameSize = DefaultMaxFrameSize)
    {
        _generator = generator ?? throw new ArgumentNullException(nameof(generator));

        if (port is < 1 or > 65535)
            throw new ArgumentOutOfRangeException(nameof(port));

        if (intervalMs < 50)
            throw new ArgumentOutOfRangeException(nameof(intervalMs));

        if (maxFrameSize < 1024)
            throw new ArgumentOutOfRangeException(nameof(maxFrameSize));

        Port = port;
        _intervalMs = intervalMs;
        _maxFrameSize = maxFrameSize;
    }

    public int Port { get; }

    public int IntervalMs => Volatile.Read(ref _intervalMs);

    public int ClientCount => _clients.Count;

    public bool IsRunning => _listener != null && _serverCts != null;

    /// <summary>
    /// Khởi động TCP Server.
    /// </summary>
    public Task StartAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (IsRunning)
            throw new InvalidOperationException("Server đang chạy.");

        _serverCts = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken);

        _listener = new TcpListener(IPAddress.Any, Port);
        _listener.Start();

        CancellationToken token = _serverCts.Token;

        _acceptTask = AcceptClientsAsync(token);
        _broadcastTask = BroadcastUpdatesAsync(token);

        return Task.CompletedTask;
    }

    /// <summary>
    /// Thay đổi tần suất gửi dữ liệu khi Server đang chạy.
    /// </summary>
    public void SetUpdateInterval(int intervalMs)
    {
        if (intervalMs < 50 || intervalMs > 60_000)
        {
            throw new ArgumentOutOfRangeException(
                nameof(intervalMs),
                "Tần suất phải từ 50 đến 60000 ms.");
        }

        Volatile.Write(ref _intervalMs, intervalMs);
    }

    /// <summary>
    /// Thay đổi số lượng mã cổ phiếu đang mô phỏng.
    /// </summary>
    public void SetSymbolCount(int symbolCount)
    {
        _generator.SetSymbolCount(symbolCount);
    }

    /// <summary>
    /// Chấp nhận các kết nối Client mới.
    /// </summary>
    private async Task AcceptClientsAsync(CancellationToken cancellationToken)
    {
        if (_listener == null)
            return;

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                TcpClient client = await _listener.AcceptTcpClientAsync(
                    cancellationToken);

                client.NoDelay = true;

                var connection = new ClientConnection(client);

                if (!_clients.TryAdd(client, connection))
                {
                    connection.Dispose();
                    continue;
                }

                _ = HandleClientAsync(connection, cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            // Server đang dừng.
        }
        catch (ObjectDisposedException)
        {
            // Listener đã được đóng.
        }
        catch (SocketException) when (cancellationToken.IsCancellationRequested)
        {
            // Socket đóng khi Server dừng.
        }
    }

    /// <summary>
    /// Xử lý vòng đời và thông điệp của một Client.
    /// </summary>
    private async Task HandleClientAsync(
        ClientConnection connection,
        CancellationToken cancellationToken)
    {
        try
        {
            BaseMessage? firstMessage = await ReceiveMessageAsync(
                connection.Client,
                cancellationToken);

            if (firstMessage is not HelloMessage)
            {
                await SendMessageAsync(
                    connection,
                    new ErrorMessage
                    {
                        Code = "INVALID_HANDSHAKE",
                        Message = "Client phải gửi HELLO đầu tiên."
                    },
                    cancellationToken);

                return;
            }

            // Gửi dữ liệu ban đầu cho Client.
            var snapshot = new SnapshotMessage
            {
                Seq = Interlocked.Increment(ref _sequence),
                ServerTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                Items = _generator.GetSnapshot()
            };

            await SendMessageAsync(
                connection,
                snapshot,
                cancellationToken);

            // Tiếp tục nhận PING hoặc BYE từ Client.
            while (!cancellationToken.IsCancellationRequested)
            {
                BaseMessage? message = await ReceiveMessageAsync(
                    connection.Client,
                    cancellationToken);

                if (message == null)
                    break;

                switch (message.Type)
                {
                    case MessageTypes.Ping:
                        await SendMessageAsync(
                            connection,
                            new PongMessage(),
                            cancellationToken);
                        break;

                    case MessageTypes.Bye:
                        return;

                    default:
                        await SendMessageAsync(
                            connection,
                            new ErrorMessage
                            {
                                Code = "UNKNOWN_MESSAGE",
                                Message = "Loại thông điệp không được hỗ trợ."
                            },
                            cancellationToken);
                        break;
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Server đang dừng.
        }
        catch (IOException)
        {
            // Client bị ngắt kết nối.
        }
        catch (SocketException)
        {
            // Lỗi kết nối TCP.
        }
        catch (ObjectDisposedException)
        {
            // Kết nối đã được giải phóng.
        }
        finally
        {
            if (_clients.TryRemove(
                connection.Client,
                out ClientConnection? removedConnection))
            {
                removedConnection.Dispose();
            }
        }
    }

    /// <summary>
    /// Sinh và phát dữ liệu UPDATE định kỳ đến tất cả Client.
    /// </summary>
    private async Task BroadcastUpdatesAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                await Task.Delay(
                    IntervalMs,
                    cancellationToken);

                var update = new UpdateMessage
                {
                    Seq = Interlocked.Increment(ref _sequence),
                    ServerTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                    Items = _generator.UpdatePrices()
                };

                var tasks = _clients.Values
                    .Select(async connection =>
                    {
                        try
                        {
                            await SendMessageAsync(
                                connection,
                                update,
                                cancellationToken);
                        }
                        catch (OperationCanceledException)
                            when (cancellationToken.IsCancellationRequested)
                        {
                            throw;
                        }
                        catch (Exception)
                        {
                            if (_clients.TryRemove(
                                connection.Client,
                                out ClientConnection? removedConnection))
                            {
                                removedConnection.Dispose();
                            }
                        }
                    });

                await Task.WhenAll(tasks);
            }
        }
        catch (OperationCanceledException)
        {
            // Kết thúc vòng lặp khi Server dừng.
        }
    }

    /// <summary>
    /// Đọc một thông điệp length-prefixed JSON.
    /// </summary>
    private async Task<BaseMessage?> ReceiveMessageAsync(
        TcpClient client,
        CancellationToken cancellationToken)
    {
        NetworkStream stream = client.GetStream();

        byte[] header = new byte[4];

        bool hasHeader = await ReadExactlyAsync(
            stream,
            header,
            allowEndOfStream: true,
            cancellationToken);

        if (!hasHeader)
            return null;

        int length = BinaryPrimitives.ReadInt32BigEndian(header);

        if (length <= 0 || length > _maxFrameSize)
            throw new InvalidDataException("Kích thước thông điệp không hợp lệ.");

        byte[] payload = new byte[length];

        await ReadExactlyAsync(
            stream,
            payload,
            allowEndOfStream: false,
            cancellationToken);

        return JsonSerializer.Deserialize<BaseMessage>(
            payload,
            _jsonOptions);
    }

    /// <summary>
    /// Đọc đủ số byte cần thiết từ NetworkStream.
    /// </summary>
    private static async Task<bool> ReadExactlyAsync(
        NetworkStream stream,
        byte[] buffer,
        bool allowEndOfStream,
        CancellationToken cancellationToken)
    {
        int offset = 0;

        while (offset < buffer.Length)
        {
            int received = await stream.ReadAsync(
                buffer.AsMemory(offset),
                cancellationToken);

            if (received == 0)
            {
                if (allowEndOfStream && offset == 0)
                    return false;

                throw new EndOfStreamException(
                    "Kết nối bị đóng khi đang đọc thông điệp.");
            }

            offset += received;
        }

        return true;
    }

    /// <summary>
    /// Gửi một thông điệp theo định dạng length-prefixed JSON.
    /// </summary>
    private async Task SendMessageAsync(
        ClientConnection connection,
        BaseMessage message,
        CancellationToken cancellationToken)
    {
        byte[] json = JsonSerializer.SerializeToUtf8Bytes(
            message,
            message.GetType(),
            _jsonOptions);

        if (json.Length > _maxFrameSize)
            throw new InvalidDataException("Thông điệp vượt giới hạn.");

        byte[] frame = new byte[4 + json.Length];

        BinaryPrimitives.WriteInt32BigEndian(
            frame.AsSpan(0, 4),
            json.Length);

        json.CopyTo(frame.AsSpan(4));

        await connection.SendLock.WaitAsync(cancellationToken);

        try
        {
            await connection.Client.GetStream().WriteAsync(
                frame.AsMemory(),
                cancellationToken);
        }
        finally
        {
            connection.SendLock.Release();
        }
    }

    /// <summary>
    /// Dừng Server và giải phóng các kết nối.
    /// </summary>
    public async Task StopAsync()
    {
        CancellationTokenSource? cts = _serverCts;

        if (cts == null)
            return;

        _serverCts = null;

        cts.Cancel();
        _listener?.Stop();
        _listener = null;

        foreach (ClientConnection connection in _clients.Values)
        {
            connection.Dispose();
        }

        _clients.Clear();

        try
        {
            if (_acceptTask != null)
                await _acceptTask;

            if (_broadcastTask != null)
                await _broadcastTask;
        }
        catch (OperationCanceledException)
        {
            // Đã dừng Server.
        }

        _acceptTask = null;
        _broadcastTask = null;

        cts.Dispose();
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
            return;

        await StopAsync();
        _disposed = true;
    }

    /// <summary>
    /// Đại diện cho một kết nối Client và khóa gửi dữ liệu.
    /// </summary>
    private sealed class ClientConnection : IDisposable
    {
        public TcpClient Client { get; }

        public SemaphoreSlim SendLock { get; } = new(1, 1);

        public ClientConnection(TcpClient client)
        {
            Client = client;
        }

        public void Dispose()
        {
            Client.Dispose();
            SendLock.Dispose();
        }
    }
}
