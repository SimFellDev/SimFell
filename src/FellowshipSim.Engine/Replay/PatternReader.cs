using System.Globalization;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;

using static FellowshipSim.Engine.Replay.RawFightValue;

namespace FellowshipSim.Engine.Replay;

public static class PatternReader
{
    public static IReadOnlyList<string> KindNames { get; } = [AutoAttack, TankBuster, PhysicalHit, Spell, Aoe, Dot];

    public const string AutoAttack = "auto_attack", TankBuster = "tank_buster", PhysicalHit = "physical_hit", Spell = "spell", Aoe = "aoe", Dot = "dot";

    public const double CastSeconds = 0.1;

    public const int AreaMembers = 3;

    public const double TankBusterBaseAmount = 1000;

    public const double BurstGapSeconds = 2;

    public const double TickRunGapPeriods = 2;

    public const double DefaultTickGapSeconds = 1.5;

    public static IReadOnlyList<IncomingHitKind> FromFight(ReadOnlyMemory<byte> wholeFight, int? playerId = null) => Read(wholeFight, playerId).Kinds();

    public static PatternReading Read(ReadOnlyMemory<byte> wholeFight, int? playerId = null, string? fight = null)
    {
        var party = FightParty.Read(wholeFight);
        if (playerId is { } id && party.Members.All(m => m.ActorId != id)) throw new ArgumentException($"The fight has no player with actor ID {id}.");
        var prepared = Prepare(wholeFight, party, ref fight);
        var (hits, terms, landed, tank, creatureOf) = (prepared.Hits, prepared.Terms, prepared.Landed, prepared.Tank, prepared.CreatureOf);
        double BaseOf(Hit hit) => hit.Avoided ? landed.GetValueOrDefault(new TargetAbility(hit.Target, hit.Ability)) : hit.Base;
        bool Periodic(Hit hit) => hit.Tick || terms[hit].Creature is { Period: > 0, Duration: > 0 };

        var reading = new PatternReading();
        reading.AddFight(prepared.BossSeconds, prepared.TrashSeconds, party.Members.Count);
        double PhaseSeconds(Hit hit) => PhaseTime(hit.Phase == IncomingHitPhase.Boss ? prepared.BossWindows : prepared.CombatWindows,
            hit.Phase == IncomingHitPhase.Boss ? null : prepared.BossWindows, hit.Time) / SimTime.MillisecondsPerSecond;
        return Group(reading, hits, terms, BaseOf, Periodic, PhaseSeconds, tank, creatureOf, fight!, prepared.Start);
    }

    private static double PhaseTime(List<TimeWindow> windows, List<TimeWindow>? less, double time)
    {
        static double Before(List<TimeWindow> windowList, double time) => windowList.Sum(x => Math.Max(0, Math.Min(time, x.End) - x.Start));
        return Before(windows, time) - (less == null ? 0 : Before(less, time));
    }

    internal static IReadOnlyList<LoggedHit> Hits(ReadOnlyMemory<byte> wholeFight)
    {
        var party = FightParty.Read(wholeFight);
        string? fight = null;
        var prepared = Prepare(wholeFight, party, ref fight);
        return [.. prepared.Hits.OrderBy(h => h.Time).Select(h =>
        {
            var (school, preset, _) = prepared.Terms[h];
            var flags = EffectCalculationPresets.ByName(preset)?.Flags ?? default;
            var counted = (h.Avoided ? prepared.Landed.GetValueOrDefault(new TargetAbility(h.Target, h.Ability)) : h.Base) * prepared.Difficulty;
            return new LoggedHit(h.Time / SimTime.MillisecondsPerSecond, h.Phase, h.Target, h.Ability, DamageTakenShares.ClassOf(school, flags), h.Avoided,
                h.Base * prepared.Difficulty, counted, h.Amount, h.Absorbed, h.AbsorbLeft, flags, h.HitType == (int)RawHitType.Immune);
        })];
    }

    internal static bool HasDamageScale(ReadOnlyMemory<byte> wholeFight)
    {
        using var summary = WholeFight.ToDungeonFight(wholeFight);
        var fight = new RawFightValue(summary.RootElement)[RawFightFile.Fight];
        return LoggedDifficulty.Of(Int(fight[FellowshipLogsFields.DifficultyLevel]) ?? 0, Int(fight[FellowshipLogsFields.GameMode])) != null;
    }

