namespace StockTicker.Client.Network;

/// <summary>Số liệu tại một thời điểm để GUI hiển thị (gọi Snapshot() mỗi 0,5–1 giây).</summary>
public readonly record struct StatsSnapshot(
    double MessagesPerSecond,
    double KBPerSecond,
    double AvgLatencyMs,
    double MaxLatencyMs,
    long TotalMessages,
    long TotalBytes);

/// <summary>
/// Đo phía client: message/giây, KB/giây và độ trễ (giờ client nhận - serverTime của message).
/// Độ trễ chỉ chính xác khi client và server chạy cùng máy hoặc 2 máy đã đồng bộ giờ.
/// Các chỉ số theo giây tính trên cửa sổ 1 giây gần nhất.
/// </summary>
public sealed class ClientStats
{
    private readonly object _lock = new();
    private readonly Queue<(long timeMs, int bytes, double latencyMs)> _window = new();
    private readonly TimeSpan _windowSize;
    private long _totalMessages;
    private long _totalBytes;

    public ClientStats(TimeSpan? windowSize = null) => _windowSize = windowSize ?? TimeSpan.FromSeconds(1);

    /// <summary>Ghi nhận 1 message nhận được. serverTimeMs null nếu message không có giờ gửi.</summary>
    public void Record(int bytes, long? serverTimeMs, long nowMs)
    {
        double latency = serverTimeMs is > 0 ? Math.Max(0, nowMs - serverTimeMs.Value) : -1;
        lock (_lock)
        {
            _totalMessages++;
            _totalBytes += bytes;
            _window.Enqueue((nowMs, bytes, latency));
            Trim(nowMs);
        }
    }

    public StatsSnapshot Snapshot(long nowMs)
    {
        lock (_lock)
        {
            Trim(nowMs);
            int count = _window.Count;
            long bytes = 0;
            double sumLat = 0, maxLat = 0;
            int latCount = 0;
            foreach (var (_, b, lat) in _window)
            {
                bytes += b;
                if (lat < 0) continue;
                sumLat += lat;
                latCount++;
                if (lat > maxLat) maxLat = lat;
            }
            double sec = _windowSize.TotalSeconds;
            return new StatsSnapshot(
                count / sec,
                bytes / 1024.0 / sec,
                latCount > 0 ? sumLat / latCount : 0,
                maxLat,
                _totalMessages,
                _totalBytes);
        }
    }

    public void Reset()
    {
        lock (_lock)
        {
            _window.Clear();
            _totalMessages = 0;
            _totalBytes = 0;
        }
    }

    private void Trim(long nowMs)
    {
        long limit = nowMs - (long)_windowSize.TotalMilliseconds;
        while (_window.Count > 0 && _window.Peek().timeMs <= limit)
            _window.Dequeue();
    }
}
