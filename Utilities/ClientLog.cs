namespace SmartCampus.Client.Utilities;

internal static class ClientLog
{
    private static readonly object Gate = new();
    private static readonly string DirectoryPath = Path.Combine(AppContext.BaseDirectory, "logs");

    public static void Write(string message)
    {
        try
        {
            Directory.CreateDirectory(DirectoryPath);
            var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {message}{Environment.NewLine}";
            lock (Gate)
            {
                File.AppendAllText(Path.Combine(DirectoryPath, $"client-{DateTime.Now:yyyyMMdd}.log"), line);
            }
        }
        catch
        {
        }
    }
}
