using System.Text.Json;

namespace StockTicker.Shared;

public class AppConfig
{
    public string ServerIp { get; set; } = "127.0.0.1";
    public int Port { get; set; } = 5000;
    public int HeartbeatIntervalSeconds { get; set; } = 5;
    public int TimeoutSeconds { get; set; } = 15;
    public int ConnectTimeoutSeconds { get; set; } = 5;
    public int DefaultSymbolCount { get; set; } = 20;
    public int DefaultIntervalMs { get; set; } = 500;
    public int MaxFrameSizeBytes { get; set; } = 65536; // 64 KB

    public static AppConfig Load(string path = "appsettings.json")
    {
        if (!File.Exists(path))
            return new AppConfig();

        var json = File.ReadAllText(path);
        return JsonSerializer.Deserialize<AppConfig>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? new AppConfig();
    }
}
