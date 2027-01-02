namespace StockTicker.Shared.Protocol;

public class StockItem
{
    public string Symbol { get; set; } = string.Empty;
    public double Price { get; set; }
    public double Change { get; set; }
    public double ChangePercent { get; set; }
    public long UpdatedAt { get; set; } // Unix ms
}
