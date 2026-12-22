// Chương trình test phần mạng của Client với một server giả lập (FakeServer).
// Chạy: dotnet run --project Code/Tests/ClientNetwork.Tests
using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;
using StockTicker.Client.Network;
using StockTicker.Shared.Protocol;

int pass = 0, fail = 0;
// chạy với tham số --verbose để in thêm log của client dưới mỗi test (dùng làm minh chứng)
bool verbose = args.Contains("--verbose");
List<string>? currentLog = null;

void Check(string name, bool ok, string detail = "")
{
    if (ok) pass++; else fail++;
    Console.WriteLine($"[{(ok ? "PASS" : "FAIL")}] {name}{(detail == "" ? "" : " - " + detail)}");
    if (verbose && currentLog != null)
    {
        lock (currentLog)
        {
            foreach (var l in currentLog) Console.WriteLine("       | " + l);
            currentLog.Clear();
        }
    }
}

static StockQuote Q(string s, decimal p, decimal c = 0) =>
    new() { Symbol = s, Price = p, Change = c, ChangePercent = p == 0 ? 0 : Math.Round(c / p * 100, 2), UpdatedAt = Message.NowMs() };

static async Task<bool> WaitUntil(Func<bool> cond, int ms = 3000)
{
    var end = DateTime.UtcNow.AddMilliseconds(ms);
    while (DateTime.UtcNow < end)
    {
        if (cond()) return true;
        await Task.Delay(20);
    }
    return cond();
}

ClientConnection NewClient(List<string> log, int receiveTimeoutSec = 15, bool autoReconnect = false, int maxAttempts = 0)
{
    var c = new ClientConnection
    {
        ReceiveTimeout = TimeSpan.FromSeconds(receiveTimeoutSec),
        AutoReconnect = autoReconnect,
        ReconnectDelays = new[] { TimeSpan.FromMilliseconds(200), TimeSpan.FromMilliseconds(300) },
        MaxReconnectAttempts = maxAttempts,
    };
    currentLog = log;
    c.Log += s => { lock (log) log.Add(s); };
    c.StateChanged += (st, m) => { lock (log) log.Add($"[STATE] {st}: {m}"); };
    return c;
}

Console.WriteLine("=== Test phần mạng Client (ClientConnection, MarketDataStore) ===");

// TC1: server không chạy -> báo lỗi, không treo
{
    var log = new List<string>();
    var c = NewClient(log);
    int freePort = FakeServer.GetFreePort();
    var t0 = DateTime.UtcNow;
    bool ok = await c.ConnectAsync("127.0.0.1", freePort, "Trung");
    double sec = (DateTime.UtcNow - t0).TotalSeconds;
    Check("TC1 Kết nối tới cổng không có server", !ok && c.State == ConnectionState.Error,
        $"state={c.State}, {sec:0.00}s, {log.Last()}");
}

// TC2: IP/port không hợp lệ
{
    var log = new List<string>();
    var c = NewClient(log);
    bool ok = await c.ConnectAsync("127.0.0.1", 70000, "Trung");
    Check("TC2 Port không hợp lệ (70000)", !ok && c.State == ConnectionState.Error, log.Last());
}

