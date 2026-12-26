using System.CommandLine;
using System.Globalization;
using System.Text.Json;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Engine.Simc;

namespace FellowshipSim.Cli;

public sealed record CliOptions(IReadOnlyList<string> ProfilePaths, IReadOnlyList<string> Lines, CliOutputFormat Format, string? ImportFightPath = null,
    string? Player = null, bool PrintProfile = false, string? OutputPath = null, RankingOptions? Ranking = null,
    IReadOnlyList<string>? OverrideLines = null)
{
    public static CliOptions Of(ParseResult parse)
    {
        var command = (SimfellCommand)parse.RootCommandResult.Command;
        return new CliOptions(parse.GetRequiredValue(command.Profile), [.. command.Lines(parse)],
            Enum.Parse<CliOutputFormat>(parse.GetRequiredValue(command.Format), ignoreCase: true), parse.GetValue(command.ImportFight),
            parse.GetValue(command.Player), parse.GetValue(command.PrintProfile), parse.GetValue(command.Output), RankingArguments.Of(parse),
            [.. (parse.GetValue(command.Override) ?? []).Select(o => EngineOverrideLine.Prefix + o)]);
    }

    public string WithOverrides(string fileText) => string.Concat((OverrideLines ?? []).Select(l => l + "\n")) + fileText;

    public string ProblemText(FormatException exception)
    {
        if (OverrideLines is not { Count: > 0 } lines || exception is not SimcLineException problem) return exception.Message;
        return problem.Line <= lines.Count
            ? $"--override {lines[problem.Line - 1][EngineOverrideLine.Prefix.Length..]}: {problem.Problem}."
            : new SimcLineException(problem.Part, problem.Line - lines.Count, problem.Text, problem.Problem).Message;
    }

    public async Task<ImportedSim> ImportAsync(string profileText, LocalSimEngine engine, CancellationToken ct = default)
    {
        var sim = Read(profileText);
        if (ImportFightPath == null) return new ImportedSim(sim, true);
        var fight = await File.ReadAllBytesAsync(ImportFightPath, ct);
        var imported = await engine.ImportFightAsync(fight, PlayerId(fight, Player!), sim.Profile, sim.Settings, ct);
        return imported.Text is { } text ? new ImportedSim(SimProfile.Parse(text), imported.CurrentPatch ?? true) : throw new SimEngineException(imported.Problem ?? "The fight gave no profile.");
    }

    public static int PlayerId(ReadOnlyMemory<byte> wholeFight, string player)
    {
        IReadOnlyList<FightPartyMember> members;
        try
        {
            members = FightParty.Read(wholeFight).Members;
        }
        catch (Exception exception) when (exception is ArgumentException or JsonException)
        {
            throw new SimEngineException(exception.Message, exception);
        }
        var member = int.TryParse(player, NumberStyles.None, CultureInfo.InvariantCulture, out var id)
            ? members.FirstOrDefault(m => m.ActorId == id)
            : members.FirstOrDefault(m => m.Name.Equals(player, StringComparison.OrdinalIgnoreCase));
        return member?.ActorId ?? throw new CliUsageException(
            $"--player is a player of the fight, not '{player}' ({string.Join(", ", members.Select(m => $"{m.ActorId} {m.Name} the {m.Hero}"))}).");
    }

    public SimProfile Read(string profileText)
    {
        var sim = SimProfile.Parse(string.Join('\n', [profileText, .. Lines]));
        var settings = sim.Settings;
        if (!sim.SettingKeys.Contains(SimProfile.Iterations) && settings.TargetError <= 0) settings = settings with { Iterations = DefaultSettings.Iterations };
        if (!sim.SettingKeys.Contains(SimProfile.Duration) && settings.Dungeon == null) settings = settings with { DurationSeconds = DefaultSettings.DurationSeconds };
        return sim with { Settings = settings };
    }

    public string Text(string profileText)
    {
        var sim = Read(profileText);
        var lines = new List<string> { profileText };
        lines.AddRange(Lines);
        if (!sim.SettingKeys.Contains(SimProfile.Iterations)) lines.Add(Line(SimProfile.Iterations, sim.Settings.Iterations));
        if (!sim.SettingKeys.Contains(SimProfile.Duration) && sim.Settings.Dungeon == null) lines.Add(Line(SimProfile.Duration, sim.Settings.DurationSeconds));
        return string.Join('\n', lines);
    }

    public static string WithDefaultActionList(string? path, string profileText)
    {
        if (profileText.Split('\n').Any(l => SimcProfile.IsActionLine(l.Trim()))) return profileText;
        if (SimcFile.Of(path, profileText).ProfileHero is not { } hero || DefaultActionLists.Read(hero, DefaultActionLists.DefaultName) is not { } list) return profileText;
        return $"{profileText.TrimEnd()}\n\n{list}";
    }

    public static readonly SimSettings DefaultSettings = new(Iterations: 100, DurationSeconds: 300);

    public static string Line(string key, double value) => $"{key}={value.ToString(CultureInfo.InvariantCulture)}";
}
