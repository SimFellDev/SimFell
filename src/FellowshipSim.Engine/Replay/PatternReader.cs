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
        var p = Prepare(wholeFight, party, ref fight);
        var (hits, terms, landed, tank, creatureOf) = (p.Hits, p.Terms, p.Landed, p.Tank, p.CreatureOf);
        double BaseOf(Hit h) => h.Avoided ? landed.GetValueOrDefault((h.Target, h.Ability)) : h.Base;
        bool Periodic(Hit h) => h.Tick || terms[h].Creature is { Period: > 0, Duration: > 0 };

        var reading = new PatternReading();
        reading.AddFight(p.BossSeconds, p.TrashSeconds, party.Members.Count);
        double PhaseSeconds(Hit h) => PhaseTime(h.Phase == IncomingHitPhase.Boss ? p.BossWindows : p.CombatWindows,
            h.Phase == IncomingHitPhase.Boss ? null : p.BossWindows, h.Time) / 1000;
        return Group(reading, hits, terms, BaseOf, Periodic, PhaseSeconds, tank, creatureOf, fight!, p.Start);
    }

    private static double PhaseTime(List<(double Start, double End)> windows, List<(double Start, double End)>? less, double t)
    {
        static double Before(List<(double Start, double End)> w, double t) => w.Sum(x => Math.Max(0, Math.Min(t, x.End) - x.Start));
        return Before(windows, t) - (less == null ? 0 : Before(less, t));
    }

    internal static IReadOnlyList<LoggedHit> Hits(ReadOnlyMemory<byte> wholeFight)
    {
        var party = FightParty.Read(wholeFight);
        string? fight = null;
        var p = Prepare(wholeFight, party, ref fight);
        return [.. p.Hits.OrderBy(h => h.Time).Select(h =>
        {
            var (school, preset, _) = p.Terms[h];
            var flags = EffectCalculationPresets.ByName(preset)?.Flags ?? default;
            double counted = (h.Avoided ? p.Landed.GetValueOrDefault((h.Target, h.Ability)) : h.Base) * p.Difficulty;
            return new LoggedHit(h.Time / 1000, h.Phase, h.Target, h.Ability, DamageTakenShares.ClassOf(school, flags), h.Avoided,
                h.Base * p.Difficulty, counted, h.Amount, h.Absorbed, h.AbsorbLeft, flags, h.HitType == (int)RawHitType.Immune);
        })];
    }

    internal static bool HasDamageScale(ReadOnlyMemory<byte> wholeFight)
    {
        using var summary = WholeFight.ToDungeonFight(wholeFight);
        var fight = new RawFightValue(summary.RootElement)["fight"];
        return LoggedDifficulty.Of(Int(fight["difficultyLevel"]) ?? 0, Int(fight["gameMode"])) != null;
    }

    private sealed record Prepared(List<Hit> Hits, Dictionary<Hit, (DamageSchool School, string Preset, CreatureAbilityHit? Creature)> Terms,
        Dictionary<(int, long), double> Landed, double BossSeconds, double TrashSeconds, int? Tank, Dictionary<int, int> CreatureOf, double Difficulty,
        List<(double Start, double End)> BossWindows, List<(double Start, double End)> CombatWindows, double Start);

    internal static IReadOnlyList<(double Start, double End)> BossWindows(ReadOnlyMemory<byte> wholeFight)
    {
        string? fight = null;
        return Prepare(wholeFight, FightParty.Read(wholeFight), ref fight).BossWindows;
    }

    internal static (IReadOnlyList<(double Start, double End)> Boss, IReadOnlyList<(double Start, double End)> Combat, double Seconds) PhaseWindows(
        ReadOnlyMemory<byte> wholeFight)
    {
        string? fight = null;
        var p = Prepare(wholeFight, FightParty.Read(wholeFight), ref fight);
        var head = RawFightHead.Read(wholeFight.Span);
        double end = Num(head["fight"]["endTime"]);
        return ([.. p.BossWindows.Select(w => ((w.Start - p.Start) / 1000, (w.End - p.Start) / 1000))],
            [.. p.CombatWindows.Select(w => ((w.Start - p.Start) / 1000, (w.End - p.Start) / 1000))], (end - p.Start) / 1000);
    }

    private static Prepared Prepare(ReadOnlyMemory<byte> wholeFight, FightParty party, ref string? fight)
    {
        var head = RawFightHead.Read(wholeFight.Span);
        using var summary = WholeFight.ToDungeonFight(wholeFight);
        var root = new RawFightValue(summary.RootElement);
        int difficultyLevel = Int(root["fight"]["difficultyLevel"]) ?? 0;
        var difficulty = LoggedDifficulty.Of(difficultyLevel, Int(root["fight"]["gameMode"]))
            ?? throw new ArgumentException(LoggedDifficulty.Problem(difficultyLevel, Int(root["fight"]["gameMode"])));
        fight ??= $"{Str(head["report_code"])}_fight{Num(head["fight"]["id"]).ToString(CultureInfo.InvariantCulture)}";
        var creatureOf = root["fight"]["enemyNPCs"].Items.ToDictionary(n => (int)Num(n["id"]), n => Int(n["gameID"]) ?? 0);
        var abilityTypes = new Dictionary<long, int>();
        foreach (var a in head["master_data"]["abilities"].Items)
        {
            if (int.TryParse(Str(a["type"]), NumberStyles.Integer, CultureInfo.InvariantCulture, out int type)) abilityTypes[(long)Num(a["gameID"])] = type;
        }

        var deaths = new Dictionary<(int, int), double>();
        foreach (var d in root["enemy_deaths"].Items)
        {
            var key = ((int)Num(d["id"]), Int(d["instance"]) ?? 1);
            if (!deaths.ContainsKey(key)) deaths[key] = Num(d["timestamp"]);
        }
        var combat = new List<(double, double)>();
        var bosses = new List<(double, double)>();
        foreach (var c in root["enemy_contacts"].Items)
        {
            var key = ((int)Num(c["id"]), Int(c["instance"]) ?? 1);
            var creature = GameCreatures.ById(creatureOf.GetValueOrDefault(key.Item1));
            if (creature == null) continue;
            double first = Num(c["first"]), last = deaths.TryGetValue(key, out double died) ? Math.Max(died, Num(c["last"])) : Num(c["last"]);
            combat.Add((first, last));
            if (creature.Rank == CreatureRank.Boss) bosses.Add((first, last));
        }
        var combatWindows = Merge(combat);
        var bossWindows = Merge(bosses);
        double bossSeconds = bossWindows.Sum(w => w.End - w.Start) / 1000;
        double trashSeconds = combatWindows.Sum(w => w.End - w.Start) / 1000 - bossSeconds;
        IncomingHitPhase? PhaseAt(double t) =>
            In(bossWindows, t) ? IncomingHitPhase.Boss : In(combatWindows, t) ? IncomingHitPhase.Trash : null;

        var members = party.Members.ToDictionary(m => m.ActorId);
        int? tank = party.Members.FirstOrDefault(m => GameHeroData.ByName(m.Hero)?.Role == Role.Tank)?.ActorId;

        var hits = new List<Hit>();
        RawEvents.ForEach(wholeFight, head.EventsStart, (in RawEvent e) =>
        {
            if (e.Type != RawEventType.Damage || e.SourceId is not { } source || e.TargetId is not { } target) return;
            if (!creatureOf.ContainsKey(source) || !members.ContainsKey(target) || (long)e.AbilityGameId == IncomingHitTerms.ThornsAbilityId) return;
            if (PhaseAt(e.Timestamp) is not { } phase) return;
            double unmitigated = Number(e.UnmitigatedAmount, wholeFight.Span);
            int hitType = e.HitType ?? (int)RawHitType.Hit;
            long ability = (long)e.AbilityGameId;
            hits.Add(new Hit(e.Timestamp, phase, source, e.SourceInstance, target, ability, unmitigated / difficulty.Damage, hitType,
                e.Tick, abilityTypes.GetValueOrDefault(ability))
            {
                Amount = Number(e.Amount, wholeFight.Span),
                Absorbed = Number(e.Absorbed, wholeFight.Span),
                AbsorbLeft = e.TargetResources.Absorb,
            });
        });

        var loggedIds = hits.GroupBy(h => h.Target).ToDictionary(g => g.Key, g => (IReadOnlySet<int>)g.Select(h => (int)h.Ability).ToHashSet());
        var avoided = hits.Where(h => h.Avoided).Select(h => (h.Target, h.Ability)).ToHashSet();
        var blocked = hits.Where(h => h.HitType == (int)RawHitType.Block).Select(h => (h.Target, h.Ability)).ToHashSet();
        var landed = hits.Where(h => !h.Avoided).GroupBy(h => (h.Target, h.Ability)).ToDictionary(g => g.Key, g => g.Average(h => h.Base));
        (DamageSchool School, string Preset, CreatureAbilityHit? Creature) Terms(Hit h)
        {
            if (IncomingHitTerms.CreatureHitOf((int)h.Ability, loggedIds[h.Target]) is { } creature && creature.CalculationPreset is { } name)
                return (creature.School ?? DamageSchool.Physical, name, creature);
            if (h.Ability == IncomingHitTerms.ThornsAbilityId) return (DamageSchool.Physical, EffectCalculationPresets.EnemyPhysicalDirect.Name, null);
            if (h.AbilityType == IncomingHitTerms.MagicAbilityType) return (DamageSchool.Magic, EffectCalculationPresets.EnemyMagicalDirect.Name, null);
            if (h.Tick) return (DamageSchool.Physical, EffectCalculationPresets.EnemyPhysicalOT.Name, null);
            if (avoided.Contains((h.Target, h.Ability))) return (DamageSchool.Physical, EffectCalculationPresets.EnemyPhysicalAutoAttack.Name, null);
            if (blocked.Contains((h.Target, h.Ability))) return (DamageSchool.Physical, EffectCalculationPresets.EnemyPhysicalDirect.Name, null);
            return (DamageSchool.Physical, EffectCalculationPresets.EnemyPhysicalArea.Name, null);
        }
        var terms = hits.ToDictionary(h => h, Terms);
        return new Prepared(hits, terms, landed, bossSeconds, trashSeconds, tank, creatureOf, difficulty.Damage, bossWindows, combatWindows,
            Num(head["fight"]["startTime"]));
    }

    private static PatternReading Group(PatternReading reading, List<Hit> hits,
        Dictionary<Hit, (DamageSchool School, string Preset, CreatureAbilityHit? Creature)> terms, Func<Hit, double> BaseOf,
        Func<Hit, bool> Periodic, Func<Hit, double> phaseSeconds, int? tank, Dictionary<int, int> creatureOf, string fight, double start)
    {
        PatternGroup AddCast(List<Hit> cast, string? name, IReadOnlyList<(double Period, double Duration)>? applications = null)
        {
            var on = cast.Select(h => h.Target).Distinct().ToList();
            bool onTank = tank is { } t && on.Contains(t);
            var (target, count) = on.Count >= AreaMembers ? (IncomingHitTarget.All, 1)
                : onTank && on.Count == 1 ? (IncomingHitTarget.Tank, 1)
                : onTank ? (IncomingHitTarget.Random, on.Count)
                : (IncomingHitTarget.NotTank, on.Count);
            if (name == null)
            {
                var school = cast.GroupBy(h => terms[h].School).MaxBy(g => g.Count())!.Key;
                double castBase = cast.Average(BaseOf);
                name = on.Count >= AreaMembers ? Aoe
                    : target == IncomingHitTarget.Tank && castBase >= TankBusterBaseAmount ? TankBuster
                    : school == DamageSchool.Magic ? Spell : PhysicalHit;
            }
            var group = reading.Group(name, target, count, cast[0].Phase);
            group.Casts++;
            group.Fights.Add(fight);
            group.CastList.Add(new PatternCast(fight, phaseSeconds(cast[0]), (cast[0].Time - start) / 1000,
                [.. cast.Select(h => new PatternCastHit((h.Time - start) / 1000, h.Target, BaseOf(h), h.HitType == (int)RawHitType.Critical, h.Avoided))]));
            foreach (var h in cast)
            {
                group.Hits++;
                group.BaseAmount += BaseOf(h);
                if (!h.Avoided && h.HitType != (int)RawHitType.Critical) group.Amounts.Add(h.Base);
                var (school, preset, _) = terms[h];
                group.Presets[preset] = group.Presets.GetValueOrDefault(preset) + 1;
                group.Schools[school] = group.Schools.GetValueOrDefault(school) + 1;
                group.SchoolPresets[(school, preset)] = group.SchoolPresets.GetValueOrDefault((school, preset)) + 1;
            }
            if (applications != null)
            {
                foreach (var (p, d) in applications)
                {
                    group.Periods.Add(p);
                    group.Durations.Add(d);
                }
            }
            return group;
        }

        var dotCasts = new List<(Hit First, List<Hit> Ticks, double Period, double Duration)>();
        foreach (var run in hits.Where(Periodic).GroupBy(h => (h.Source, h.Instance, h.Ability, h.Target)))
        {
            var ticks = run.OrderBy(h => h.Time).ToList();
            double known = terms[ticks[0]].Creature?.Period is > 0 and var p ? p : 0;
            double gapLimit = TickRunGapPeriods * (known > 0 ? known : DefaultTickGapSeconds) * 1000;
            var current = new List<Hit> { ticks[0] };
            void Close()
            {
                var gaps = current.Zip(current.Skip(1), (a, b) => (b.Time - a.Time) / 1000).ToList();
                double period = gaps.Count > 0 ? PatternGroup.Median(gaps) : known > 0 ? known : DefaultTickGapSeconds;
                double duration = (current[^1].Time - current[0].Time) / 1000 + period;
                dotCasts.Add((current[0], current, period, duration));
            }
            for (int i = 1; i < ticks.Count; i++)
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
        foreach (var bySource in dotCasts.GroupBy(d => (d.First.Source, d.First.Instance, d.First.Ability)))
        {
            var sorted = bySource.OrderBy(d => d.First.Time).ToList();
            var cast = new List<(Hit First, List<Hit> Ticks, double Period, double Duration)> { sorted[0] };
            void Flush() => AddCast([.. cast.SelectMany(c => c.Ticks).OrderBy(h => h.Time)], Dot, [.. cast.Select(c => (c.Period, c.Duration))]);
            for (int i = 1; i < sorted.Count; i++)
            {
                if ((sorted[i].First.Time - cast[0].First.Time) / 1000 > CastSeconds)
                {
                    Flush();
                    cast = [];
                }
                cast.Add(sorted[i]);
            }
            Flush();
        }

        var casts = new List<List<Hit>>();
        var open = new Dictionary<(int, int, long), List<Hit>>();
        foreach (var h in hits.Where(h => !Periodic(h)).OrderBy(h => h.Time))
        {
            var key = (h.Source, h.Instance, h.Ability);
            if (open.TryGetValue(key, out var cast) && (h.Time - cast[^1].Time) / 1000 <= CastSeconds && cast[0].Phase == h.Phase) cast.Add(h);
            else casts.Add(open[key] = [h]);
        }
        var castGroups = new List<(List<Hit> Cast, PatternGroup Group)>();
        foreach (var cast in casts)
        {
            bool auto = GameCreatures.ById(creatureOf[cast[0].Source]) is { } creature
                && creature.Abilities.Any(s => s.AutoAttack && s.AbilityId == cast[0].Ability);
            castGroups.Add((cast, AddCast(cast, auto ? AutoAttack : null)));
        }
        foreach (var line in castGroups.Where(c => c.Group.Name != AutoAttack).GroupBy(c => (c.Group, c.Cast[0].Source, c.Cast[0].Instance, c.Cast[0].Ability)))
        {
            var times = line.Select(c => c.Cast[0].Time / 1000).Order().ToList();
            int size = 1;
            for (int i = 1; i <= times.Count; i++)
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

    private static bool In(List<(double Start, double End)> windows, double t)
    {
        foreach (var (start, end) in windows) if (t >= start && t <= end) return true;
        return false;
    }

    private static List<(double Start, double End)> Merge(List<(double Start, double End)> windows)
    {
        var merged = new List<(double Start, double End)>();
        foreach (var w in windows.OrderBy(w => w.Start))
        {
            if (merged.Count > 0 && w.Start <= merged[^1].End) merged[^1] = (merged[^1].Start, Math.Max(merged[^1].End, w.End));
            else merged.Add(w);
        }
        return merged;
    }

    private static double Number(RawSlice slice, ReadOnlySpan<byte> raw) =>
        slice.Token == System.Text.Json.JsonTokenType.Number
        && double.TryParse(slice.Of(raw), NumberStyles.Float, CultureInfo.InvariantCulture, out double n) ? n : 0;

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
}
