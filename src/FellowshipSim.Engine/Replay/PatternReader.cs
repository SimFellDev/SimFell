using System.Globalization;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;

using static FellowshipSim.Engine.Replay.RawFightValue;

namespace FellowshipSim.Engine.Replay;

/// <summary>
/// The <c>incoming_hit</c> lines of a logged fight, from a whole-fight file's every party member's hits taken
/// (<see cref="FromFight"/>; <see cref="Read"/> for the casts behind them).
/// <list type="bullet">
/// <item>A hit is a <c>damage</c> event of an enemy NPC of the fight (<c>enemyNPCs</c>) on a member of the fight's
/// <see cref="FightParty"/>, in combat: within an enemy's time in combat, from its first contact to its death or last
/// contact (<see cref="WholeFight.ToDungeonFight"/>'s <c>enemy_contacts</c> and <c>enemy_deaths</c>). A time within a boss's
/// time in combat (a creature of rank Boss) is of phase boss, any other in combat of phase trash. Thorns
/// (<see cref="IncomingHitTerms.ThornsAbilityId"/>) is left out: its hits reflect the party's own hits, a fixed amount at every
/// difficulty (7,155 hits in bpjNZLD3v2GJAkWB fight 2 at difficulty 48, the first of an unmitigated 194).</item>
/// <item>A hit's base amount is its <c>unmitigatedAmount</c> over the <see cref="DifficultyLevel.Damage"/> of the fight's
/// <c>difficultyLevel</c>. A miss, dodge or parry (hitType 0, 7 and 8, no <c>unmitigatedAmount</c>) counts in its group's
/// rate at the mean base amount of its ability's landed hits on its member in the fight, since the sim rolls them again. A
/// crit (hitType 2) counts in the rate and not in the amount's median.</item>
/// <item>A hit's school and preset are those of its creature hit (<see cref="IncomingHitTerms.CreatureHitOf"/>), or else
/// the log's rule: ability type 1024 is magic of <c>EnemyMagicalDirect</c>, a physical tick <c>EnemyPhysicalOT</c>, a
/// physical ability avoided on the member in the fight <c>EnemyPhysicalAutoAttack</c>, one blocked <c>EnemyPhysicalDirect</c>,
/// any other <c>EnemyPhysicalArea</c> (<see cref="IncomingHitTerms.LogRule"/>'s rows).</item>
/// <item>A periodic hit is a tick (the log's <c>tick</c>) or a hit of a creature hit with a period and a duration. A
/// member's ticks of one source instance and ability are one application while each comes within
/// <see cref="TickRunGapPeriods"/> periods of the one before (the creature hit's period, else
/// <see cref="DefaultTickGapSeconds"/>); its period is the median gap of its ticks (the creature hit's for a single tick),
/// and its duration its last tick's time less its first's plus a period. Applications of one source instance and ability
/// whose first ticks are within <see cref="CastSeconds"/> are one cast.</item>
/// <item>Any other hits of one source instance and ability, each within <see cref="CastSeconds"/> of the hit before, are one
/// cast.</item>
/// <item>A cast's kind, in order: <c>dot</c> for periodic hits; <c>auto_attack</c> for an ability that is an auto attack
/// slot of the source's creature; <c>aoe</c> for a cast on three members or more; <c>tank_buster</c> for a cast on the tank
/// alone (the first member whose hero has role tank) whose mean base amount is <see cref="TankBusterBaseAmount"/> or more;
/// <c>physical_hit</c> and <c>spell</c> for the others, by the plurality school of the cast's hits.</item>
/// <item>A cast's target: <c>all</c> on three members or more; <c>tank</c> on the tank alone; <c>random</c> with count 2 on
/// the tank and one other; <c>not_tank</c> with the count of its members without the tank.</item>
/// <item>The non-periodic casts of a line from one source instance and ability, each within <see cref="BurstGapSeconds"/>
/// of the one before, are a burst; an auto attack has none.</item>
/// </list>
/// <see cref="PatternReading.Kinds"/> has the rules of each line's values.
/// </summary>
public static class PatternReader
{
    /// <summary>The kinds' names, in the order of the lines.</summary>
    public static IReadOnlyList<string> KindNames { get; } = [AutoAttack, TankBuster, PhysicalHit, Spell, Aoe, Dot];

