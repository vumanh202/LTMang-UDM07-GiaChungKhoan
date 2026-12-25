using System.Net.Sockets;
using System.Text;

namespace StockServer;

/// <summary>
/// Phiên làm việc độc lập cho một client TCP.
/// Mỗi phiên sở hữu hàng đợi gửi riêng cùng cặp tác vụ đọc/ghi bất đồng bộ.
/// </summary>
public sealed class ClientSession
{
    private readonly record struct OutboundMessage(string Line, bool IsUpdate);

    public int Id { get; }
    public string RemoteEndPoint { get; }
    public bool IsSubscribed => _subscribed;
    public Task Completion { get; private set; } = Task.CompletedTask;

    private readonly TcpClient _tcpClient;
    private readonly NetworkStream _stream;
    private readonly Func<ClientSession, Task> _onHello;
    private readonly Action<int> _onDisconnected;

    private readonly Queue<OutboundMessage> _sendQueue = new();
    private readonly object _queueLock = new();
    private readonly SemaphoreSlim _queueSignal = new(0);
    private readonly CancellationTokenSource _cts = new();

    private volatile bool _subscribed;
    private bool _stopped;
    private int _disconnectNotified;
    private long _droppedUpdates;

    public ClientSession(
        int id,
        TcpClient tcpClient,
        Func<ClientSession, Task> onHello,
        Action<int> onDisconnected)
    {
        Id = id;
        _tcpClient = tcpClient;
        _tcpClient.NoDelay = true;
        _stream = tcpClient.GetStream();
        RemoteEndPoint = tcpClient.Client.RemoteEndPoint?.ToString() ?? "unknown";
        _onHello = onHello;
        _onDisconnected = onDisconnected;
    }

    public void MarkSubscribed() => _subscribed = true;

    public void Start()
    {
        Task readerTask = Task.Run(ReaderLoopAsync);
        Task writerTask = Task.Run(WriterLoopAsync);
        Completion = Task.WhenAll(readerTask, writerTask);
    }

    /// <summary>
    /// Đưa bản tin vào hàng đợi gửi riêng (thao tác bộ nhớ, không chặn bởi I/O mạng).
    /// Trả về false nếu phiên đã đóng.
    /// </summary>
    public bool Enqueue(string line, bool isUpdate)
    {
        long droppedNow = 0;
        bool disconnectOverflow = false;
        string normalized = Protocol.EnsureNewLine(line);

        lock (_queueLock)
        {
            if (_stopped)
            {
                return false;
            }

            bool enqueued = false;
            bool dequeued = false;

            if (_sendQueue.Count >= Protocol.MaxQueueSize)
            {
                if (isUpdate)
                {
                    if (!_sendQueue.Peek().IsUpdate)
                    {
                        // Bảo toàn bản tin điều khiển/SNAPSHOT ở đầu hàng đợi, bỏ UPDATE mới đến
                        _droppedUpdates++;
                        droppedNow = _droppedUpdates;
                    }
                    else
                    {
                        // Loại bỏ UPDATE cũ nhất để client chậm nhận giá mới gần thực tế hơn
                        _sendQueue.Dequeue();
                        dequeued = true;
                        _droppedUpdates++;
                        droppedNow = _droppedUpdates;
                        _sendQueue.Enqueue(new OutboundMessage(normalized, true));
                        enqueued = true;
                    }
                }
                else
                {
                    if (_sendQueue.Peek().IsUpdate)
                    {
                        _sendQueue.Dequeue();
                        dequeued = true;
                        _droppedUpdates++;
                        droppedNow = _droppedUpdates;
                        _sendQueue.Enqueue(new OutboundMessage(normalized, false));
                        enqueued = true;
                    }
                    else if (_sendQueue.Count >= Protocol.MaxQueueSize + Protocol.MaxControlQueueSlack)
                    {
                        // Ngắt kết nối nếu client gửi quá nhiều lệnh điều khiển nhưng không đọc phản hồi
                        disconnectOverflow = true;
                    }
                    else
                    {
                        _sendQueue.Enqueue(new OutboundMessage(normalized, false));
                        enqueued = true;
                    }
                }
            }
            else
            {
                _sendQueue.Enqueue(new OutboundMessage(normalized, isUpdate));
                enqueued = true;
            }

            // Chỉ Release khi tổng số phần tử trong hàng đợi tăng thêm 1 (giữ bất biến permit == item)
            if (enqueued && !dequeued)
            {
                _queueSignal.Release();
            }
        }

        if (droppedNow == 1 || (droppedNow > 0 && droppedNow % 50 == 0))
        {
            Console.Error.WriteLine($"[Client #{Id}] Slow consumer, dropped {droppedNow} UPDATE(s)");
        }

        if (disconnectOverflow)
        {
            Console.Error.WriteLine($"[Client #{Id}] Control queue overflow, disconnecting.");
            Stop();
            return false;
        }

        return true;
    }

