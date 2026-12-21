using System.Net.Sockets;
using StockTicker.Shared.Protocol;

namespace StockTicker.Client.Network;

/// <summary>
/// Phần mạng của Client: kết nối tới server, gửi HELLO, nhận SNAPSHOT rồi UPDATE,
/// trả lời PING, phát hiện server im lặng quá lâu.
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

    public TimeSpan ConnectTimeout { get; init; } = TimeSpan.FromSeconds(5);
    /// <summary>Không nhận được gì (kể cả PING) trong khoảng này thì coi như mất kết nối.</summary>
    public TimeSpan ReceiveTimeout { get; init; } = TimeSpan.FromSeconds(15);

    private TcpClient? _tcp;
    private NetworkStream? _stream;
    private CancellationTokenSource? _cts;
    private Task? _receiveTask;
    private readonly SemaphoreSlim _sendLock = new(1, 1);

    public async Task<bool> ConnectAsync(string host, int port, string clientName, CancellationToken ct = default)
    {
        if (State is ConnectionState.Connected or ConnectionState.Connecting)
            throw new InvalidOperationException("Đang kết nối rồi");
        if (string.IsNullOrWhiteSpace(host) || port < 1 || port > 65535)
        {
            SetState(ConnectionState.Error, "IP hoặc port không hợp lệ");
            return false;
        }
        if (string.IsNullOrWhiteSpace(clientName)) clientName = Environment.MachineName;

        SetState(ConnectionState.Connecting, $"Đang kết nối tới {host}:{port}...");
        Store.Clear();
        _tcp = new TcpClient { NoDelay = true };

        using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct))
        {
            timeout.CancelAfter(ConnectTimeout);
            try
            {
                await _tcp.ConnectAsync(host, port, timeout.Token);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                CloseSocket();
                SetState(ConnectionState.Error, $"Hết thời gian kết nối ({ConnectTimeout.TotalSeconds:0}s)");
                return false;
            }
            catch (SocketException ex)
            {
                CloseSocket();
                SetState(ConnectionState.Error, $"Không kết nối được: {ex.SocketErrorCode}");
                return false;
            }
        }

        _stream = _tcp.GetStream();
        try
        {
            await SendAsync(Message.Hello(clientName), ct);
        }
        catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException)
        {
            CloseSocket();
            SetState(ConnectionState.Error, "Gửi HELLO thất bại: " + ex.Message);
            return false;
        }

        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        _receiveTask = Task.Run(() => ReceiveLoopAsync(token));
        SetState(ConnectionState.Connected, $"Đã kết nối {host}:{port}");
        return true;
    }

    private async Task ReceiveLoopAsync(CancellationToken token)
    {
        string reason = "Server đã đóng kết nối";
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
                await HandleMessageAsync(msg!, token);
                if (msg!.Type == MessageTypes.Bye)
                {
                    reason = "Server chủ động ngắt kết nối";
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
        SetState(ConnectionState.Disconnected, reason);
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

    /// <summary>Người dùng bấm Ngắt hoặc đóng form: gửi BYE rồi đóng socket.</summary>
    public async Task DisconnectAsync()
    {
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

        _cts?.Cancel();
        CloseSocket();
        if (_receiveTask != null)
        {
            try { await _receiveTask; } catch { /* vòng nhận đã tự xử lý lỗi */ }
            _receiveTask = null;
        }
        _cts?.Dispose();
        _cts = null;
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
        _sendLock.Dispose();
    }
}
