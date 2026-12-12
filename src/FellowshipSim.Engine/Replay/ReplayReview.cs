using FellowshipSim.Core;

namespace FellowshipSim.Engine.Replay;

public static class ReplayReview
{
    public static ReviewArtifacts Run(ReadOnlyMemory<byte> rawFight, int playerId, ReplayOptions? options = null,
        IProgress<string>? progress = null, CancellationToken cancellationToken = default) =>
        Run(new RawFightHolder(rawFight), playerId, options, progress, cancellationToken);

    public static ReviewArtifacts Run(RawFightHolder rawFight, int playerId, ReplayOptions? options = null,
        IProgress<string>? progress = null, CancellationToken cancellationToken = default) =>
        Replay(ScriptJson(rawFight, playerId, progress), playerId, options, progress, cancellationToken);

    private static byte[] ScriptJson(RawFightHolder rawFight, int playerId, IProgress<string>? progress)
    {
        var raw = rawFight.Take();
        var players = ReplayScriptBuilder.Players(raw.Span);
        var player = players.FirstOrDefault(p => p.Id == playerId)
            ?? throw new ArgumentException($"Player {playerId} did not take part in fight {RawFightHead.Read(raw.Span)[RawFightFile.Fight][FellowshipLogsFields.Id].Element}.");
        if (!ReplayDriver.SupportsHero(player.Hero))
        {
            throw new NotSupportedException($"{player.Name} plays {player.Hero}, which is not supported yet (supported: {string.Join(", ", Catalog.Heroes.Keys)}).");
        }

        progress?.Report("Building the replay script");
        return ReplayScriptBuilder.Build(raw, playerId);
    }

    private static ReviewArtifacts Replay(byte[] scriptJson, int playerId, ReplayOptions? options, IProgress<string>? progress,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        progress?.Report("Replaying the fight");
        return Run(ReplayScript.FromJson(scriptJson), scriptJson, playerId, options, cancellationToken);
    }

    public static ReviewArtifacts Run(ReplayScript script, byte[] scriptJson, int playerId, ReplayOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        options ??= new ReplayOptions { StopOnFirstFailure = false };
        var hero = ReplayDriver.CreateHero(script);
        var result = new ReplayDriver(hero, script, options).Run(cancellationToken);
        return Artifacts(result, script, scriptJson, playerId);
    }

    public static ReviewArtifacts Artifacts(ReplayResult result, ReplayScript script, byte[] scriptJson, int playerId)
    {
        var id = ReplayLibrary.ReviewId(script.ReportCode, script.FightId, playerId);
        var (engineDamage, logDamage) = ReplayReportWriter.DamageTotals(result);
        var summary = new ReviewSummary(id, script.ReportCode, script.FightId, script.FightName, script.FightDate, playerId,
            result.PlayerName, script.Player.Hero, result.PassedSteps, result.Steps.Count, result.MatchedLogHits, result.LogHits,
            engineDamage, logDamage, result.ForcedCasts.Count, DateTime.UtcNow);

        return new ReviewArtifacts(summary, scriptJson, ReplayReportWriter.Render(result), ReplayReportWriter.Summary(result), HitsCsv(result),
            ReplayFindingsDocument.ForFight(new ReviewedFight(result, script, playerId)));
    }


    private static string HitsCsv(ReplayResult result)
    {
        var csv = new System.Text.StringBuilder("time,ability_id,ability,target,engine_amount,expected_low,expected_high,engine_crit,crit_chance,log_amount,log_crit,log_time,deviation,tick_fraction,player_auras,target_auras\n");
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        foreach (var hit in result.AllHits)
        {
            var name = hit.AbilityName.Replace(',', ' ');
            csv.Append(string.Format(inv, "{0:F3},{1},{2},{3},{4:F1},{5:F1},{6:F1},{7},{8:F4},{9},{10},{11},{12:F1},{13:F3},{14},{15}\n",
                hit.EngineTime, hit.AbilityId, name, hit.Target == null ? "" : $"{hit.Target.Id}.{hit.Target.Instance}",
                hit.EngineAmount, hit.ExpectedLow, hit.ExpectedHigh, hit.Crit ? 1 : 0, hit.CritChance,
                hit.Log == null ? "" : hit.Log.UnblockedAmount.ToString("F0", inv), hit.Log == null ? "" : (hit.Log.Crit ? "1" : "0"),
                hit.Log == null ? "" : hit.Log.Time.ToString("F3", inv), hit.Deviation, hit.TickFraction,
                AuraColumn(hit.State?.Hero.Auras), AuraColumn(hit.State?.Target?.Auras)));
        }
        return csv.ToString();
    }

    private static string AuraColumn(IReadOnlyList<EngineAura>? auras) => auras == null ? "" : string.Join(" ",
        auras.Where(a => a.LogId > 0).Select(a => a.LogId.ToString(System.Globalization.CultureInfo.InvariantCulture))
            .Concat(auras.Where(a => a.LogId <= 0).Select(a => a.Name.Replace(' ', '_').Replace(',', '_'))));
}
