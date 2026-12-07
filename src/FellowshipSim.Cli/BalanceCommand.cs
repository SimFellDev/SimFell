using System.Text.Json;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Balance;

namespace FellowshipSim.Cli;

public static class BalanceCommand
{
    public const string Name = "balance";

    public static string Format(BalanceReport report, BalanceFormat format) => format switch
    {
        BalanceFormat.Json => JsonSerializer.Serialize(report, new JsonSerializerOptions(JsonSerializerOptions.Web) { WriteIndented = true }) + Environment.NewLine,
        BalanceFormat.Html => BalanceReportWriter.Write(report),
        _ => BalanceTextTable.Format(report),
    };

    public static async Task<int> RunAsync(IReadOnlyList<string> args, CancellationToken ct)
    {
        BalanceOptions? options;
        try
        {
            options = BalanceOptions.Parse(args);
        }
        catch (CliUsageException e)
        {
            Console.Error.WriteLine($"simfell balance: {e.Message}");
            Console.Error.WriteLine("Run simfell balance --help for the options.");
            return 2;
        }
        if (options == null)
        {
            Console.Out.Write(BalanceOptions.Usage);
            Console.Out.WriteLine();
            return 0;
        }

        var progress = new BalanceProgressLine(Console.Error);
        BalanceReport report;
        try
        {
            var plan = BalancePlan.For(options.Settings, options.Replacements);
            report = await BalanceRun.RunAsync(new LocalSimEngine(), plan, progress, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            progress.Clear();
            Console.Error.WriteLine("simfell balance: the run was cancelled.");
            return 130;
        }
        catch (SimEngineException e)
        {
            progress.Clear();
            Console.Error.WriteLine($"simfell balance: {e.Message}");
            return 1;
        }
        progress.Clear();

        string text = Format(report, options.Format);
        if (options.OutputPath == null)
        {
            Console.Out.Write(text);
            return 0;
        }
        try
        {
            string path = Path.GetFullPath(options.OutputPath);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllTextAsync(path, text, CancellationToken.None);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"simfell balance: {e.Message}");
            return 1;
        }
        return 0;
    }
}