    private sealed record Prepared(List<Hit> Hits, Dictionary<Hit, PatternTerms> Terms,
        Dictionary<TargetAbility, double> Landed, double BossSeconds, double TrashSeconds, int? Tank, Dictionary<int, int> CreatureOf, double Difficulty,
        List<TimeWindow> BossWindows, List<TimeWindow> CombatWindows, double Start);

    internal static IReadOnlyList<TimeWindow> BossWindows(ReadOnlyMemory<byte> wholeFight)
    {
        string? fight = null;
        return Prepare(wholeFight, FightParty.Read(wholeFight), ref fight).BossWindows;
    }

    internal static FightPhaseWindows PhaseWindows(
        ReadOnlyMemory<byte> wholeFight)
    {
        string? fight = null;
        var prepared = Prepare(wholeFight, FightParty.Read(wholeFight), ref fight);
        var head = RawFightHead.Read(wholeFight.Span);
        var end = Num(head[RawFightFile.Fight][FellowshipLogsFields.EndTime]);
        return new FightPhaseWindows([.. prepared.BossWindows.Select(w => new TimeWindow((w.Start - prepared.Start) / SimTime.MillisecondsPerSecond, (w.End - prepared.Start) / SimTime.MillisecondsPerSecond))],
            [.. prepared.CombatWindows.Select(w => new TimeWindow((w.Start - prepared.Start) / SimTime.MillisecondsPerSecond, (w.End - prepared.Start) / SimTime.MillisecondsPerSecond))], (end - prepared.Start) / SimTime.MillisecondsPerSecond);
    }

