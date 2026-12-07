using System.Text.Json;
using FellowshipSim.Engine;
using FellowshipSim.Engine.BulkSim;

namespace FellowshipSim.Cli;

public static class BulkSimCommand
{
    public static string Format(BulkSimReport report, CliOutputFormat format) => format switch
    {
        CliOutputFormat.Json => JsonSerializer.Serialize(report, new JsonSerializerOptions(JsonSerializerOptions.Web) { WriteIndented = true }) + Environment.NewLine,
        CliOutputFormat.Html => BulkSimReportWriter.Write(report),
        _ => BulkSimTextTable.Format(report),
    };

    public static async Task<int> RunAsync(CliOptions options, CancellationToken ct)
    {
        var entries = new List<BulkSimEntry>(options.ProfilePaths.Count);
        foreach (string profilePath in options.ProfilePaths)
        {
            string path = Path.GetFullPath(profilePath);
            if (!File.Exists(path))
            {
                Console.Error.WriteLine($"simfell: no profile at {path}");
                return 1;
            }
            string text;
            try
            {
                text = options.Text(File.ReadAllText(path));
            }
            catch (FormatException e)
            {
                Console.Error.WriteLine($"simfell: {path}: {e.Message}");
                return 1;
            }
            if (string.IsNullOrWhiteSpace(SimProfile.Parse(text).Profile.ActionList))
            {
                Console.Error.WriteLine($"simfell: {path} has no actions lines, so the hero casts nothing.");
                return 1;
            }
            entries.Add(new BulkSimEntry(text));
        }

        var progress = new BulkSimProgressLine(Console.Error);
        BulkSimReport report;
        try
        {
            report = await BulkSimRun.RunAsync(new LocalSimEngine(), entries, progress, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            progress.Clear();
            Console.Error.WriteLine("simfell: the sim was cancelled.");
            return 130;
        }
        catch (SimEngineException e)
        {
            progress.Clear();
            Console.Error.WriteLine($"simfell: {e.Message}");
            return 1;
        }
        progress.Clear();

        return await CliOutput.WriteAsync(Format(report, options.Format), options.OutputPath);
    }
}
