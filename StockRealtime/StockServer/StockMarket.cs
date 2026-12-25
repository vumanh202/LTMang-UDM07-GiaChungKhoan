using System.Globalization;
using System.Text;

namespace StockServer;

/// <summary>
/// Quản lý bảng giá chứng khoán mô phỏng theo từng tick (an toàn đa luồng).
/// </summary>
public sealed class StockMarket
{
    private readonly object _sync = new();
    private readonly Random _rng = new();
    private long _tick;

    private readonly SortedDictionary<string, decimal> _prices = new(StringComparer.Ordinal)
    {
        ["FPT"] = 135200.00m,
        ["HPG"] = 27800.00m,
        ["MWG"] = 61300.00m,
        ["VCB"] = 92400.00m,
        ["VIC"] = 42100.00m,
        ["VNM"] = 65500.00m
    };

    /// <summary>
    /// Tạo bản tin SNAPSHOT chứa toàn bộ các mã và giá hiện tại.
    /// </summary>
    public string BuildSnapshot()
    {
        lock (_sync)
        {
            StringBuilder sb = new();
            sb.Append($"SNAPSHOT tick={_tick}|");

            bool first = true;
            foreach (KeyValuePair<string, decimal> entry in _prices)
            {
                if (!first)
                {
                    sb.Append(';');
                }

                first = false;
                sb.Append(entry.Key)
                  .Append('=')
                  .Append(entry.Value.ToString("F2", CultureInfo.InvariantCulture));
            }

            return sb.ToString();
        }
    }

    /// <summary>
    /// Tăng tick thêm 1, cập nhật ngẫu nhiên 2..6 mã (±1,5%, bước giá 50 VNĐ, sàn 1.000 VNĐ)
    /// và trả về bản tin UPDATE.
    /// </summary>
    public string StepTick()
    {
        lock (_sync)
        {
            _tick++;

            List<string> symbols = new(_prices.Keys);
            for (int i = symbols.Count - 1; i > 0; i--)
            {
                int j = _rng.Next(i + 1);
                (symbols[i], symbols[j]) = (symbols[j], symbols[i]);
            }

            int updateCount = _rng.Next(2, symbols.Count + 1);

            StringBuilder sb = new();
            sb.Append($"UPDATE tick={_tick}|");

            for (int i = 0; i < updateCount; i++)
            {
                string symbol = symbols[i];
                decimal oldPrice = _prices[symbol];

                decimal pct = (decimal)((_rng.NextDouble() * 0.03) - 0.015);
                decimal rawNew = oldPrice * (1.0m + pct);
                decimal rounded = Math.Round(rawNew / 50.0m, MidpointRounding.AwayFromZero) * 50.0m;
                decimal newPrice = Math.Max(1000.0m, rounded);
                decimal delta = newPrice - oldPrice;

                // Bảo đảm mỗi mã được chọn trong UPDATE đều có thay đổi khác 0
                if (delta == 0.0m)
                {
                    delta = oldPrice <= 1000.0m
                        ? 50.0m
                        : (_rng.Next(2) == 0 ? 50.0m : -50.0m);
                    newPrice = Math.Max(1000.0m, oldPrice + delta);
                    delta = newPrice - oldPrice;
                }

                _prices[symbol] = newPrice;

                if (i > 0)
                {
                    sb.Append(';');
                }

                sb.Append(symbol)
                  .Append('=')
                  .Append(newPrice.ToString("F2", CultureInfo.InvariantCulture))
                  .Append('(')
                  .Append(delta.ToString("+0.00;-0.00;+0.00", CultureInfo.InvariantCulture))
                  .Append(')');
            }

            return sb.ToString();
        }
    }
}
