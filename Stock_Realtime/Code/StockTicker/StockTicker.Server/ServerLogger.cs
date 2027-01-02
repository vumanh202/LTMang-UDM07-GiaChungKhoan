using System;
using System.IO;
using System.Text;

namespace StockTicker.Server
{
    public static class ServerLogger
    {
        private static readonly object _lock = new();
        private static readonly string _logDir = Path.Combine(AppContext.BaseDirectory, "logs");

        public static void Info(string message) => Write("INFO", message);
        public static void Warn(string message) => Write("WARN", message);
        public static void Error(string message) => Write("ERROR", message);

        private static void Write(string level, string message)
        {
            var now = DateTime.Now;
            string line = $"[{now:yyyy-MM-dd HH:mm:ss.fff}] [{level}] {message}";
            Console.WriteLine(line);

            lock (_lock)
            {
                try
                {
                    if (!Directory.Exists(_logDir))
                        Directory.CreateDirectory(_logDir);

                    string filePath = Path.Combine(_logDir, $"server-{now:yyyyMMdd}.log");
                    File.AppendAllText(filePath, line + Environment.NewLine, Encoding.UTF8);
                }
                catch
                {
                    // Tranh lam sap server neu ghi file log loi
                }
            }
        }
    }
}
