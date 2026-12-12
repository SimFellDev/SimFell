namespace FellowshipSim.Engine.Replay;

public sealed class LoggedApplications
{
    private readonly List<LogAura> _lines;
    private readonly HashSet<LogAura> _claimed = new(ReferenceEqualityComparer.Instance);

    public LoggedApplications(ReplayScript script, int effectLogId)
    {
        _lines = script.Observations.Auras
            .Where(a => a.AbilityId == effectLogId && a.Source.Id == script.Player.Id && a.Target.Id != script.Player.Id
                        && a.AuraType is LogAuraType.ApplyDebuff or LogAuraType.ApplyDebuffStack or LogAuraType.RefreshDebuff)
            .OrderBy(a => a.Time)
            .ToList();
    }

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
