namespace StockClient;

/// <summary>
/// Hiển thị bản tin chứng khoán giữ nguyên định dạng văn bản gốc;
/// tô màu nhẹ khi chạy trực tiếp trên cửa sổ Console tương tác.
/// </summary>
internal static class StockConsoleRenderer
{
    public static void WriteLine(string line)
    {
        if (Console.IsOutputRedirected)
        {
            Console.WriteLine(line);
            return;
        }

        ConsoleColor original = Console.ForegroundColor;
        try
        {
            if (line.StartsWith("SNAPSHOT ", StringComparison.Ordinal))
            {
                WriteTaggedLine(line, ConsoleColor.Cyan, highlightDeltas: false);
            }
            else if (line.StartsWith("UPDATE ", StringComparison.Ordinal))
            {
                WriteTaggedLine(line, ConsoleColor.Cyan, highlightDeltas: true);
            }
            else if (line.StartsWith("ERR ", StringComparison.Ordinal))
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine(line);
            }
            else if (line == "PONG")
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine(line);
            }
            else
            {
                Console.WriteLine(line);
            }
        }
        finally
        {
            Console.ForegroundColor = original;
        }
    }

    private static void WriteTaggedLine(string line, ConsoleColor headerColor, bool highlightDeltas)
    {
        int pipeIndex = line.IndexOf('|');
        if (pipeIndex < 0)
        {
            Console.ForegroundColor = headerColor;
            Console.WriteLine(line);
            return;
        }

        Console.ForegroundColor = headerColor;
        Console.Write(line[..(pipeIndex + 1)]);

        string body = line[(pipeIndex + 1)..];
        string[] entries = body.Split(';');

        for (int i = 0; i < entries.Length; i++)
        {
            if (i > 0)
            {
                Console.ForegroundColor = ConsoleColor.DarkGray;
                Console.Write(';');
            }

            string entry = entries[i];
            if (!highlightDeltas)
            {
                Console.ForegroundColor = ConsoleColor.Gray;
                Console.Write(entry);
                continue;
            }

            int parenStart = entry.IndexOf('(');
            if (parenStart < 0)
            {
                Console.ForegroundColor = ConsoleColor.Gray;
                Console.Write(entry);
                continue;
            }

            string prefix = entry[..parenStart];
            string deltaPart = entry[parenStart..];

            Console.ForegroundColor = ConsoleColor.White;
            Console.Write(prefix);

            if (deltaPart.StartsWith("(+", StringComparison.Ordinal))
            {
                Console.ForegroundColor = ConsoleColor.Green;
            }
            else if (deltaPart.StartsWith("(-", StringComparison.Ordinal))
            {
                Console.ForegroundColor = ConsoleColor.Red;
            }
            else
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
            }

            Console.Write(deltaPart);
        }

        Console.WriteLine();
    }
}
