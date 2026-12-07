using System.Text.Json;
using FellowshipSim.Cli;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;

CliOptions? options;
try
{
    options = CliOptions.Parse(args);
}
catch (CliUsageException e)
{
    Console.Error.WriteLine($"simfell: {e.Message}");
    Console.Error.WriteLine("Run simfell --help for the options.");
    return 2;
}
if (options == null)
{
    Console.Out.Write(CliOptions.Usage);
    Console.Out.WriteLine();
    return 0;
}

string[] paths = [.. options.ProfilePaths.Select(Path.GetFullPath)];
if (paths.FirstOrDefault(p => !File.Exists(p)) is { } missing)
{
    Console.Error.WriteLine($"simfell: no profile at {missing}");
    return 1;
}

string? fightPath = options.ImportFightPath == null ? null : Path.GetFullPath(options.ImportFightPath);
if (fightPath != null && !File.Exists(fightPath))
{
    Console.Error.WriteLine($"simfell: no fight at {fightPath}");
    return 1;
}

var engine = new LocalSimEngine();
var sims = new List<(string Text, SimProfile Sim)>(paths.Length);
foreach (string path in paths)
{
    SimProfile sim;
    string text;
    try
    {
        text = File.ReadAllText(path);
        (sim, bool currentPatch) = await (options with { ImportFightPath = fightPath }).ImportAsync(text, engine);
        if (!currentPatch) Console.Error.WriteLine($"simfell: {fightPath} is a fight of a patch before {FellowshipSim.Logs.GamePatch.Current.Name}, the patch the engine models.");
    }
    catch (FormatException e)
    {
        Console.Error.WriteLine($"simfell: {path}: {e.Message}");
        return 1;
    }
    catch (CliUsageException e)
    {
        Console.Error.WriteLine($"simfell: {e.Message}");
        return 2;
    }
    catch (SimEngineException e)
    {
        Console.Error.WriteLine($"simfell: {fightPath}: {e.Message}");
        return 1;
    }
    if (options.PrintProfile) return await WriteAsync(sim.Format(), options.OutputPath);
    if (string.IsNullOrWhiteSpace(sim.Profile.ActionList))
    {
        Console.Error.WriteLine($"simfell: {path} has no actions lines, so the hero casts nothing.");
        return 1;
    }
    sims.Add((fightPath == null ? options.Text(text) : sim.Format(), sim));
}

using var cancel = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cancel.Cancel();
};

var results = new List<SimResult>(sims.Count);
var rows = new List<SimProfileReportRow>(sims.Count);
foreach (var (text, sim) in sims)
{
    var progress = new ProgressLine(Console.Error, sim.Profile.Build.Name, results.Count, sims.Count);
    try
    {
        var result = await engine.SimulateAsync(sim.Profile, sim.Settings, progress, cancel.Token);
        rows.Add(SimProfileReportRow.Of(text, sim, result));
        results.Add(result);
    }
    catch (OperationCanceledException) when (cancel.IsCancellationRequested)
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
}

if (results.Count == 1 && options.Format != CliOutputFormat.Html)
{
    return await WriteAsync(options.Format == CliOutputFormat.Json
        ? JsonSerializer.Serialize(results[0], JsonSerializerOptions.Web) + Environment.NewLine
        : TextSummary.Format(results[0]), options.OutputPath);
}

var report = new SimProfileReport(FellowshipSim.Logs.GamePatch.Current, DateTime.UtcNow, rows);
return await WriteAsync(options.Format switch
{
    CliOutputFormat.Json => JsonSerializer.Serialize(report, new JsonSerializerOptions(JsonSerializerOptions.Web) { WriteIndented = true }) + Environment.NewLine,
    CliOutputFormat.Html => SimProfileReportWriter.Render(report),
    _ => TextSummary.Format(report),
}, options.OutputPath);

static async Task<int> WriteAsync(string text, string? outputPath)
{
    if (outputPath == null)
    {
        Console.Out.Write(text);
        return 0;
    }
    try
    {
        string output = Path.GetFullPath(outputPath);
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        await File.WriteAllTextAsync(output, text, CancellationToken.None);
    }
    catch (Exception e) when (e is IOException or UnauthorizedAccessException)
    {
        Console.Error.WriteLine($"simfell: {e.Message}");
        return 1;
    }
    return 0;
}
