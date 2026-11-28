namespace FellowshipSim.Engine.Replay;

/// <summary>
/// The player's application lines of one effect on enemies (<c>applydebuff</c>, <c>applydebuffstack</c>,
/// <c>refreshdebuff</c>), for an application on several enemies at once whose enemies the log names
/// (<see cref="IOutcomeSource.SelectApplicationTargets"/>). One application takes the unclaimed lines of the cluster
/// nearest the engine's moment within <see cref="ReplayOptions.AuraToleranceSeconds"/>: the lines within
/// <see cref="ReplayOptions.SameTickSeconds"/> of that line, one for each enemy. Combat logs (<c>EntropicBurstLogTests</c>, six
/// Aeona slices): Entropic Burst's eruption logs one line on each enemy it reaches, within a few milliseconds.
/// </summary>
public sealed class LoggedApplications
{
    private readonly List<LogAura> _lines;
    private readonly HashSet<LogAura> _claimed = new(ReferenceEqualityComparer.Instance);

    public LoggedApplications(ReplayScript script, int effectLogId)
    {
        _lines = script.Observations.Auras
            .Where(a => a.AbilityId == effectLogId && a.Source.Id == script.Player.Id && a.Target.Id != script.Player.Id
                        && a.Type is "applydebuff" or "applydebuffstack" or "refreshdebuff")
            .OrderBy(a => a.Time)
            .ToList();
    }

    /// <summary>The engine's enemies of the application now (<see cref="Claim"/>).</summary>
    public IReadOnlyList<EnemyTarget> Enemies(SimulationContext ctx, ReplayOptions options)
    {
        var units = Claim(ctx.CurrentTime.TotalSeconds, options);
        var enemies = new List<EnemyTarget>(units.Count);
        foreach (var unit in units)
        {
            if (ctx.FindEnemy(unit.Id, unit.Instance) is { } enemy) enemies.Add(enemy);
        }
        return enemies;
    }

    /// <summary>The enemies of the application at <paramref name="now"/>; none when the log has no lines then.</summary>
    public IReadOnlyList<UnitRef> Claim(double now, ReplayOptions options)
    {
        LogAura? first = null;
        foreach (var line in _lines)
        {
            if (line.Time < now - options.AuraToleranceSeconds || _claimed.Contains(line)) continue;
            if (line.Time > now + options.AuraToleranceSeconds) break;
            if (first == null || Math.Abs(line.Time - now) < Math.Abs(first.Time - now) - options.SameTickSeconds) first = line;
        }
        if (first == null) return [];
        var targets = new List<UnitRef>();
        foreach (var line in _lines)
        {
            if (line.Time < first.Time - options.SameTickSeconds || _claimed.Contains(line)) continue;
            if (line.Time > first.Time + options.SameTickSeconds) break;
            if (targets.Contains(line.Target)) continue;
            _claimed.Add(line);
            targets.Add(line.Target);
        }
        return targets;
    }
}