// TC3 -> TC9 chạy trên cùng một kết nối
await using (var server = new FakeServer())
{
    var log = new List<string>();
    var c = NewClient(log);
    int snapshots = 0, updates = 0;
    c.SnapshotReceived += _ => Interlocked.Increment(ref snapshots);
    c.UpdateReceived += _ => Interlocked.Increment(ref updates);

    bool ok = await c.ConnectAsync("127.0.0.1", server.Port, "Trung");
    var hello = await server.ReadAsync();
    Check("TC3 Kết nối và gửi HELLO", ok && c.State == ConnectionState.Connected
        && hello?.Type == MessageTypes.Hello && hello.ClientName == "Trung", $"server nhận: {hello?.Type} {hello?.ClientName}");

    await server.SendAsync(new Message
    {
        Type = MessageTypes.Snapshot, Seq = 10, ServerTime = Message.NowMs(),
        Items = new() { Q("AAA", 10.50m), Q("BBB", 25.00m), Q("CCC", 7.25m) }
    });
    await WaitUntil(() => snapshots == 1);
    Check("TC4 Nhận SNAPSHOT 3 mã", c.Store.Count == 3 && c.Store.LastSeq == 10, $"count={c.Store.Count}, seq={c.Store.LastSeq}");

    await server.SendAsync(new Message { Type = MessageTypes.Update, Seq = 11, ServerTime = Message.NowMs(), Items = new() { Q("AAA", 10.70m, 0.20m) } });
    await WaitUntil(() => updates == 1);
    c.Store.TryGet("AAA", out var aaa);
    Check("TC5 Nhận UPDATE seq 11 cập nhật giá AAA", aaa?.Price == 10.70m && c.Store.LastSeq == 11, $"AAA={aaa?.Price}");

    await server.SendAsync(new Message { Type = MessageTypes.Ping, ServerTime = 12345 });
    var pong = await server.ReadAsync();
    Check("TC6 Nhận PING thì trả PONG", pong?.Type == MessageTypes.Pong && pong.ServerTime == 12345, $"server nhận: {pong?.Type}");

    // gửi 1 UPDATE cắt nhỏ từng byte -> client chỉ xử lý khi nhận đủ frame
    var split = new Message { Type = MessageTypes.Update, Seq = 12, ServerTime = Message.NowMs(), Items = new() { Q("BBB", 24.90m, -0.10m) } };
    var sendTask = server.SendByteByByteAsync(split, delayMs: 2);
    await Task.Delay(30);
    bool notYet = c.Store.LastSeq == 11;
    await sendTask;
    await WaitUntil(() => updates == 2);
    c.Store.TryGet("BBB", out var bbb);
    Check("TC7 Frame đến từng byte, chỉ áp dụng khi nhận đủ", notYet && bbb?.Price == 24.90m && c.Store.LastSeq == 12,
        $"giữa chừng seq={(notYet ? 11 : -1)}, sau cùng BBB={bbb?.Price}");

    // frame đúng độ dài nhưng JSON hỏng -> bỏ qua, kết nối vẫn sống
    await server.SendRawAsync(Encoding.UTF8.GetBytes("{\"type\": \"UPDATE\", \"seq\": 13, \"items\": [ ...hong"));
    await server.SendAsync(new Message { Type = MessageTypes.Update, Seq = 13, ServerTime = Message.NowMs(), Items = new() { Q("CCC", 7.30m, 0.05m) } });
    await WaitUntil(() => updates == 3);
    Check("TC8 JSON hỏng bị bỏ qua, message sau vẫn nhận", c.State == ConnectionState.Connected && c.Store.LastSeq == 13,
        log.FirstOrDefault(l => l.Contains("Bỏ qua message lỗi")) ?? "");

    // giá âm -> bỏ qua cả message
    await server.SendAsync(new Message { Type = MessageTypes.Update, Seq = 14, ServerTime = Message.NowMs(), Items = new() { Q("AAA", -1m) } });
    await WaitUntil(() => log.Any(l => l.Contains("Bỏ qua UPDATE: giá")));
    c.Store.TryGet("AAA", out aaa);
    Check("TC9 Giá không hợp lệ bị bỏ qua", aaa?.Price == 10.70m && c.Store.LastSeq == 13, log.Last(l => l.Contains("Bỏ qua UPDATE")));

    // nhảy seq 13 -> 16: vẫn áp dụng nhưng ghi nhận thiếu dữ liệu
    await server.SendAsync(new Message { Type = MessageTypes.Update, Seq = 16, ServerTime = Message.NowMs(), Items = new() { Q("AAA", 10.80m, 0.30m) } });
    await WaitUntil(() => updates == 4);
    Check("TC10 Phát hiện thiếu bản cập nhật (seq 13 -> 16)", c.Store.GapCount == 1 && c.Store.LastSeq == 16, $"GapCount={c.Store.GapCount}");

    // người dùng bấm Ngắt -> gửi BYE
    await c.DisconnectAsync();
    var bye = await server.ReadAsync();
    Check("TC11 Ngắt kết nối gửi BYE và đóng socket", bye?.Type == MessageTypes.Bye && c.State == ConnectionState.Disconnected, $"server nhận: {bye?.Type}");
}

// TC12: server tắt đột ngột
await using (var server = new FakeServer())
{
    var log = new List<string>();
    var c = NewClient(log);
    await c.ConnectAsync("127.0.0.1", server.Port, "Trung");
    await server.ReadAsync();
    server.Abort();   // gửi RST
    bool ok = await WaitUntil(() => c.State == ConnectionState.Disconnected);
    Check("TC12 Server tắt đột ngột -> báo mất kết nối", ok, log.LastOrDefault(l => l.StartsWith("[STATE]")) ?? "");
}

// TC13: server im lặng quá timeout
await using (var server = new FakeServer())
{
    var log = new List<string>();
    var c = NewClient(log, receiveTimeoutSec: 1);
    await c.ConnectAsync("127.0.0.1", server.Port, "Trung");
    await server.ReadAsync();
    var t0 = DateTime.UtcNow;
    bool ok = await WaitUntil(() => c.State == ConnectionState.Disconnected, 4000);
    Check("TC13 Server im lặng quá timeout (1s)", ok, $"{(DateTime.UtcNow - t0).TotalSeconds:0.0}s - {log.LastOrDefault(l => l.StartsWith("[STATE]"))}");
}

