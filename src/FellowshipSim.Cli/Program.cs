using System.CommandLine;
using System.CommandLine.Help;
using System.CommandLine.Invocation;
using System.Text.Json;
using FellowshipSim.Cli;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Ranking;
using FellowshipSim.Reports;

const int UsageExitCode = 2;
const int CancelledExitCode = 130;

var command = new SimfellCommand();
command.SetAction(RunAsync);
var parse = command.Parse(args, SimfellCommand.ParserConfiguration);
var usageError = parse.Action as ParseErrorAction;
string[] directiveErrors = parse.Action is HelpAction ? [] : [.. SimfellCommand.DirectiveErrors(parse)];
if (usageError == null && directiveErrors.Length == 0) return await parse.InvokeAsync();
foreach (var directiveError in directiveErrors) Console.Error.WriteLine(directiveError);
if (usageError == null)
{
    Console.Error.WriteLine();
}
else
{
    usageError.ShowHelp = false;
    usageError.ShowTypoCorrections = false;
    parse.Invoke();
}
Console.Error.WriteLine("Run simfell --help for the options.");
return UsageExitCode;

static async Task<int> RunAsync(ParseResult parse, CancellationToken cancel)
{
    var options = CliOptions.Of(parse);
    var output = parse.InvocationConfiguration.Output;
    var error = parse.InvocationConfiguration.Error;

    string[] paths = [.. options.ProfilePaths.Select(Path.GetFullPath)];
    if (paths.FirstOrDefault(p => !File.Exists(p)) is { } missing)
    {
        error.WriteLine($"simfell: no profile at {missing}");
        return 1;
    }

    var fightPath = options.ImportFightPath == null ? null : Path.GetFullPath(options.ImportFightPath);
    if (fightPath != null && !File.Exists(fightPath))
    {
        error.WriteLine($"simfell: no fight at {fightPath}");
        return 1;
    }

    var engine = new LocalSimEngine();
    var sims = new List<SimulatedProfile>(paths.Length);
    foreach (var path in paths)
    {
        SimProfileFile file;
        var ofFile = new List<SimulatedProfile>();
        try
        {
            file = SimProfileFile.Parse(options.WithOverrides(await File.ReadAllTextAsync(path, cancel)));
            var oldPatch = false;
            foreach (var profile in file.Profiles)
            {
                var text = CliOptions.WithDefaultActionList(path, profile.Text);
                var (sim, currentPatch) = await (options with { ImportFightPath = fightPath }).ImportAsync(text, engine, cancel);
                oldPatch |= !currentPatch;
                ofFile.Add(new SimulatedProfile(fightPath == null ? options.Text(text) : sim.Format(), sim));
            }
            if (oldPatch) error.WriteLine($"simfell: {fightPath} is a fight of a patch before {FellowshipSim.Logs.GamePatch.Current.Name}, the patch the engine models.");
        }
        catch (FormatException exception)
        {
            error.WriteLine($"simfell: {path}: {options.ProblemText(exception)}");
            return 1;
        }
        catch (CliUsageException exception)
        {
            error.WriteLine($"simfell: {exception.Message}");
            return UsageExitCode;
        }
        catch (SimEngineException exception)
        {
            error.WriteLine($"simfell: {fightPath}: {exception.Message}");
            return 1;
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
            error.WriteLine("simfell: the sim was cancelled.");
            return CancelledExitCode;
        }
        if (options.PrintProfile) return await WriteAsync(file.Format(ofFile[0].Sim), options.OutputPath, output, error);
        if (ofFile.Any(s => string.IsNullOrWhiteSpace(s.Sim.Profile.ActionList)))
        {
            error.WriteLine($"simfell: {path} has no actions lines, so the hero casts nothing.");
            return 1;
        }
        sims.AddRange(ofFile);
    }

    if (options.Ranking is { } ranking)
    {
        if (sims.Count == 1) return await RankAsync(options, ranking, engine, sims[0].Sim, output, error, cancel);
        error.WriteLine($"simfell: --rank ranks changes to one profile, and {paths[0]} has {sims.Count}.");
        return UsageExitCode;
    }

    var results = new List<SimResult>(sims.Count);
    var rows = new List<SimProfileReportRow>(sims.Count);
    foreach (var (text, sim) in sims)
    {
        var progress = new ProgressLine(error, sim.Profile.Build.Name, results.Count, sims.Count);
        try
        {
            var result = await engine.SimulateAsync(sim.Profile, sim.Settings, progress, cancel);
            rows.Add(SimProfileReportRow.Of(text, sim, result));
            results.Add(result);
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
            progress.Clear();
            error.WriteLine("simfell: the sim was cancelled.");
            return CancelledExitCode;
        }
        catch (SimEngineException exception)
        {
            progress.Clear();
            error.WriteLine($"simfell: {exception.Message}");
            return 1;
        }
        progress.Clear();
    }

    if (results.Count == 1 && options.Format != CliOutputFormat.Html)
    {
        return await WriteAsync(options.Format == CliOutputFormat.Json
            ? JsonSerializer.Serialize(results[0], JsonSerializerOptions.Web) + Environment.NewLine
            : TextSummary.Format(results[0]), options.OutputPath, output, error);
    }

    var report = new SimProfileReport(FellowshipSim.Logs.GamePatch.Current, DateTime.UtcNow, rows);
    return await WriteAsync(options.Format switch
    {
        CliOutputFormat.Json => JsonSerializer.Serialize(report, new JsonSerializerOptions(JsonSerializerOptions.Web) { WriteIndented = true }) + Environment.NewLine,
        CliOutputFormat.Html => SimProfileReportWriter.Render(report, results),
        _ => TextSummary.Format(report),
    }, options.OutputPath, output, error);
}

static async Task<int> RankAsync(CliOptions options, RankingOptions ranking, LocalSimEngine engine, SimProfile sim, TextWriter output, TextWriter error,
    CancellationToken cancel)
{
    var progress = new ProgressLine(error);
    RankedBuild ranked;
    try
    {
        if (ranking.WarningFor(sim, RankingOptions.Limits) is { } warning) error.WriteLine($"simfell: {warning}");
        ranked = await ranking.RunAsync(engine, sim, progress, cancel);
    }
    catch (OperationCanceledException) when (cancel.IsCancellationRequested)
    {
        progress.Clear();
        error.WriteLine("simfell: the ranking was cancelled.");
        return CancelledExitCode;
    }
    catch (CliUsageException exception)
    {
        progress.Clear();
        error.WriteLine($"simfell: {exception.Message}");
        return UsageExitCode;
    }
    catch (SimEngineException exception)
    {
        progress.Clear();
        error.WriteLine($"simfell: {exception.Message}");
        return 1;
    }
    progress.Clear();
    return await WriteAsync(options.Format switch
    {
        CliOutputFormat.Json => JsonSerializer.Serialize(ranked.Ranking, JsonSerializerOptions.Web) + Environment.NewLine,
        CliOutputFormat.Html => RankingReportWriter.Render(ranked, FellowshipSim.Logs.GamePatch.Current, DateTime.UtcNow),
        _ => RankingSummary.Format(ranked),
    }, options.OutputPath, output, error);
}

static async Task<int> WriteAsync(string text, string? outputPath, TextWriter output, TextWriter error)
{
    if (outputPath == null)
    {
        output.Write(text);
        return 0;
    }
    try
    {
        var path = Path.GetFullPath(outputPath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(path, text, CancellationToken.None);
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
    {
        error.WriteLine($"simfell: {exception.Message}");
        return 1;
    }
    return 0;
}