    private static Prepared Prepare(ReadOnlyMemory<byte> wholeFight, FightParty party, ref string? fight)
    {
        var head = RawFightHead.Read(wholeFight.Span);
        using var summary = WholeFight.ToDungeonFight(wholeFight);
        var root = new RawFightValue(summary.RootElement);
        var difficultyLevel = Int(root[RawFightFile.Fight][FellowshipLogsFields.DifficultyLevel]) ?? 0;
        var difficulty = LoggedDifficulty.Of(difficultyLevel, Int(root[RawFightFile.Fight][FellowshipLogsFields.GameMode]))
            ?? throw new ArgumentException(LoggedDifficulty.Problem(difficultyLevel, Int(root[RawFightFile.Fight][FellowshipLogsFields.GameMode])));
        fight ??= $"{Str(head[RawFightFile.ReportCode])}_fight{Num(head[RawFightFile.Fight][FellowshipLogsFields.Id]).ToString(CultureInfo.InvariantCulture)}";
        var creatureOf = root[RawFightFile.Fight][FellowshipLogsFields.EnemyNpcs].Items.ToDictionary(n => (int)Num(n[FellowshipLogsFields.Id]), n => Int(n[FellowshipLogsFields.GameId]) ?? 0);
        var abilityTypes = new Dictionary<long, int>();
        foreach (var ability in head[RawFightFile.MasterData][FellowshipLogsFields.Abilities].Items)
        {
            if (int.TryParse(Str(ability[FellowshipLogsFields.Type]), NumberStyles.Integer, CultureInfo.InvariantCulture, out var type)) abilityTypes[(long)Num(ability[FellowshipLogsFields.GameId])] = type;
        }

        var deaths = new Dictionary<EnemyInstance, double>();
        foreach (var death in root[DungeonFightFile.EnemyDeaths].Items)
        {
            var key = new EnemyInstance((int)Num(death[FellowshipLogsFields.Id]), Int(death[FellowshipLogsFields.Instance]) ?? 1);
            if (!deaths.ContainsKey(key)) deaths[key] = Num(death[FellowshipLogsFields.Timestamp]);
        }
        var combat = new List<TimeWindow>();
        var bosses = new List<TimeWindow>();
        foreach (var contact in root[DungeonFightFile.EnemyContacts].Items)
        {
            var key = new EnemyInstance((int)Num(contact[FellowshipLogsFields.Id]), Int(contact[FellowshipLogsFields.Instance]) ?? 1);
            var creature = GameCreatures.ById(creatureOf.GetValueOrDefault(key.Id));
            if (creature == null) continue;
            var first = Num(contact[DungeonFightFile.First]);
            var last = deaths.TryGetValue(key, out var died) ? Math.Max(died, Num(contact[DungeonFightFile.Last])) : Num(contact[DungeonFightFile.Last]);
            combat.Add(new TimeWindow(first, last));
            if (creature.Rank == CreatureRank.Boss) bosses.Add(new TimeWindow(first, last));
        }
        var combatWindows = Merge(combat);
        var bossWindows = Merge(bosses);
        var bossSeconds = bossWindows.Sum(w => w.End - w.Start) / SimTime.MillisecondsPerSecond;
        var trashSeconds = combatWindows.Sum(w => w.End - w.Start) / SimTime.MillisecondsPerSecond - bossSeconds;
        IncomingHitPhase? PhaseAt(double time) =>
            In(bossWindows, time) ? IncomingHitPhase.Boss : In(combatWindows, time) ? IncomingHitPhase.Trash : null;

        var members = party.Members.ToDictionary(m => m.ActorId);
        var tank = party.Members.FirstOrDefault(m => GameHeroData.ByName(m.Hero)?.Role == Role.Tank)?.ActorId;

        var hits = new List<Hit>();
        RawEvents.ForEach(wholeFight, head.EventsStart, (in RawEvent e) =>
        {
            if (e.Type != RawEventType.Damage || e.SourceId is not { } source || e.TargetId is not { } target) return;
            if (!creatureOf.ContainsKey(source) || !members.ContainsKey(target) || (long)e.AbilityGameId == IncomingHitTerms.ThornsAbilityId) return;
            if (PhaseAt(e.Timestamp) is not { } phase) return;
            var unmitigated = Number(e.UnmitigatedAmount, wholeFight.Span);
            var hitType = e.HitType ?? (int)RawHitType.Hit;
            var ability = (long)e.AbilityGameId;
            hits.Add(new Hit(e.Timestamp, phase, source, e.SourceInstance, target, ability, unmitigated / difficulty.Damage, hitType,
                e.Tick, abilityTypes.GetValueOrDefault(ability))
            {
                Amount = Number(e.Amount, wholeFight.Span),
                Absorbed = Number(e.Absorbed, wholeFight.Span),
                AbsorbLeft = e.TargetResources.Absorb,
            });
        });

        var loggedIds = hits.GroupBy(h => h.Target).ToDictionary(g => g.Key, g => (IReadOnlySet<int>)g.Select(h => (int)h.Ability).ToHashSet());
        var avoided = hits.Where(h => h.Avoided).Select(h => new TargetAbility(h.Target, h.Ability)).ToHashSet();
        var blocked = hits.Where(h => h.HitType == (int)RawHitType.Block).Select(h => new TargetAbility(h.Target, h.Ability)).ToHashSet();
        var landed = hits.Where(h => !h.Avoided).GroupBy(h => new TargetAbility(h.Target, h.Ability)).ToDictionary(g => g.Key, g => g.Average(h => h.Base));
        PatternTerms Terms(Hit hit)
        {
            if (IncomingHitTerms.CreatureHitOf((int)hit.Ability, loggedIds[hit.Target]) is { } creature && creature.CalculationPreset is { } name)
                return new PatternTerms(creature.School ?? DamageSchool.Physical, name, creature);
            if (hit.Ability == IncomingHitTerms.ThornsAbilityId) return new PatternTerms(DamageSchool.Physical, EffectCalculationPresets.EnemyPhysicalDirect.Name, null);
            if (hit.AbilityType == IncomingHitTerms.MagicAbilityType) return new PatternTerms(DamageSchool.Magic, EffectCalculationPresets.EnemyMagicalDirect.Name, null);
            if (hit.Tick) return new PatternTerms(DamageSchool.Physical, EffectCalculationPresets.EnemyPhysicalOT.Name, null);
            if (avoided.Contains(new TargetAbility(hit.Target, hit.Ability))) return new PatternTerms(DamageSchool.Physical, EffectCalculationPresets.EnemyPhysicalAutoAttack.Name, null);
            if (blocked.Contains(new TargetAbility(hit.Target, hit.Ability))) return new PatternTerms(DamageSchool.Physical, EffectCalculationPresets.EnemyPhysicalDirect.Name, null);
            return new PatternTerms(DamageSchool.Physical, EffectCalculationPresets.EnemyPhysicalArea.Name, null);
        }
        var terms = hits.ToDictionary(h => h, Terms);
        return new Prepared(hits, terms, landed, bossSeconds, trashSeconds, tank, creatureOf, difficulty.Damage, bossWindows, combatWindows,
            Num(head[RawFightFile.Fight][FellowshipLogsFields.StartTime]));
    }