// TC14: header độ dài sai (10 MB) -> ngắt vì không đồng bộ lại được
await using (var server = new FakeServer())
{
    var log = new List<string>();
    var c = NewClient(log);
    await c.ConnectAsync("127.0.0.1", server.Port, "Trung");
    await server.ReadAsync();
    await server.SendHeaderOnlyAsync(10 * 1024 * 1024);
    bool ok = await WaitUntil(() => c.State == ConnectionState.Disconnected);
    Check("TC14 Độ dài frame quá lớn -> ngắt kết nối", ok, log.LastOrDefault(l => l.StartsWith("[STATE]")) ?? "");
}

// TC15: UPDATE đến trước SNAPSHOT -> chưa áp dụng
{
    var store = new MarketDataStore();
    var r = store.ApplyUpdate(5, new[] { Q("AAA", 1m) });
    Check("TC15 UPDATE trước SNAPSHOT bị bỏ qua", r == UpdateResult.IgnoredNoSnapshot && store.Count == 0, r.ToString());
}

// TC16: mất kết nối -> tự kết nối lại khi server chạy lại, nhận SNAPSHOT mới
{
    int port;
    var log = new List<string>();
    var c = NewClient(log, autoReconnect: true);
    var states = new List<ConnectionState>();
    c.StateChanged += (st, _) => { lock (states) states.Add(st); };
    await using (var serverA = new FakeServer())
    {
        port = serverA.Port;
        await c.ConnectAsync("127.0.0.1", port, "Trung");
        await serverA.ReadAsync();
        await serverA.SendAsync(new Message { Type = MessageTypes.Snapshot, Seq = 50, ServerTime = Message.NowMs(), Items = new() { Q("AAA", 10m) } });
        await WaitUntil(() => c.Store.LastSeq == 50);
        serverA.StopAll();   // server tắt hẳn
    }
    bool reconnecting = await WaitUntil(() => c.State == ConnectionState.Reconnecting);
    await Task.Delay(700);   // để client thử lại vài lần khi server chưa chạy
    await using var serverB = new FakeServer(port);
    bool back = await WaitUntil(() => c.State == ConnectionState.Connected, 5000);
    var hello = back ? await serverB.ReadAsync() : null;
    await serverB.SendAsync(new Message { Type = MessageTypes.Snapshot, Seq = 1, ServerTime = Message.NowMs(), Items = new() { Q("AAA", 11m), Q("BBB", 20m) } });
    await WaitUntil(() => c.Store.LastSeq == 1);
    int tries = log.Count(l => l.Contains("thất bại"));
    Check("TC16 Mất kết nối -> tự kết nối lại, nạp SNAPSHOT mới", reconnecting && back && hello?.Type == MessageTypes.Hello && c.Store.Count == 2,
        $"thử thất bại {tries} lần trước khi server chạy lại; {log.LastOrDefault(l => l.Contains("Kết nối lại thành công"))}");
    await c.DisconnectAsync();
}

// TC17: đang thử kết nối lại mà người dùng bấm Ngắt -> dừng hẳn
{
    var log = new List<string>();
    var c = NewClient(log, autoReconnect: true);
    await using (var server = new FakeServer())
    {
        await c.ConnectAsync("127.0.0.1", server.Port, "Trung");
        await server.ReadAsync();
        server.StopAll();
    }
    await WaitUntil(() => c.State == ConnectionState.Reconnecting);
    await c.DisconnectAsync();
    int before = log.Count(l => l.Contains("thất bại"));
    await Task.Delay(1000);
    int after = log.Count(l => l.Contains("thất bại"));
    Check("TC17 Bấm Ngắt khi đang kết nối lại thì dừng thử lại", c.State == ConnectionState.Disconnected && before == after,
        $"state={c.State}, số lần thử không tăng ({before} -> {after})");
}

// TC18: giới hạn số lần thử lại
{
    var log = new List<string>();
    var c = NewClient(log, autoReconnect: true, maxAttempts: 2);
    await using (var server = new FakeServer())
    {
        await c.ConnectAsync("127.0.0.1", server.Port, "Trung");
        await server.ReadAsync();
        server.StopAll();
    }
    bool ok = await WaitUntil(() => c.State == ConnectionState.Disconnected && log.Any(l => l.Contains("Đã thử kết nối lại")), 5000);
    Check("TC18 Hết số lần thử lại (2) thì dừng", ok, log.LastOrDefault(l => l.StartsWith("[STATE]")) ?? "");
}

