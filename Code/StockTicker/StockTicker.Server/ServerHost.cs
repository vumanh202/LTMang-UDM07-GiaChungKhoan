using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using StockTicker.Shared.Protocol;

namespace StockTicker.Server;

public class ServerHost
{
    private readonly IPAddress _ipAddress;
    private readonly int _port;
    private readonly Func<List<StockItem>> _getSnapshot;
    private readonly ConcurrentDictionary<string, ClientSession> _sessions = new();

    private TcpListener? _listener;
    private CancellationTokenSource? _cts;
    private long _seq;

    public bool IsRunning { get; private set; }
    public int ClientCount => _sessions.Count;
    public event Action<int>? OnClientCountChanged;

    public ServerHost(string ipAddress, int port, Func<List<StockItem>> getSnapshot)
    {
        _ipAddress = IPAddress.Parse(ipAddress);
        _port = port;
        _getSnapshot = getSnapshot;
    }

    public void Start()
    {
        if (IsRunning) return;

        _cts = new CancellationTokenSource();
        _listener = new TcpListener(_ipAddress, _port);
        _listener.Start();
        IsRunning = true;

        ServerLogger.Info($"[ServerHost] START - Dang lang nghe tai {_ipAddress}:{_port}");
        _ = Task.Run(() => AcceptLoopAsync(_cts.Token));
    }

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested && _listener is not null)
            {
                TcpClient client = await _listener.AcceptTcpClientAsync(ct);
                var session = new ClientSession(
                    client,
                    _getSnapshot,
                    () => Interlocked.Read(ref _seq),
                    OnClientDisconnected);

                if (_sessions.TryAdd(session.Id, session))
                {
                    ServerLogger.Info($"[ServerHost] CONNECT - Client {session.Id} ({session.RemoteEndPoint}). Tong client: {_sessions.Count}");
                    OnClientCountChanged?.Invoke(_sessions.Count);
                    session.Start();
                }
            }
        }
        catch (OperationCanceledException) { }
        catch (ObjectDisposedException) { }
        catch (Exception ex)
        {
            ServerLogger.Info($"[ServerHost] AcceptLoop error: {ex.Message}");
        }
    }

    private void OnClientDisconnected(ClientSession session)
    {
        if (_sessions.TryRemove(session.Id, out _))
        {
            ServerLogger.Info($"[ServerHost] DISCONNECT - Client {session.Id} ({session.ClientName}). Con lai: {_sessions.Count}");
            OnClientCountChanged?.Invoke(_sessions.Count);
        }
    }

    public void BroadcastUpdate(List<StockItem> updatedItems)
    {
        if (!IsRunning || _sessions.IsEmpty) return;

        long seq = Interlocked.Increment(ref _seq);
        var msg = new UpdateMessage
        {
            Seq = seq,
            ServerTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            Items = updatedItems
        };

        foreach (var session in _sessions.Values)
        {
            session.Enqueue(msg);
        }
    }

    public async Task StopAsync()
    {
        if (!IsRunning) return;
        IsRunning = false;

        _cts?.Cancel();
        try { _listener?.Stop(); } catch { }

        foreach (var session in _sessions.Values.ToList())
        {
            await session.DisposeAsync();
        }
        _sessions.Clear();
        OnClientCountChanged?.Invoke(0);

        _cts?.Dispose();
        ServerLogger.Info("[ServerHost] STOP - Server da dung.");
    }
}
