using System.Net;
using System.Text;

namespace StockServer;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;

        if (args.Length >= 1 && args[0] is "-h" or "--help")
        {
            Console.WriteLine("Usage: StockServer [ip] [port] [tick_ms]");
            Console.WriteLine("Default: 127.0.0.1 9000 1000");
            return 0;
        }

        string ipStr = args.Length >= 1 ? args[0] : "127.0.0.1";
        if (!IPAddress.TryParse(ipStr, out IPAddress? ip))
        {
            Console.Error.WriteLine($"[Server] Invalid IP address: {ipStr}");
            return 1;
        }

        int port = 9000;
        if (args.Length >= 2 && (!int.TryParse(args[1], out port) || port < 1 || port > 65535))
        {
            Console.Error.WriteLine($"[Server] Invalid port: {args[1]} (must be 1..65535)");
            return 1;
        }

        int tickMs = 1000;
        if (args.Length >= 3 && (!int.TryParse(args[2], out tickMs) || tickMs <= 0))
        {
            Console.Error.WriteLine($"[Server] Invalid tick_ms: {args[2]} (must be > 0)");
            return 1;
        }

        using CancellationTokenSource cts = new();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            try
            {
                cts.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // Tiến trình đang thoát
            }
        };

        try
        {
            ServerHost server = new(ip, port, tickMs);
            await server.RunAsync(cts.Token);
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[Server] Error: {ex.Message}");
            return 1;
        }
    }
}