    private static PatternReading Group(PatternReading reading, List<Hit> hits,
        Dictionary<Hit, PatternTerms> terms, Func<Hit, double> BaseOf,
        Func<Hit, bool> Periodic, Func<Hit, double> phaseSeconds, int? tank, Dictionary<int, int> creatureOf, string fight, double start)
    {
        PatternGroup AddCast(List<Hit> cast, string? name, IReadOnlyList<DotApplication>? applications = null)
        {
            var on = cast.Select(h => h.Target).Distinct().ToList();
            var onTank = tank is { } tankId && on.Contains(tankId);
            var (target, count) = on.Count >= AreaMembers ? new CastTarget(IncomingHitTarget.All, 1)
                : onTank && on.Count == 1 ? new CastTarget(IncomingHitTarget.Tank, 1)
                : onTank ? new CastTarget(IncomingHitTarget.Random, on.Count)
                : new CastTarget(IncomingHitTarget.NotTank, on.Count);
            if (name == null)
            {
                var school = cast.GroupBy(h => terms[h].School).MaxBy(g => g.Count())!.Key;
                var castBase = cast.Average(BaseOf);
                name = on.Count >= AreaMembers ? Aoe
                    : target == IncomingHitTarget.Tank && castBase >= TankBusterBaseAmount ? TankBuster
                    : school == DamageSchool.Magic ? Spell : PhysicalHit;
            }
            var group = reading.Group(name, target, count, cast[0].Phase);
            group.Casts++;
            group.Fights.Add(fight);
            group.CastList.Add(new PatternCast(fight, phaseSeconds(cast[0]), (cast[0].Time - start) / SimTime.MillisecondsPerSecond,
                [.. cast.Select(h => new PatternCastHit((h.Time - start) / SimTime.MillisecondsPerSecond, h.Target, BaseOf(h), h.HitType == (int)RawHitType.Critical, h.Avoided))]));
            foreach (var hit in cast)
            {
                group.Hits++;
                group.BaseAmount += BaseOf(hit);
                if (!hit.Avoided && hit.HitType != (int)RawHitType.Critical) group.Amounts.Add(hit.Base);
                var (school, preset, _) = terms[hit];
                group.Presets[preset] = group.Presets.GetValueOrDefault(preset) + 1;
                group.Schools[school] = group.Schools.GetValueOrDefault(school) + 1;
                group.SchoolPresets[new SchoolPreset(school, preset)] = group.SchoolPresets.GetValueOrDefault(new SchoolPreset(school, preset)) + 1;
            }
            if (applications != null)
            {
                foreach (var (period, duration) in applications)
                {
                    group.Periods.Add(period);
                    group.Durations.Add(duration);
                }
            }
            return group;
        }

        var dotCasts = new List<DotCast>();
        foreach (var run in hits.Where(Periodic).GroupBy(h => new TickRun(h.Source, h.Instance, h.Ability, h.Target)))
        {
            var ticks = run.OrderBy(h => h.Time).ToList();
            var known = terms[ticks[0]].Creature?.Period is > 0 and var creaturePeriod ? creaturePeriod : 0;
            var gapLimit = TickRunGapPeriods * (known > 0 ? known : DefaultTickGapSeconds) * SimTime.MillisecondsPerSecond;
            var current = new List<Hit> { ticks[0] };
            void Close()
            {
                var gaps = current.Zip(current.Skip(1), (a, b) => (b.Time - a.Time) / SimTime.MillisecondsPerSecond).ToList();
                var period = gaps.Count > 0 ? PatternGroup.Median(gaps) : known > 0 ? known : DefaultTickGapSeconds;
                var duration = (current[^1].Time - current[0].Time) / SimTime.MillisecondsPerSecond + period;
                dotCasts.Add(new DotCast(current[0], current, period, duration));
            }
            for (var i = 1; i < ticks.Count; i++)
            {
                if (ticks[i].Time - current[^1].Time > gapLimit)
                {
                    Close();
                    current = [];
                }
                current.Add(ticks[i]);
            }
            Close();
        }
        foreach (var bySource in dotCasts.GroupBy(d => new HitSource(d.First.Source, d.First.Instance, d.First.Ability)))
        {
            var sorted = bySource.OrderBy(d => d.First.Time).ToList();
            var cast = new List<DotCast> { sorted[0] };
            void Flush() => AddCast([.. cast.SelectMany(c => c.Ticks).OrderBy(h => h.Time)], Dot, [.. cast.Select(c => new DotApplication(c.Period, c.Duration))]);
            for (var i = 1; i < sorted.Count; i++)
            {
                if ((sorted[i].First.Time - cast[0].First.Time) / SimTime.MillisecondsPerSecond > CastSeconds)
                {
                    Flush();
                    cast = [];
                }
                cast.Add(sorted[i]);
            }
            Flush();
        }

        var casts = new List<List<Hit>>();
        var open = new Dictionary<HitSource, List<Hit>>();
        foreach (var hit in hits.Where(h => !Periodic(h)).OrderBy(h => h.Time))
        {
            var key = new HitSource(hit.Source, hit.Instance, hit.Ability);
            if (open.TryGetValue(key, out var cast) && (hit.Time - cast[^1].Time) / SimTime.MillisecondsPerSecond <= CastSeconds && cast[0].Phase == hit.Phase) cast.Add(hit);
            else casts.Add(open[key] = [hit]);
        }
        var castGroups = new List<CastGroup>();
        foreach (var cast in casts)
        {
            var auto = GameCreatures.ById(creatureOf[cast[0].Source]) is { } creature
                && creature.Abilities.Any(s => s.AutoAttack && s.AbilityId == cast[0].Ability);
            castGroups.Add(new CastGroup(cast, AddCast(cast, auto ? AutoAttack : null)));
        }
        foreach (var line in castGroups.Where(c => c.Group.Name != AutoAttack).GroupBy(c => new GroupLine(c.Group, c.Cast[0].Source, c.Cast[0].Instance, c.Cast[0].Ability)))
        {
            var times = line.Select(c => c.Cast[0].Time / SimTime.MillisecondsPerSecond).Order().ToList();
            var size = 1;
            for (var i = 1; i <= times.Count; i++)
            {
                if (i < times.Count && times[i] - times[i - 1] <= BurstGapSeconds)
                {
                    line.Key.Group.BurstGaps.Add(times[i] - times[i - 1]);
                    size++;
                    continue;
                }
                line.Key.Group.Bursts.Add(size);
                size = 1;
            }
        }
        foreach (var group in reading.Groups) group.CastList.Sort((a, b) => a.Seconds.CompareTo(b.Seconds));
        return reading;
    }

