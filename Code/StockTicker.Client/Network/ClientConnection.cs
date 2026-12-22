using System.Net.Sockets;
using StockTicker.Shared.Protocol;

namespace StockTicker.Client.Network;

/// <summary>
/// Phần mạng của Client: kết nối tới server, gửi HELLO, nhận SNAPSHOT rồi UPDATE,
/// trả lời PING, phát hiện server im lặng quá lâu, tự kết nối lại khi mất kết nối.
/// Lưu ý cho phần GUI: các event được gọi từ luồng nền, GUI phải dùng Invoke/BeginInvoke
/// trước khi đụng tới control.
/// </summary>
public sealed class ClientConnection : IAsyncDisposable
{
    public event Action<ConnectionState, string>? StateChanged;
    public event Action<IReadOnlyList<StockQuote>>? SnapshotReceived;
    public event Action<IReadOnlyList<StockQuote>>? UpdateReceived;
    public event Action<string>? ServerError;
    public event Action<string>? Log;

    public ConnectionState State { get; private set; } = ConnectionState.Disconnected;
    public MarketDataStore Store { get; } = new();
    public ClientStats Stats { get; } = new();

    public TimeSpan ConnectTimeout { get; init; } = TimeSpan.FromSeconds(5);
    /// <summary>Không nhận được gì (kể cả PING) trong khoảng này thì coi như mất kết nối.</summary>
    public TimeSpan ReceiveTimeout { get; init; } = TimeSpan.FromSeconds(15);

    /// <summary>Mất kết nối giữa chừng thì tự kết nối lại (lỗi ngay lần kết nối đầu thì không).</summary>
    public bool AutoReconnect { get; init; } = true;
    /// <summary>Thời gian chờ trước mỗi lần thử lại; hết danh sách thì dùng mãi giá trị cuối.</summary>
    public TimeSpan[] ReconnectDelays { get; init; } =
        { TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(8) };
    /// <summary>0 = thử lại đến khi người dùng bấm Ngắt.</summary>
    public int MaxReconnectAttempts { get; init; } = 0;

    public string Host { get; private set; } = "";
    public int Port { get; private set; }
    public string ClientName { get; private set; } = "";

    private TcpClient? _tcp;
    private NetworkStream? _stream;
    private CancellationTokenSource? _connCts;      // của 1 lần kết nối
    private CancellationTokenSource? _sessionCts;   // từ lúc bấm Kết nối tới lúc bấm Ngắt
    private Task? _receiveTask;
    private Task? _reconnectTask;
    private readonly SemaphoreSlim _sendLock = new(1, 1);

    public async Task<bool> ConnectAsync(string host, int port, string clientName, CancellationToken ct = default)
    {
        if (State is ConnectionState.Connected or ConnectionState.Connecting or ConnectionState.Reconnecting)
            throw new InvalidOperationException("Đang kết nối rồi");
        if (string.IsNullOrWhiteSpace(host) || port < 1 || port > 65535)
        {
            SetState(ConnectionState.Error, "IP hoặc port không hợp lệ");
            return false;
        }

        Host = host.Trim();
        Port = port;
        ClientName = string.IsNullOrWhiteSpace(clientName) ? Environment.MachineName : clientName.Trim();
        Store.Clear();
        Stats.Reset();
        _sessionCts?.Dispose();
        _sessionCts = new CancellationTokenSource();

        SetState(ConnectionState.Connecting, $"Đang kết nối tới {Host}:{Port}...");
        string? error = await TryOpenAsync(ct);
        if (error != null)
        {
            SetState(ConnectionState.Error, error);
            return false;
        }
        SetState(ConnectionState.Connected, $"Đã kết nối {Host}:{Port}");
        return true;
    }

