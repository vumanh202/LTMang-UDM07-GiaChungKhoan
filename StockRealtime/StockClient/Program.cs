using System.Net.Sockets;
using System.Text;

namespace StockClient;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;

        if (args.Length >= 1 && args[0] is "-h" or "--help")
        {
            Console.WriteLine("Usage: StockClient [ip] [port] [slow_delay_ms]");
            Console.WriteLine("Default: 127.0.0.1 9000 0");
            return 0;
        }

        string ip = args.Length >= 1 ? args[0] : "127.0.0.1";

        int port = 9000;
        if (args.Length >= 2 && (!int.TryParse(args[1], out port) || port < 1 || port > 65535))
        {
            Console.Error.WriteLine($"[Client] Invalid port: {args[1]} (must be 1..65535)");
            return 1;
        }

        int slowDelayMs = 0;
        if (args.Length >= 3 && (!int.TryParse(args[2], out slowDelayMs) || slowDelayMs < 0))
        {
            Console.Error.WriteLine($"[Client] Invalid slow_delay_ms: {args[2]} (must be >= 0)");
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

        using TcpClient client = new() { NoDelay = true };
        using CancellationTokenRegistration cancelReg = cts.Token.Register(() =>
        {
            try { client.Close(); } catch { }
        });

        try
        {
            await client.ConnectAsync(ip, port, cts.Token);
            Console.WriteLine($"[Client] Connected to {ip}:{port} | slow_delay = {slowDelayMs}ms");

            using NetworkStream stream = client.GetStream();
            byte[] helloBytes = Encoding.UTF8.GetBytes("HELLO\n");
            await stream.WriteAsync(helloBytes.AsMemory(), cts.Token);

            using StreamReader reader = new(stream, new UTF8Encoding(false));

            while (!cts.Token.IsCancellationRequested)
            {
                string? line = await reader.ReadLineAsync(cts.Token);
                if (line is null)
                {
                    Console.WriteLine("[Client] Server closed connection.");
                    break;
                }

                StockConsoleRenderer.WriteLine(line);

                if (slowDelayMs > 0)
                {
                    await Task.Delay(slowDelayMs, cts.Token);
                }
            }

            return 0;
        }
        catch (OperationCanceledException)
        {
            Console.WriteLine("[Client] Stopped.");
            return 0;
        }
        catch (Exception ex) when (ex is SocketException or IOException or ObjectDisposedException)
        {
            if (cts.IsCancellationRequested)
            {
                Console.WriteLine("[Client] Stopped.");
                return 0;
            }

            Console.Error.WriteLine($"[Client] Connection error: {ex.Message}");
            return 1;
        }
    }
}