    public const string AutoAttack = "auto_attack", TankBuster = "tank_buster", PhysicalHit = "physical_hit", Spell = "spell", Aoe = "aoe", Dot = "dot";

    /// <summary>
    /// The seconds within which hits of one source instance and ability are one cast: WP24's cast grouping
    /// (<c>tools/measure-damage-pattern.cs</c>), the hits of an area cast on several members within one server tick.
    /// </summary>
    public const double CastSeconds = 0.1;

    /// <summary>The members of a cast that make it an area hit (<c>aoe</c>, target <c>all</c>): WP24's party pulse rule.</summary>
    public const int AreaMembers = 3;

    /// <summary>
    /// The least mean base amount of a tank buster: a cast on the tank alone that is no auto attack and no damage over time.
    /// Over the 41 whole-fight files of patch 0.5.1.0 (tools/measure-damage-pattern.cs, pattern-model/defaults.txt) the
    /// auto attacks' base amounts have a 99th percentile of 841 (51,961 landed hits), and 123 of the 9,421 other landed hits
    /// on the tank alone have 1000 or more (5.8% of their base amount; 8 have 1500 or more): a tank buster is a hit above
    /// nearly every auto attack.
    /// </summary>
    public const double TankBusterBaseAmount = 1000;

    /// <summary>
    /// The most seconds between two casts of one burst. Over the same files, 5,432 gaps between casts of one source instance
    /// and ability are 2 s or less: median 0.50 s, 5,221 of them 1.5 s or less (pattern-model/defaults.txt). A median burst
    /// is 1 cast in every line of the default list.
    /// </summary>
    public const double BurstGapSeconds = 2;

    /// <summary>The periods within which a member's next tick of one source and ability is of the same application.</summary>
    public const double TickRunGapPeriods = 2;

    /// <summary>
    /// The period that sets the gap of <see cref="TickRunGapPeriods"/> for a tick of no creature hit, in seconds: the default
    /// list's damage over time lines have median periods of 1 s to 2.5 s in the whole-fight files. UNVERIFIED for any one
    /// ability of no creature hit.
    /// </summary>
    public const double DefaultTickGapSeconds = 1.5;

    /// <summary>The lines of a whole-fight file's UTF-8 JSON (<see cref="PatternReading.Kinds"/> of <see cref="Read"/>).</summary>
    public static IReadOnlyList<IncomingHitKind> FromFight(ReadOnlyMemory<byte> wholeFight, int? playerId = null) => Read(wholeFight, playerId).Kinds();

    /// <summary>
    /// The groups of a whole-fight file's UTF-8 JSON. <paramref name="playerId"/>, when given, is a member's actor ID: an
    /// <see cref="ArgumentException"/> for a file with no such member. The lines are the party's whoever the player is.
    /// <paramref name="fight"/> names the file in each group's <see cref="PatternGroup.Fights"/>.
    /// </summary>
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

    /// <summary>
    /// The milliseconds of <paramref name="windows"/> before <paramref name="t"/>, less those of <paramref name="less"/>: a
    /// time's place in its phase's time in combat.
    /// </summary>
    private static double PhaseTime(List<(double Start, double End)> windows, List<(double Start, double End)>? less, double t)
    {
        static double Before(List<(double Start, double End)> w, double t) => w.Sum(x => Math.Max(0, Math.Min(t, x.End) - x.Start));
        return Before(windows, t) - (less == null ? 0 : Before(less, t));
    }

