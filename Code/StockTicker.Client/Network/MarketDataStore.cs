using StockTicker.Shared.Protocol;

namespace StockTicker.Client.Network;

public enum UpdateResult
{
    Applied,            // áp dụng bình thường
    AppliedWithGap,     // áp dụng nhưng phát hiện thiếu bản cập nhật trước đó
    IgnoredNoSnapshot,  // chưa có SNAPSHOT nên chưa áp dụng được
    IgnoredOld          // bản cập nhật cũ hơn dữ liệu đang có
}

/// <summary>
/// Bảng giá phía client: nạp SNAPSHOT rồi áp các UPDATE theo số thứ tự seq.
/// Quy ước: UPDATE đầu tiên sau SNAPSHOT có seq = seq của SNAPSHOT + 1.
/// Được gọi từ luồng nhận dữ liệu và đọc từ luồng GUI nên phải khóa.
/// </summary>
public sealed class MarketDataStore
{
    private readonly object _lock = new();
    private readonly Dictionary<string, StockQuote> _quotes = new(StringComparer.OrdinalIgnoreCase);

    public long LastSeq { get; private set; } = -1;
    public int GapCount { get; private set; }
    public bool HasSnapshot => LastSeq >= 0;

    public int Count
    {
        get { lock (_lock) return _quotes.Count; }
    }

    public void ApplySnapshot(long seq, IEnumerable<StockQuote> items)
    {
        lock (_lock)
        {
            _quotes.Clear();
            foreach (var q in items)
                _quotes[q.Symbol] = q;
            LastSeq = seq;
        }
    }

    public UpdateResult ApplyUpdate(long seq, IEnumerable<StockQuote> items)
    {
        lock (_lock)
        {
            if (LastSeq < 0) return UpdateResult.IgnoredNoSnapshot;
            if (seq <= LastSeq) return UpdateResult.IgnoredOld;

            bool gap = seq != LastSeq + 1;
            foreach (var q in items)
                _quotes[q.Symbol] = q;
            LastSeq = seq;
            if (gap) GapCount++;
            return gap ? UpdateResult.AppliedWithGap : UpdateResult.Applied;
        }
    }

    public bool TryGet(string symbol, out StockQuote? quote)
    {
        lock (_lock) return _quotes.TryGetValue(symbol, out quote);
    }

    /// <summary>Bản sao toàn bộ bảng giá, sắp theo mã, để GUI vẽ lại bảng.</summary>
    public List<StockQuote> GetAll()
    {
        lock (_lock) return _quotes.Values.OrderBy(q => q.Symbol, StringComparer.Ordinal).ToList();
    }

    public void Clear()
    {
        lock (_lock)
        {
            _quotes.Clear();
            LastSeq = -1;
        }
    }
}