// TC19: đo message/giây và độ trễ khi nhận dữ liệu thật qua mạng
await using (var server = new FakeServer())
{
    var log = new List<string>();
    var c = NewClient(log);
    await c.ConnectAsync("127.0.0.1", server.Port, "Trung");
    await server.ReadAsync();
    await server.SendAsync(new Message { Type = MessageTypes.Snapshot, Seq = 0, ServerTime = Message.NowMs() - 5, Items = new() { Q("AAA", 10m) } });
    for (int i = 1; i <= 20; i++)
    {
        // giả lập server gửi lúc 5 ms trước
        await server.SendAsync(new Message { Type = MessageTypes.Update, Seq = i, ServerTime = Message.NowMs() - 5, Items = new() { Q("AAA", 10m + i / 100m) } });
        await Task.Delay(10);
    }
    await WaitUntil(() => c.Store.LastSeq == 20);
    var st = c.Stats.Snapshot(Message.NowMs());
    Check("TC19 Đo msg/s, KB/s, độ trễ", st.TotalMessages == 21 && st.MessagesPerSecond > 0 && st.AvgLatencyMs >= 5,
        $"tổng={st.TotalMessages}, {st.MessagesPerSecond:0.0} msg/s, {st.KBPerSecond:0.00} KB/s, trễ TB={st.AvgLatencyMs:0.0} ms, max={st.MaxLatencyMs:0.0} ms");
    await c.DisconnectAsync();
}

// TC20: ClientStats tính đúng trên cửa sổ 1 giây
{
    var s = new ClientStats();
    for (int i = 0; i < 10; i++)
        s.Record(100, serverTimeMs: 1000 + i * 100 - 20, nowMs: 1000 + i * 100);   // mỗi 100 ms 1 message, trễ 20 ms
    var st = s.Snapshot(2000);   // cửa sổ (1000, 2000] -> 9 message
    Check("TC20 ClientStats tính theo cửa sổ 1 giây", st.MessagesPerSecond == 9 && st.AvgLatencyMs == 20 && st.TotalMessages == 10,
        $"{st.MessagesPerSecond} msg/s, trễ TB={st.AvgLatencyMs} ms, tổng={st.TotalMessages}");
}

Console.WriteLine($"\nKết quả: {pass} PASS, {fail} FAIL");
return fail == 0 ? 0 : 1;

/// <summary>Server giả lập đơn giản, chỉ nhận 1 client, dùng để test.</summary>
sealed class FakeServer : IAsyncDisposable
{
    private readonly TcpListener _listener;
    private TcpClient? _client;
    private NetworkStream? _stream;
    private readonly Task _acceptTask;
    public int Port { get; }

    public FakeServer(int port = 0)
    {
        _listener = new TcpListener(IPAddress.Loopback, port);
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _acceptTask = Task.Run(async () =>
        {
            _client = await _listener.AcceptTcpClientAsync();
            _stream = _client.GetStream();
        });
    }

    public static int GetFreePort()
    {
        var l = new TcpListener(IPAddress.Loopback, 0);
        l.Start();
        int p = ((IPEndPoint)l.LocalEndpoint).Port;
        l.Stop();
        return p;
    }

    private async Task<NetworkStream> S() { await _acceptTask; return _stream!; }

    public async Task SendAsync(Message m) => await FrameIO.WriteAsync(await S(), m);

    public async Task<Message?> ReadAsync()
    {
        using var t = new CancellationTokenSource(3000);
        var payload = await FrameIO.ReadFrameAsync(await S(), t.Token);
        if (payload == null) return null;
        Message.TryParse(payload, out var m, out _);
        return m;
    }

    public async Task SendRawAsync(byte[] body)
    {
        var s = await S();
        var header = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(header, body.Length);
        await s.WriteAsync(header);
        await s.WriteAsync(body);
    }

    public async Task SendHeaderOnlyAsync(int fakeLength)
    {
        var header = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(header, fakeLength);
        await (await S()).WriteAsync(header);
    }

    public async Task SendByteByByteAsync(Message m, int delayMs)
    {
        var s = await S();
        var body = m.ToBytes();
        var frame = new byte[4 + body.Length];
        BinaryPrimitives.WriteInt32BigEndian(frame, body.Length);
        body.CopyTo(frame, 4);
        foreach (var b in frame)
        {
            await s.WriteAsync(new[] { b });
            await s.FlushAsync();
            await Task.Delay(delayMs);
        }
    }

    public void Abort()
    {
        _client!.Client.LingerState = new LingerOption(true, 0);
        _client.Close();
    }

    /// <summary>Tắt hẳn server: ngắt client đang nối và ngừng lắng nghe.</summary>
    public void StopAll()
    {
        try { if (_client != null) Abort(); } catch { }
        _listener.Stop();
    }

    public async ValueTask DisposeAsync()
    {
        if (_acceptTask.IsCompleted) { try { await _acceptTask; } catch { } }
        try { _client?.Close(); } catch { }
        _listener.Stop();
    }
}