    /// <summary>
    /// Each hit of a whole-fight file the reader counts (its rules above), in time order: its member, ability, phase, class,
    /// unmitigated amount, the amount it counts at (an avoided hit's the mean of its ability's landed hits on its member, at
    /// the fight's difficulty), its <c>amount</c> and its <c>absorbed</c>.
    /// </summary>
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
                h.Base * p.Difficulty, counted, h.Amount, h.Absorbed, h.AbsorbLeft, flags);
        })];
    }

    /// <summary>True for a whole-fight file whose <c>difficultyLevel</c> has a damage scale (<see cref="DifficultyScaling.WithDifficulty"/>).</summary>
    internal static bool HasDamageScale(ReadOnlyMemory<byte> wholeFight)
    {
        using var summary = WholeFight.ToDungeonFight(wholeFight);
        return DifficultyScaling.WithDifficulty(Int(new RawFightValue(summary.RootElement)["fight"]["difficultyLevel"]) ?? 0) != null;
    }

    /// <summary>The hits of a fight with their terms, the landed means, the phases' seconds, the tank and each enemy's creature.</summary>
    private sealed record Prepared(List<Hit> Hits, Dictionary<Hit, (DamageSchool School, string Preset, CreatureAbilityHit? Creature)> Terms,
        Dictionary<(int, long), double> Landed, double BossSeconds, double TrashSeconds, int? Tank, Dictionary<int, int> CreatureOf, double Difficulty,
        List<(double Start, double End)> BossWindows, List<(double Start, double End)> CombatWindows, double Start);

    /// <summary>A whole-fight file's boss windows: each time with a boss in combat, in milliseconds of the log, merged.</summary>
    internal static IReadOnlyList<(double Start, double End)> BossWindows(ReadOnlyMemory<byte> wholeFight)
    {
        string? fight = null;
        return Prepare(wholeFight, FightParty.Read(wholeFight), ref fight).BossWindows;
    }

    /// <summary>
    /// A whole-fight file's boss windows and windows in combat, merged, in seconds from the fight's start, and the fight's
    /// seconds.
    /// </summary>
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
        var difficulty = DifficultyScaling.WithDifficulty(difficultyLevel)
            ?? throw new ArgumentException($"The fight's difficulty level {difficultyLevel} has no damage scale.");
        fight ??= $"{Str(head["report_code"])}_fight{Num(head["fight"]["id"]).ToString(CultureInfo.InvariantCulture)}";
        var creatureOf = root["fight"]["enemyNPCs"].Items.ToDictionary(n => (int)Num(n["id"]), n => Int(n["gameID"]) ?? 0);
        var abilityTypes = new Dictionary<long, int>();
        foreach (var a in head["master_data"]["abilities"].Items)
        {
            if (int.TryParse(Str(a["type"]), NumberStyles.Integer, CultureInfo.InvariantCulture, out int type)) abilityTypes[(long)Num(a["gameID"])] = type;
        }

        // The phases: each enemy's time in combat, and each boss's.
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

        // The hits on the members.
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

        // Each hit's terms, and the mean base amount of each ability's landed hits on each member.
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

    // The casts of the hits into the reading's groups.
    private static PatternReading Group(PatternReading reading, List<Hit> hits,
        Dictionary<Hit, (DamageSchool School, string Preset, CreatureAbilityHit? Creature)> terms, Func<Hit, double> BaseOf,
        Func<Hit, bool> Periodic, Func<Hit, double> phaseSeconds, int? tank, Dictionary<int, int> creatureOf, string fight, double start)
    {
        // A cast's hits into its group.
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

        // Damage over time: a member's runs of ticks are its applications, and applications starting together one cast.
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

        // Every other hit: casts of one source instance and ability within CastSeconds, then the bursts of each line.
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

    /// <summary>A hit on a member: its time, phase, source, ability, base amount, hitType, tick flag and ability type.</summary>
    private sealed class Hit(double time, IncomingHitPhase phase, int source, int instance, int target, long ability, double baseAmount, int hitType,
        bool tick, int abilityType)
    {
        public readonly double Time = time, Base = baseAmount;
        public readonly IncomingHitPhase Phase = phase;
        public readonly int Source = source, Instance = instance, Target = target, HitType = hitType, AbilityType = abilityType;
        public readonly long Ability = ability;
        public readonly bool Tick = tick;

        /// <summary>The event's <c>amount</c>, <c>absorbed</c> and the target's absorb pool after it.</summary>
        public double Amount, Absorbed, AbsorbLeft;

        public bool Avoided => HitType is (int)RawHitType.Miss or (int)RawHitType.Dodge or (int)RawHitType.Parry || Base <= 0;
    }
}
