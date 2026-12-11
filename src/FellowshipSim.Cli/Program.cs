using System.CommandLine;
using System.CommandLine.Help;
using System.CommandLine.Invocation;
using System.Text.Json;
using FellowshipSim.Cli;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Reports;

var command = new SimfellCommand();
command.SetAction(RunAsync);
var parse = command.Parse(args, SimfellCommand.ParserConfiguration);
var usageError = parse.Action as ParseErrorAction;
string[] directiveErrors = parse.Action is HelpAction ? [] : [.. SimfellCommand.DirectiveErrors(parse)];
if (usageError == null && directiveErrors.Length == 0) return await parse.InvokeAsync();
foreach (string directiveError in directiveErrors) Console.Error.WriteLine(directiveError);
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
return 2;

static async Task<int> RunAsync(ParseResult parse, CancellationToken cancel)
{
    var options = CliOptions.Of(parse);
    TextWriter output = parse.InvocationConfiguration.Output, error = parse.InvocationConfiguration.Error;

    string[] paths = [.. options.ProfilePaths.Select(Path.GetFullPath)];
    if (paths.FirstOrDefault(p => !File.Exists(p)) is { } missing)
    {
        error.WriteLine($"simfell: no profile at {missing}");
        return 1;
    }

    string? fightPath = options.ImportFightPath == null ? null : Path.GetFullPath(options.ImportFightPath);
    if (fightPath != null && !File.Exists(fightPath))
    {
        error.WriteLine($"simfell: no fight at {fightPath}");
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
            text = CliOptions.WithDefaultActionList(path, await File.ReadAllTextAsync(path, cancel));
            (sim, bool currentPatch) = await (options with { ImportFightPath = fightPath }).ImportAsync(text, engine, cancel);
            if (!currentPatch) error.WriteLine($"simfell: {fightPath} is a fight of a patch before {FellowshipSim.Logs.GamePatch.Current.Name}, the patch the engine models.");
        }
        catch (FormatException e)
        {
            error.WriteLine($"simfell: {path}: {e.Message}");
            return 1;
        }
        catch (CliUsageException e)
        {
            error.WriteLine($"simfell: {e.Message}");
            return 2;
        }
        catch (SimEngineException e)
        {
            error.WriteLine($"simfell: {fightPath}: {e.Message}");
            return 1;
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
            error.WriteLine("simfell: the sim was cancelled.");
            return 130;
        }
        if (options.PrintProfile) return await WriteAsync(sim.Format(), options.OutputPath, output, error);
        if (string.IsNullOrWhiteSpace(sim.Profile.ActionList))
        {
            error.WriteLine($"simfell: {path} has no actions lines, so the hero casts nothing.");
            return 1;
        }
        sims.Add((fightPath == null ? options.Text(text) : sim.Format(), sim));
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
            return 130;
        }
        catch (SimEngineException e)
        {
            progress.Clear();
            error.WriteLine($"simfell: {e.Message}");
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

static async Task<int> WriteAsync(string text, string? outputPath, TextWriter output, TextWriter error)
{
    if (outputPath == null)
    {
        output.Write(text);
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
        error.WriteLine($"simfell: {e.Message}");
        return 1;
    }
    return 0;
}
