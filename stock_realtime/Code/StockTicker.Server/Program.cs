using System;
using System.Threading;
using System.Threading.Tasks;
using StockTicker.Server;
using StockTicker.Shared;

var rand = new Random();
var stocks = new[]
{
    new StockItem { symbol = "AAA", price = 100.00m, change = 0, changePercent = 0, updatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() },
    new StockItem { symbol = "BBB", price = 200.00m, change = 0, changePercent = 0, updatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() },
    new StockItem { symbol = "CCC", price = 150.00m, change = 0, changePercent = 0, updatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }
};

var server = new ServerHost("0.0.0.0", 5000, () => stocks);
server.Start();

Console.WriteLine("Nhan Ctrl+C de dung server.");
using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (s, e) => { e.Cancel = true; cts.Cancel(); };

while (!cts.Token.IsCancellationRequested)
{
    await Task.Delay(500, cts.Token).ContinueWith(_ => { });
    if (cts.Token.IsCancellationRequested) break;

    var item = stocks[rand.Next(stocks.Length)];
    decimal delta = Math.Round((decimal)(rand.NextDouble() * 2 - 1), 2);
    item.price = Math.Max(1m, item.price + delta);
    item.change = delta;
    item.changePercent = Math.Round(delta / item.price * 100m, 2);
    item.updatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    server.BroadcastUpdate(new[] { item });
}

await server.StopAsync();
