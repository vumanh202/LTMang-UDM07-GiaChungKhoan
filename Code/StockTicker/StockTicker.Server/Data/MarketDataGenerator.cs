
using StockTicker.Shared.Protocol;

namespace StockTicker.Server.Data;

/// <summary>
/// Sinh dữ liệu giá cổ phiếu giả lập để Server phát cho các Client.
/// </summary>
public class MarketDataGenerator
{
    private readonly object _lock = new();

    private readonly Dictionary<string, StockItem> _stocks = new();
    private readonly Dictionary<string, double> _openingPrices = new();

    private static readonly string[] DefaultSymbols =
    {
        "FPT", "VNM", "VCB", "HPG", "MWG",
        "VIC", "SSI", "GAS", "BID", "CTG",
        "TCB", "MBB", "ACB", "MSN", "VHM",
        "GVR", "VRE", "PLX", "POW", "VJC"
    };

    public MarketDataGenerator(int symbolCount = 20)
    {
        SetSymbolCount(symbolCount);
    }

    /// <summary>
    /// Thay đổi số lượng mã cổ phiếu đang được mô phỏng.
    /// </summary>
    public void SetSymbolCount(int symbolCount)
    {
        if (symbolCount < 1 || symbolCount > 1000)
        {
            throw new ArgumentOutOfRangeException(
                nameof(symbolCount),
                "Số lượng mã cổ phiếu phải từ 1 đến 1000.");
        }

        lock (_lock)
        {
            while (_stocks.Count > symbolCount)
            {
                string lastSymbol = _stocks.Keys.Last();

                _stocks.Remove(lastSymbol);
                _openingPrices.Remove(lastSymbol);
            }

            while (_stocks.Count < symbolCount)
            {
                int index = _stocks.Count;

                string symbol = index < DefaultSymbols.Length
                    ? DefaultSymbols[index]
                    : $"STK{index + 1:D3}";

                double initialPrice = Math.Round(
                    Random.Shared.NextDouble() * 90000 + 10000, 2);

                var stock = new StockItem
                {
                    Symbol = symbol,
                    Price = initialPrice,
                    Change = 0,
                    ChangePercent = 0,
                    UpdatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
                };

                _stocks.Add(symbol, stock);
                _openingPrices.Add(symbol, initialPrice);
            }
        }
    }

    /// <summary>
    /// Lấy toàn bộ dữ liệu hiện tại để gửi SNAPSHOT.
    /// </summary>
    public List<StockItem> GetSnapshot()
    {
        lock (_lock)
        {
            return _stocks.Values
                .Select(CopyStock)
                .ToList();
        }
    }

    /// <summary>
    /// Sinh biến động giá mới để gửi UPDATE.
    /// </summary>
    public List<StockItem> UpdatePrices()
    {
        lock (_lock)
        {
            foreach (var stock in _stocks.Values)
            {
                // Biến động ngẫu nhiên từ -1% đến +1%.
                double changeRate =
                    (Random.Shared.NextDouble() * 2 - 1) * 0.01;

                double newPrice = stock.Price * (1 + changeRate);

                // Không cho giá cổ phiếu thấp hơn 1.000.
                stock.Price = Math.Max(1000, Math.Round(newPrice, 2));

                double openingPrice = _openingPrices[stock.Symbol];

                stock.Change = Math.Round(
                    stock.Price - openingPrice, 2);

                stock.ChangePercent = Math.Round(
                    stock.Change / openingPrice * 100, 2);

                stock.UpdatedAt =
                    DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            }

            return _stocks.Values
                .Select(CopyStock)
                .ToList();
        }
    }

    private static StockItem CopyStock(StockItem stock)
    {
        return new StockItem
        {
            Symbol = stock.Symbol,
            Price = stock.Price,
            Change = stock.Change,
            ChangePercent = stock.ChangePercent,
            UpdatedAt = stock.UpdatedAt
        };
    }
}