    /// <summary>Mở TCP, gửi HELLO, chạy vòng nhận. Trả về null nếu thành công, ngược lại là câu báo lỗi.</summary>
    private async Task<string?> TryOpenAsync(CancellationToken ct)
    {
        _tcp = new TcpClient { NoDelay = true };
        using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct))
        {
            timeout.CancelAfter(ConnectTimeout);
            try
            {
                await _tcp.ConnectAsync(Host, Port, timeout.Token);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                CloseSocket();
                return $"Hết thời gian kết nối ({ConnectTimeout.TotalSeconds:0}s)";
            }
            catch (SocketException ex)
            {
                CloseSocket();
                return $"Không kết nối được: {ex.SocketErrorCode}";
            }
        }

        _stream = _tcp.GetStream();
        try
        {
            await SendAsync(Message.Hello(ClientName), ct);
        }
        catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException)
        {
            CloseSocket();
            return "Gửi HELLO thất bại: " + ex.Message;
        }

        _connCts?.Dispose();
        _connCts = new CancellationTokenSource();
        var token = _connCts.Token;
        _receiveTask = Task.Run(() => ReceiveLoopAsync(token));
        return null;
    }

    private async Task ReceiveLoopAsync(CancellationToken token)
    {
        string reason = "Server đã đóng kết nối";
        bool serverSaidBye = false;
        try
        {
            while (!token.IsCancellationRequested)
            {
                byte[]? payload;
                using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(token))
                {
                    timeout.CancelAfter(ReceiveTimeout);
                    try
                    {
                        payload = await FrameIO.ReadFrameAsync(_stream!, timeout.Token);
                    }
                    catch (OperationCanceledException) when (!token.IsCancellationRequested)
                    {
                        reason = $"Server không phản hồi quá {ReceiveTimeout.TotalSeconds:0}s";
                        break;
                    }
                }

                if (payload == null) break;   // server đóng kết nối

                if (!Message.TryParse(payload, out var msg, out var error))
                {
                    // frame đã nhận đủ nên chỉ bỏ qua message này, kết nối vẫn dùng tiếp được
                    WriteLog("Bỏ qua message lỗi: " + error);
                    continue;
                }
                if (msg!.Type is MessageTypes.Snapshot or MessageTypes.Update)
                    Stats.Record(payload.Length + 4, msg.ServerTime, Message.NowMs());

                await HandleMessageAsync(msg, token);
                if (msg.Type == MessageTypes.Bye)
                {
                    reason = "Server chủ động ngắt kết nối";
                    serverSaidBye = true;
                    break;
                }
            }
        }
        catch (InvalidDataException ex)
        {
            // độ dài frame sai thì không biết frame sau bắt đầu ở đâu -> phải ngắt
            reason = "Dữ liệu không hợp lệ, ngắt kết nối: " + ex.Message;
        }
        catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException)
        {
            if (token.IsCancellationRequested) return;   // do mình chủ động ngắt
            reason = "Mất kết nối: " + ex.Message;
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (token.IsCancellationRequested) return;
        CloseSocket();
        WriteLog(reason);

        var session = _sessionCts;
        if (AutoReconnect && !serverSaidBye && session is { IsCancellationRequested: false })
        {
            _reconnectTask = Task.Run(() => ReconnectLoopAsync(reason, session.Token));
        }
        else
        {
            SetState(ConnectionState.Disconnected, reason);
        }
    }

    private async Task ReconnectLoopAsync(string reason, CancellationToken session)
    {
        int attempt = 0;
        while (!session.IsCancellationRequested)
        {
            attempt++;
            if (MaxReconnectAttempts > 0 && attempt > MaxReconnectAttempts)
            {
                SetState(ConnectionState.Disconnected, $"{reason}. Đã thử kết nối lại {MaxReconnectAttempts} lần không được");
                return;
            }

            var delay = ReconnectDelays.Length == 0 ? TimeSpan.FromSeconds(2)
                : ReconnectDelays[Math.Min(attempt - 1, ReconnectDelays.Length - 1)];
            SetState(ConnectionState.Reconnecting, $"{reason}. Thử kết nối lại lần {attempt} sau {delay.TotalSeconds:0.#}s...");
            try
            {
                await Task.Delay(delay, session);
            }
            catch (OperationCanceledException)
            {
                return;   // người dùng bấm Ngắt trong lúc chờ
            }

            string? error = await TryOpenAsync(session);
            if (session.IsCancellationRequested)
            {
                CloseSocket();
                return;
            }
            if (error == null)
            {
                // server sẽ gửi SNAPSHOT mới sau HELLO, bảng giá được nạp lại từ đầu
                WriteLog($"Kết nối lại thành công sau {attempt} lần thử");
                SetState(ConnectionState.Connected, $"Đã kết nối lại {Host}:{Port}");
                return;
            }
            WriteLog($"Lần thử {attempt} thất bại: {error}");
        }
    }

    private async Task HandleMessageAsync(Message msg, CancellationToken token)
    {
        switch (msg.Type)
        {
            case MessageTypes.Snapshot:
                if (!IsValidData(msg, out var e1)) { WriteLog("Bỏ qua SNAPSHOT: " + e1); return; }
                Store.ApplySnapshot(msg.Seq!.Value, msg.Items!);
                WriteLog($"Nhận SNAPSHOT seq={msg.Seq} gồm {msg.Items!.Count} mã");
                SnapshotReceived?.Invoke(msg.Items);
                break;

            case MessageTypes.Update:
                if (!IsValidData(msg, out var e2)) { WriteLog("Bỏ qua UPDATE: " + e2); return; }
                var result = Store.ApplyUpdate(msg.Seq!.Value, msg.Items!);
                if (result == UpdateResult.AppliedWithGap)
                    WriteLog($"Thiếu bản cập nhật trước seq={msg.Seq}");
                if (result is UpdateResult.Applied or UpdateResult.AppliedWithGap)
                    UpdateReceived?.Invoke(msg.Items!);
                else
                    WriteLog($"Bỏ qua UPDATE seq={msg.Seq} ({result})");
                break;

            case MessageTypes.Ping:
                await SendAsync(Message.Pong(msg.ServerTime), token);
                break;

            case MessageTypes.Error:
                WriteLog($"Server báo lỗi {msg.Code}: {msg.Text}");
                ServerError?.Invoke($"{msg.Code}: {msg.Text}");
                break;

            case MessageTypes.Bye:
                break;

            default:
                WriteLog("Bỏ qua loại message không biết: " + msg.Type);
                break;
        }
    }

    /// <summary>Kiểm tra SNAPSHOT/UPDATE trước khi đưa vào bảng giá.</summary>
    private static bool IsValidData(Message msg, out string error)
    {
        error = "";
        if (msg.Seq is null or < 0) { error = "thiếu seq"; return false; }
        if (msg.Items == null) { error = "thiếu items"; return false; }
        foreach (var q in msg.Items)
        {
            if (q == null || string.IsNullOrWhiteSpace(q.Symbol) || q.Symbol.Length > 10)
            { error = "mã chứng khoán không hợp lệ"; return false; }
            if (q.Price <= 0) { error = $"giá của {q.Symbol} không hợp lệ ({q.Price})"; return false; }
            if (q.UpdatedAt <= 0) { error = $"thời gian của {q.Symbol} không hợp lệ"; return false; }
        }
        return true;
    }

    private async Task SendAsync(Message msg, CancellationToken ct)
    {
        var stream = _stream ?? throw new InvalidOperationException("Chưa kết nối");
        await _sendLock.WaitAsync(ct);
        try
        {
            await FrameIO.WriteAsync(stream, msg, ct);
        }
        finally
        {
            _sendLock.Release();
        }
    }

    /// <summary>Người dùng bấm Ngắt hoặc đóng form: dừng kết nối lại, gửi BYE rồi đóng socket.</summary>
    public async Task DisconnectAsync()
    {
        _sessionCts?.Cancel();   // dừng vòng kết nối lại nếu đang chạy

        if (_stream != null && State == ConnectionState.Connected)
        {
            try
            {
                using var t = new CancellationTokenSource(TimeSpan.FromSeconds(1));
                await SendAsync(Message.Bye(), t.Token);
            }
            catch (Exception ex) when (ex is IOException or SocketException or OperationCanceledException or ObjectDisposedException)
            {
                // server đã mất thì bỏ qua, vẫn đóng socket bình thường
            }
        }

        _connCts?.Cancel();
        CloseSocket();
        foreach (var task in new[] { _receiveTask, _reconnectTask })
        {
            if (task == null) continue;
            try { await task; } catch { /* lỗi đã được xử lý bên trong */ }
        }
        _receiveTask = null;
        _reconnectTask = null;
        _connCts?.Dispose();
        _connCts = null;
        SetState(ConnectionState.Disconnected, "Đã ngắt kết nối");
    }

    private void CloseSocket()
    {
        try { _stream?.Dispose(); } catch { }
        try { _tcp?.Dispose(); } catch { }
        _stream = null;
        _tcp = null;
    }

    private void SetState(ConnectionState state, string message)
    {
        State = state;
        StateChanged?.Invoke(state, message);
    }

    private void WriteLog(string text) => Log?.Invoke($"{DateTime.Now:HH:mm:ss.fff} {text}");

    public async ValueTask DisposeAsync()
    {
        await DisconnectAsync();
        _sessionCts?.Dispose();
        _sendLock.Dispose();
    }
}
