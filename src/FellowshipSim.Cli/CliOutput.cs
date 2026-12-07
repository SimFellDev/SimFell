namespace FellowshipSim.Cli;

public static class CliOutput
{
    public static async Task<int> WriteAsync(string text, string? outputPath)
    {
        if (outputPath == null)
        {
            Console.Out.Write(text);
            return 0;
        }
        try
        {
            string path = Path.GetFullPath(outputPath);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllTextAsync(path, text, CancellationToken.None);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"simfell: {e.Message}");
            return 1;
        }
        return 0;
    }
}
