namespace StockServer;

public static class Protocol
{
    public const string CmdHello = "HELLO";
    public const string CmdPing = "PING";
    public const string CmdQuit = "QUIT";

    public const string RespPong = "PONG";
    public const string ErrUnknownCommand = "ERR Unknown command (supported: HELLO, PING, QUIT)";

    public const int MaxQueueSize = 200;
    public const int MaxControlQueueSlack = 32;
    public const int MaxLineLength = 4096;
    public const int MinTickIntervalMs = 50;

    public static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan ShutdownTimeout = TimeSpan.FromSeconds(3);

    public static string EnsureNewLine(string line) =>
        line.EndsWith('\n') ? line : line + "\n";
}
