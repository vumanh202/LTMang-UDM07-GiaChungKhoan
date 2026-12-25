using System.Net;
using System.Net.Sockets;

namespace StockServer;

/// <summary>
/// Máy chủ TCP bất đồng bộ (TcpListener async).
/// Quản lý nhiều ClientSession độc lập và phát bản tin UPDATE theo chu kỳ tick.
/// </summary>
public sealed class ServerHost
{
    private readonly IPAddress _ip;
    private readonly int _port;
    private readonly int _tickIntervalMs;

    private readonly StockMarket _market = new();
    private readonly Dictionary<int, ClientSession> _clients = new();
    private readonly object _clientsLock = new();
    private readonly object _broadcastLock = new();

    private int _nextClientId;

    public ServerHost(IPAddress ip, int port, int tickIntervalMs)
    {
        _ip = ip;
        _port = port;

        if (tickIntervalMs < Protocol.MinTickIntervalMs)
        {
            Console.WriteLine($"[Server] tick_ms={tickIntervalMs} is below minimum; clamped to {Protocol.MinTickIntervalMs}ms.");
            _tickIntervalMs = Protocol.MinTickIntervalMs;
        }
        else
        {
            _tickIntervalMs = tickIntervalMs;
        }
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        TcpListener listener = new(_ip, _port);
        listener.Start();
        Console.WriteLine($"[Server] Listening on {_ip}:{_port} | tick = {_tickIntervalMs}ms");

        Task acceptTask = AcceptLoopAsync(listener, cancellationToken);
        Task broadcastTask = BroadcastLoopAsync(cancellationToken);

        try
        {
            await Task.WhenAll(acceptTask, broadcastTask).ConfigureAwait(false);
        }
        finally
        {
            try { listener.Stop(); } catch { }

            List<ClientSession> remaining;
            lock (_clientsLock)
            {
                remaining = new List<ClientSession>(_clients.Values);
                _clients.Clear();
            }

            List<Task> completions = new(remaining.Count);
            foreach (ClientSession session in remaining)
            {
                session.Stop();
                completions.Add(session.Completion);
            }

            if (completions.Count > 0)
            {
                try
                {
                    await Task.WhenAll(completions).WaitAsync(Protocol.ShutdownTimeout).ConfigureAwait(false);
                }
                catch
                {
                    // Quá thời gian chờ thoát gọn
                }
            }

            Console.WriteLine("[Server] Stopped cleanly.");
        }
    }

    private async Task AcceptLoopAsync(TcpListener listener, CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                TcpClient tcpClient = await listener.AcceptTcpClientAsync(token).ConfigureAwait(false);
                int id = Interlocked.Increment(ref _nextClientId);

                ClientSession session = new(
                    id,
                    tcpClient,
                    HandleClientHelloAsync,
                    OnClientDisconnected);

                lock (_clientsLock)
                {
                    _clients[id] = session;
                }

                Console.WriteLine($"[Client #{id}] Connected from {session.RemoteEndPoint}");
                session.Start();
            }
        }
        catch (OperationCanceledException)
        {
            // Dừng chủ động
        }
        catch (SocketException) when (token.IsCancellationRequested)
        {
            // Socket lắng nghe đã đóng khi dừng
        }
    }

    /// <summary>
    /// Giữ _broadcastLock để bảo đảm SNAPSHOT luôn được đưa vào hàng đợi trước mọi bản tin UPDATE kế tiếp.
    /// </summary>
    private Task HandleClientHelloAsync(ClientSession session)
    {
        bool queued;
        lock (_broadcastLock)
        {
            string snapshot = _market.BuildSnapshot();
            queued = session.Enqueue(snapshot, isUpdate: false);
            if (queued)
            {
                session.MarkSubscribed();
            }
        }

        if (queued)
        {
            Console.WriteLine($"[Client #{session.Id}] HELLO -> SNAPSHOT queued");
        }

        return Task.CompletedTask;
    }

    private async Task BroadcastLoopAsync(CancellationToken token)
    {
        using PeriodicTimer timer = new(TimeSpan.FromMilliseconds(_tickIntervalMs));

        try
        {
            while (await timer.WaitForNextTickAsync(token).ConfigureAwait(false))
            {
                string updateMessage;
                int sentCount = 0;

                lock (_broadcastLock)
                {
                    updateMessage = _market.StepTick();

                    List<ClientSession> targets;
                    lock (_clientsLock)
                    {
                        targets = new List<ClientSession>(_clients.Values);
                    }

                    foreach (ClientSession session in targets)
                    {
                        if (session.IsSubscribed && session.Enqueue(updateMessage, isUpdate: true))
                        {
                            sentCount++;
                        }
                    }
                }

                if (sentCount > 0)
                {
                    Console.WriteLine($"[Broadcast -> {sentCount} client(s)] {updateMessage}");
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Dừng chủ động
        }
    }

    private void OnClientDisconnected(int clientId)
    {
        bool removed;
        lock (_clientsLock)
        {
            removed = _clients.Remove(clientId);
        }

        if (removed)
        {
            Console.WriteLine($"[Client #{clientId}] Disconnected.");
        }
    }
}