    private static bool In(List<TimeWindow> windows, double time)
    {
        foreach (var (start, end) in windows) if (time >= start && time <= end) return true;
        return false;
    }

    private static List<TimeWindow> Merge(List<TimeWindow> windows)
    {
        var merged = new List<TimeWindow>();
        foreach (var window in windows.OrderBy(w => w.Start))
        {
            if (merged.Count > 0 && window.Start <= merged[^1].End) merged[^1] = new TimeWindow(merged[^1].Start, Math.Max(merged[^1].End, window.End));
            else merged.Add(window);
        }
        return merged;
    }

    private static double Number(RawSlice slice, ReadOnlySpan<byte> raw) =>
        slice.Token == System.Text.Json.JsonTokenType.Number
        && double.TryParse(slice.Of(raw), NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : 0;

    private sealed class Hit(double time, IncomingHitPhase phase, int source, int instance, int target, long ability, double baseAmount, int hitType,
        bool tick, int abilityType)
    {
        public readonly double Time = time, Base = baseAmount;
        public readonly IncomingHitPhase Phase = phase;
        public readonly int Source = source, Instance = instance, Target = target, HitType = hitType, AbilityType = abilityType;
        public readonly long Ability = ability;
        public readonly bool Tick = tick;

        public double Amount, Absorbed, AbsorbLeft;

        public bool Avoided => HitType is (int)RawHitType.Miss or (int)RawHitType.Dodge or (int)RawHitType.Parry || Base <= 0;
    }

    private readonly record struct PatternTerms(DamageSchool School, string Preset, CreatureAbilityHit? Creature);

    private readonly record struct TargetAbility(int Target, long Ability);

    private readonly record struct DotApplication(double Period, double Duration);

    private readonly record struct CastTarget(IncomingHitTarget Target, int Count);

    private readonly record struct DotCast(Hit First, List<Hit> Ticks, double Period, double Duration);

    private readonly record struct TickRun(int Source, int Instance, long Ability, int Target);

    private readonly record struct HitSource(int Source, int Instance, long Ability);

    private readonly record struct CastGroup(List<Hit> Cast, PatternGroup Group);

    private readonly record struct GroupLine(PatternGroup Group, int Source, int Instance, long Ability);
}
