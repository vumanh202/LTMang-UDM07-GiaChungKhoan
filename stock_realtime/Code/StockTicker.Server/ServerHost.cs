using System;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using StockTicker.Shared;

namespace StockTicker.Server
{
    public class ServerHost
    {
        private readonly IPAddress _ipAddress;
        private readonly int _port;
        private readonly Func<StockItem[]> _getSnapshot;

        private TcpListener? _listener;
        private CancellationTokenSource? _cts;
        private Task? _acceptTask;
        private long _sequenceNumber;

        private readonly ConcurrentDictionary<string, ClientSession> _sessions = new();

        public bool IsRunning { get; private set; }
        public int ClientCount => _sessions.Count;

        public event Action<int>? OnClientCountChanged;

        public ServerHost(string ipAddress, int port, Func<StockItem[]> getSnapshot)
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
            _acceptTask = Task.Run(() => AcceptLoopAsync(_cts.Token));
        }

        private async Task AcceptLoopAsync(CancellationToken ct)
        {
            try
            {
                while (!ct.IsCancellationRequested && _listener != null)
                {
                    TcpClient tcpClient = await _listener.AcceptTcpClientAsync(ct);
                    tcpClient.NoDelay = true;

                    var session = new ClientSession(tcpClient, _getSnapshot, RemoveSession);
                    _sessions[session.SessionId] = session;
                    OnClientCountChanged?.Invoke(_sessions.Count);

                    ServerLogger.Info($"[ServerHost] Client moi ket noi: {session.SessionId} ({session.RemoteEndPoint}) | Tong: {_sessions.Count}");
                    session.Start();
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                if (!ct.IsCancellationRequested)
                    ServerLogger.Error($"[ServerHost] Loi AcceptLoop: {ex.Message}");
            }
        }

        public void BroadcastUpdate(StockItem[] changedItems)
        {
            if (!IsRunning || changedItems.Length == 0 || _sessions.IsEmpty) return;

            long seq = Interlocked.Increment(ref _sequenceNumber);
            var envelope = new MessageEnvelope
            {
                type = MessageTypes.Update,
                seq = seq,
                serverTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                items = changedItems
            };

            byte[] frame = MessageFramer.EncodeFrame(envelope);

            foreach (var session in _sessions.Values)
            {
                session.EnqueueFrame(frame);
            }
        }

        private void RemoveSession(ClientSession session)
        {
            if (_sessions.TryRemove(session.SessionId, out _))
            {
                OnClientCountChanged?.Invoke(_sessions.Count);
                ServerLogger.Info($"[ServerHost] Da xoa phien: {session.SessionId} ('{session.ClientName}') | Con lai: {_sessions.Count}");
            }
        }

        public async Task StopAsync()
        {
            if (!IsRunning) return;
            IsRunning = false;

            _cts?.Cancel();
            try { _listener?.Stop(); } catch { }

            foreach (var session in _sessions.Values)
            {
                await session.DisposeAsync();
            }
            _sessions.Clear();
            OnClientCountChanged?.Invoke(0);

            _cts?.Dispose();
            ServerLogger.Info("[ServerHost] STOP - Server da dung.");
        }
    }
}