    public void Stop()
    {
        lock (_queueLock)
        {
            if (_stopped)
            {
                return;
            }

            _stopped = true;
        }

        try { _cts.Cancel(); } catch { }
        try { _stream.Close(); } catch { }
        try { _tcpClient.Close(); } catch { }
    }

    private async Task ReaderLoopAsync()
    {
        byte[] buffer = new byte[1024];
        List<byte> lineBytes = new(128);

        try
        {
            while (!_cts.Token.IsCancellationRequested)
            {
                int bytesRead = await _stream.ReadAsync(buffer.AsMemory(), _cts.Token).ConfigureAwait(false);
                if (bytesRead == 0)
                {
                    break;
                }

                for (int i = 0; i < bytesRead; i++)
                {
                    byte b = buffer[i];
                    if (b == (byte)'\n')
                    {
                        if (lineBytes.Count > 0 && lineBytes[^1] == (byte)'\r')
                        {
                            lineBytes.RemoveAt(lineBytes.Count - 1);
                        }

                        string command = Encoding.UTF8.GetString(lineBytes.ToArray()).Trim();
                        lineBytes.Clear();

                        if (command == Protocol.CmdHello)
                        {
                            await _onHello(this).ConfigureAwait(false);
                        }
                        else if (command == Protocol.CmdPing)
                        {
                            Enqueue(Protocol.RespPong, isUpdate: false);
                        }
                        else if (command == Protocol.CmdQuit)
                        {
                            return;
                        }
                        else if (command.Length > 0)
                        {
                            Enqueue(Protocol.ErrUnknownCommand, isUpdate: false);
                        }
                    }
                    else
                    {
                        if (lineBytes.Count >= Protocol.MaxLineLength)
                        {
                            Console.Error.WriteLine($"[Client #{Id}] Line exceeded {Protocol.MaxLineLength} bytes, disconnecting.");
                            return;
                        }

                        lineBytes.Add(b);
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Kết thúc chủ động khi dừng phiên
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or SocketException)
        {
            // Client ngắt kết nối đột ngột
        }
        finally
        {
            Stop();
            NotifyDisconnected();
        }
    }

    private async Task WriterLoopAsync()
    {
        try
        {
            while (!_cts.Token.IsCancellationRequested)
            {
                await _queueSignal.WaitAsync(_cts.Token).ConfigureAwait(false);

                OutboundMessage message;
                lock (_queueLock)
                {
                    if (_sendQueue.Count == 0)
                    {
                        continue;
                    }

                    message = _sendQueue.Dequeue();
                }

                byte[] payload = Encoding.UTF8.GetBytes(message.Line);
                Task writeTask = _stream.WriteAsync(payload.AsMemory(), _cts.Token).AsTask();
                _ = writeTask.ContinueWith(static t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted);

                try
                {
                    await writeTask.WaitAsync(Protocol.SendTimeout, _cts.Token).ConfigureAwait(false);
                }
                catch (TimeoutException)
                {
                    Console.Error.WriteLine($"[Client #{Id}] Send timeout (> {Protocol.SendTimeout.TotalSeconds:0}s), disconnecting.");
                    break;
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Kết thúc chủ động khi dừng phiên
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or SocketException)
        {
            // Client đã đóng kết nối
        }
        finally
        {
            Stop();
            NotifyDisconnected();
        }
    }

    private void NotifyDisconnected()
    {
        if (Interlocked.Exchange(ref _disconnectNotified, 1) == 0)
        {
            _onDisconnected(Id);
        }
    }
}
