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

using var cancel = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cancel.Cancel();
};

if (options.ProfilePaths.Count > 1) return await BulkSimCommand.RunAsync(options, cancel.Token);

string path = Path.GetFullPath(options.ProfilePath);
if (!File.Exists(path))
{
    Console.Error.WriteLine($"simfell: no profile at {path}");
    return 1;
}

string? fightPath = options.ImportFightPath == null ? null : Path.GetFullPath(options.ImportFightPath);
if (fightPath != null && !File.Exists(fightPath))
{
    Console.Error.WriteLine($"simfell: no fight at {fightPath}");
    return 1;
}

var engine = new LocalSimEngine();
SimProfile sim;
try
{
    (sim, bool currentPatch) = await (options with { ImportFightPath = fightPath }).ImportAsync(File.ReadAllText(path), engine);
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
if (options.PrintProfile) return await CliOutput.WriteAsync(sim.Format(), options.OutputPath);
var (profile, settings) = (sim.Profile, sim.Settings);
if (string.IsNullOrWhiteSpace(profile.ActionList))
{
    Console.Error.WriteLine($"simfell: {path} has no actions lines, so the hero casts nothing.");
    return 1;
}

var progress = new ProgressLine(Console.Error);
SimResult result;
try
{
    result = await engine.SimulateAsync(profile, settings, progress, cancel.Token);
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

return await CliOutput.WriteAsync(options.Format == CliOutputFormat.Json
    ? JsonSerializer.Serialize(result, JsonSerializerOptions.Web) + Environment.NewLine
    : TextSummary.Format(result), options.OutputPath);
