using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Dungeons.Affixes;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Replay;

/// <summary>
/// The damage the hero takes, the heals and absorbs on it, and the other players' health in a replay
/// (<see cref="ReplayDriver"/>):
/// <list type="bullet">
/// <item>Each other player of the fight with a hero record is a <see cref="PartyMember"/>, with its health set to the log's
/// at each reading (<see cref="CommandKind.MemberHealth"/>), and its deaths and returns the log's.</item>
/// <item>Each logged hit on the hero goes through <see cref="SimulationContext.DealDamageTo"/> at its time, with the log's
/// <c>unmitigatedAmount</c> and the school and preset of <see cref="IncomingHitTerms"/>. An exact replay's outcome is the
/// log's (<see cref="LogOutcomeSource"/>); free dice rolls it.</item>
/// <item>A heal on the hero from another caster restores the log's heal before overhealing (<see cref="LogHeal.Raw"/>), and
/// the engine's health caps it. An absorb of another caster's on the hero takes the log's part of each hit
/// (<see cref="PartyMember.ExternalAbsorbs"/>), before the hero's own absorbs take theirs of the rest. The hero's gem heals
/// and absorbs whose handlers stay off in a replay (<see cref="FollowedGemEffects"/>) are the log's in the same way.</item>
/// <item>At each hit and each heal of another's with the log's health, the engine's health nearer the log's (before or
/// after the event) is compared with it. At a hit the log's health is <c>hitPoints</c> with the hit's
/// <c>amount</c> + <c>overkill</c> back and its H off (<see cref="HitTakenPair.HealthAfter"/>); more than <see cref="ReplayOptions.HealthCorrectionShare"/> of the log's max
/// health apart, the replay sets the engine's health to the log's and counts a correction.</item>
/// </list>
/// </summary>
internal sealed class HealthReplay
{
    private readonly ReplayScript _script;
    private readonly SimulationContext _ctx;
    private readonly Hero _hero;
    private readonly ReplayOptions _options;
    private readonly LogOutcomeSource? _oracle;
    private readonly bool _records;
    private readonly int _playerId;
    private readonly Dictionary<int, PartyMember> _members = new();
    private readonly Dictionary<PartyMember, int> _actorIds = new(ReferenceEqualityComparer.Instance);
    private readonly Prepared _prepared;
    private readonly Dictionary<UnitRef, EnemyTarget> _unknownEnemies = new();
    private LogHitTaken? _hit;
    private double _hitExternal, _externalTaken;

    /// <param name="oracle">The exact replay's outcome source, which reads the hit and the heals; null in free dice.</param>
    public HealthReplay(ReplayScript script, SimulationContext ctx, Hero hero, ReplayOptions options, LogOutcomeSource? oracle)
    {
        _script = script;
        _ctx = ctx;
        _hero = hero;
        _options = options;
        _oracle = oracle;
        _records = oracle != null;
        _playerId = script.Player.Id;
        _prepared = PreparedScripts.TryGetValue(script, out var prepared) && prepared.AbsorbedPairSeconds == options.AbsorbedPairSeconds
            ? prepared
            : Prepare(script, options.AbsorbedPairSeconds);
        PreparedScripts.AddOrUpdate(script, _prepared);
        MakeParty();
        if (oracle != null)
        {
            oracle.HealTargetIds = _actorIds;
            oracle.LogHeals = script.Observations.Heals.Where(h => h.Source == _playerId).ToList();
        }
    }

    /// <summary>The <see cref="PartyMember"/> of the player with actor ID <paramref name="actorId"/>: the hero's member for the hero.</summary>
    public PartyMember? Member(int actorId) => actorId == _playerId ? _ctx.HeroMember : _members.GetValueOrDefault(actorId);

    public List<HitTakenPair> HitsTaken { get; } = new();
    public List<HealPair> Heals { get; } = new();
    public List<AbsorbApplication> AbsorbApplications { get; } = new();
    public Dictionary<int, double> EngineAbsorbed { get; } = new();
    public Dictionary<int, double> ExternalAbsorbed { get; } = new();
    public List<HealthReading> Readings { get; } = new();
    public IncomingOutcomes ExpectedOutcomes { get; private set; } = IncomingOutcomes.None;

    // ------------------------------------------------------------------ the party

    /// <summary>
    /// The other players with a hero record are the fight's party members, in the order of their actor IDs, each with the
    /// Stamina and Armor of its combatantinfo.
    /// </summary>
    private void MakeParty()
    {
        var others = new List<(int Id, PartyMemberSpec Spec)>();
        foreach (var (key, player) in _script.Players.OrderBy(p => int.TryParse(p.Key, out int id) ? id : int.MaxValue))
        {
            if (!int.TryParse(key, out int id) || id == _playerId || player.Hero is not { } heroName) continue;
            if (GameHeroData.ByName(heroName) is not { } record) continue;
            others.Add((id, new PartyMemberSpec(player.Name ?? heroName, record.Role, record.Name, player.Stamina, player.Armor)));
        }
        _ctx.MakeParty(others.Select(o => o.Spec));
        for (int i = 0; i < others.Count; i++)
        {
            var member = _ctx.Party[i + 1];
            _members[others[i].Id] = member;
            _actorIds[member] = others[i].Id;
        }
        _actorIds[_ctx.HeroMember] = _playerId;
    }

    // ------------------------------------------------------------------ the fight

    private int _next;

    /// <summary>The time of the next logged hit or heal of another's on the hero; infinity when none is left.</summary>
    public double NextTime => _next < _prepared.Logged.Count ? _prepared.Logged[_next].Time : double.PositiveInfinity;

    /// <summary>
    /// Deals the next logged hit or heal of another's. The driver calls it once the engine's own events up to its time have run
    /// (<see cref="SimulationContext.RunUntil(SimTime)"/>), so the replay's reads of the hero's auras come after them and change
    /// the order of none of the engine's events at that time.
    /// </summary>
    public void DealNext()
    {
        var (_, hit, heal) = _prepared.Logged[_next++];
        if (hit is { FromPlayer: true }) TakeFromPlayer(hit);
        else if (hit != null) Take(hit);
        else HealFromOther(heal!);
    }

    /// <summary>Puts the logged hits, the heals of other casters on the hero and the hero's own heals and absorbs in play.</summary>
    public void Begin()
    {
        _ctx.HeroMember.ExternalAbsorbs += (_, amount, _) => _externalTaken = _hit == null ? 0.0 : Math.Min(_hitExternal, amount);
        // Runic Aegis's term is on Unholy Hymn's hit alone (its modifier's source tag), while the log's aura is on the hero.
        _ctx.HeroMember.IncomingDamageFactors += (_, ctx) => _hit is { } hit && RunicAegis.FactorOn(hit.AbilityId) is var factor && factor != 1.0
            && _hero.Auras.Active(ctx.CurrentTime).Any(a => a.LogId == RunicAegis.Aura.LogId) ? factor : 1.0;
        // Shadow Lord's Weakness raises the Shadow Lord's Aura's pulses alone (its modifier's source tag), at the log's stacks.
        _ctx.HeroMember.IncomingDamageFactors += (_, ctx) => _hit is { AbilityId: ShadowLordsWeakness.AuraAbilityId } hit
            ? ShadowLordsWeakness.FactorOn(hit.AbilityId, _hero.Auras.Active(ctx.CurrentTime).Where(a => a.LogId == ShadowLordsWeakness.Aura.LogId).Sum(a => a.Stacks))
            : 1.0;
        // Storm Shield's bolt reads effect 2698's × 0.5, which GA_DungeonModifier_StormShield removes after the bolt (ubergraph
        // 3017, then 3645); the log has 2700 alone, and ends it before the bolt in about half the bolts (Vigour's 24 fights: 33
        // of 67 bolts after the end of 1002700, each at twice the log's). A bolt with the logged aura gone keeps the term.
        _ctx.HeroMember.IncomingDamageFactors += (_, ctx) => _hit is { AbilityId: StormShield.AffixAbilityId }
            && !_hero.Auras.Active(ctx.CurrentTime).Any(a => a.LogId == StormShield.Shield.LogId)
            ? StormShield.Constants.ShieldBuffIncomingDamageMultiplier : 1.0;
        _next = 0;
        foreach (var applied in _script.Observations.Absorbs.Where(a => a.IsApplication && a.Target == _playerId && IsLoggedAbsorb(a.Source, a.AbilityId)))
        {
            AbsorbApplications.Add(new AbsorbApplication(applied.AbilityId, applied.AbilityName, applied.Source == _playerId, applied.Target, applied.Time,
                applied.Absorb ?? 0.0));
        }
        if (!_records) return;
        _hero.OnHealingDone += (done, ability, member, ctx) =>
        {
            var (request, log) = _oracle!.TakeHeal();
            // The heal's log ID (Ability.HealLogId, or the call's own), as the heal asked the log for its crit.
            int id = ability == null ? 0 : request.AbilityId;
            string name = ability?.Name ?? log?.AbilityName ?? HealingReport.NoAbilityName;
            double half = request.Spread * Core.Engine.IncomingRolls.SpreadRollHalfWidth;
            Heals.Add(new HealPair(id, name, _actorIds.GetValueOrDefault(member, -1), ctx.CurrentTime.TotalSeconds, done,
                done.Raw * (1 - half), done.Raw * (1 + half), log));
        };
        _hero.OnAbsorbApplied += (absorb, member, ctx) =>
            AbsorbApplications.Add(new AbsorbApplication(LogIds.Effect(absorb.EffectId), absorb.Ability?.Name ?? $"Effect {absorb.EffectId}", true,
                _actorIds.GetValueOrDefault(member, -1), ctx.CurrentTime.TotalSeconds, absorb.Amount));
        _hero.OnAbsorbed += (absorb, _, amount, _) =>
        {
            int id = LogIds.Effect(absorb.EffectId);
            EngineAbsorbed[id] = EngineAbsorbed.GetValueOrDefault(id) + amount;
        };
    }

    /// <summary>A member_health, member_death or member_revive command.</summary>
    public void Execute(ReplayCommand cmd)
    {
        if (cmd.Member is not { } id || !_members.TryGetValue(id, out var member)) return;
        switch (cmd.Kind)
        {
            case CommandKind.MemberHealth:
                member.Health.Set(cmd.Hp, _ctx);
                break;
            case CommandKind.MemberDeath:
                _ctx.Kill(member);
                break;
            case CommandKind.MemberRevive:
                _ctx.Revive(member, Core.Customization.CommonAbilities.Revive.HealthShare);
                break;
        }
    }

    /// <summary>The hero takes a logged hit.</summary>
    private void Take(LogHitTaken hit)
    {
        var member = _ctx.HeroMember;
        if (member.Health.IsDead) return;
        var enemy = _ctx.FindEnemy(hit.Source.Id, hit.Source.Instance) ?? UnknownEnemy(hit.Source);
        var (school, flags) = _prepared.Terms(hit);
        var chances = _ctx.IncomingChances(member, enemy, flags);
        // The log's amount has the enemy's crit in it, and the engine multiplies a crit by the enemy's crit multiplier.
        bool crit = IncomingOutcomes.FromHitType(hit.HitType) == IncomingHitOutcome.Crit;
        double amount = crit ? hit.Unmitigated / enemy.CritMultiplier : hit.Unmitigated;
        double before = member.Health.Current;
        if (_records) TakeLoggedResources(hit);
        double armor = _records ? _ctx.MemberStat(member, StatType.Armor) : 0.0;
        _hit = hit;
        _hitExternal = _prepared.ExternalParts.GetValueOrDefault(hit);
        _externalTaken = 0.0;
        if (_oracle != null)
        {
            _oracle.HitTaken = hit;
            _oracle.AbsorbCrits = AbsorbCrits(hit);
        }
        var taken = _ctx.DealDamageTo(member, new IncomingHit(enemy, hit.AbilityId, hit.AbilityName, amount, school, flags, hit.Tick));
        if (_oracle != null)
        {
            _oracle.HitTaken = null;
            _oracle.AbsorbCrits = null;
        }
        _hit = null;
        ExpectedOutcomes = ExpectedOutcomes.Add(IncomingOutcomes.Expected(chances));
        if (!_records) return;
        double hookParts = HookParts(hit);
        HitsTaken.Add(new HitTakenPair(hit, taken, school, flags, chances, IncomingHitTerms.CreatureHitOf(hit.AbilityId, _prepared.LoggedIds) == null, hookParts, armor));
        if (taken.Outcome is not (IncomingHitOutcome.Miss or IncomingHitOutcome.Dodge or IncomingHitOutcome.Parry))
        {
            foreach (var (absorbId, byHero, part) in ExternalShares(hit, _externalTaken))
            {
                var tally = byHero ? EngineAbsorbed : ExternalAbsorbed;
                tally[absorbId] = tally.GetValueOrDefault(absorbId) + part;
            }
        }
        if (hit.Hp is { } hp && hit.MaxHp is { } max)
        {
            // Under Epoch Break's pause the health holds: the hit's hitPoints is the held health less its amount.
            double health = Paused(hit.Time) ? hp + hit.HealthAmount + Math.Max(hit.Overkill, 0.0) : HitTakenPair.HealthAfter(hit, hp, hookParts);
            Check(hit.Time, health, max, before, member.Health.Current);
        }
    }

    /// <summary>
    /// Whether the log has Epoch Break's pause (effect 2613, a Health Override snapshot) on the hero at <paramref name="time"/>:
    /// its health holds for the 6 s, and each hit's <c>hitPoints</c> is the held health less the hit's <c>amount</c>. Aeona's
    /// 9 slices: the heals of others in the spans read the held health, and with the hits read as health less H, 121 of her
    /// 375 corrections were inside the spans.
    /// </summary>
    private bool Paused(double time)
    {
        foreach (var (from, to) in _prepared.PausedSpans)
        {
            if (time >= from && time <= to) return true;
        }
        return false;
    }

    /// <summary>
    /// A logged hit on the hero from a player (<see cref="ReplayObservations.HitsFromPlayers"/>): the log's damage after
    /// mitigation, its <c>absorbed</c> and H (<see cref="HitTakenPair.LogAfterMitigation"/>), less the log's parts of other
    /// casters' absorbs, goes to the hero's own absorbs, and the rest to health. Its mitigation is the log's, so it reads no
    /// term of the engine's.
    /// </summary>
    private void TakeFromPlayer(LogHitTaken hit)
    {
        var member = _ctx.HeroMember;
        if (member.Health.IsDead) return;
        double total = hit.Absorbed + HitTakenPair.HealthLoss(hit, HookParts(hit));
        double rest = Math.Max(total - _prepared.ExternalParts.GetValueOrDefault(hit), 0.0);
        if (_oracle != null) _oracle.AbsorbCrits = AbsorbCrits(hit);
        member.TakeMitigatedDamage(rest, _ctx);
        if (_oracle != null) _oracle.AbsorbCrits = null;
    }

    private List<LogResources.LogResource>? _hitResources;

    /// <summary>
    /// Each resource of the hero's the replay sets at hits taken (<see cref="LogResources.LogResource.AtHitsTaken"/>) takes the
    /// log's share at <paramref name="hit"/> (<see cref="LogHitTaken.ResourceShare"/>) of the engine's maximum.
    /// </summary>
    private void TakeLoggedResources(LogHitTaken hit)
    {
        _hitResources ??= LogResources.All.Where(l => l.AtHitsTaken && _hero.ResourceDefs.Contains(l.Resource)).ToList();
        foreach (var logged in _hitResources)
        {
            if (hit.ResourceShare(logged.LogResourceType) is not { } share) continue;
            var state = _hero.Resources.Get(logged.Resource);
            state.Current = Math.Clamp(share * state.Max, 0.0, state.Max);
        }
    }

    /// <summary>
    /// A heal of another caster's on the hero, or of a gem of the hero's the replay takes from the log, restores the log's heal
    /// before overhealing.
    /// </summary>
    private void HealFromOther(LogHeal heal)
    {
        var health = _ctx.HeroMember.Health;
        if (health.IsDead) return;
        double before = health.Current;
        double restored = health.Restore(heal.Raw, _ctx);
        if (_records && heal.Source == _playerId)
        {
            Heals.Add(new HealPair(heal.AbilityId, heal.AbilityName, _playerId, heal.Time, new HealingDone(restored, heal.Raw - restored, heal.Crit, heal.Tick),
                heal.Raw, heal.Raw, heal));
        }
        if (_records && heal.Hp is { } hp && heal.MaxHp is { } max) Check(heal.Time, hp, max, before, health.Current);
    }

    /// <summary>
    /// The engine's health nearer the log's of <paramref name="before"/> and <paramref name="after"/> against the log's
    /// <paramref name="hp"/>. Further than the correction share of <paramref name="max"/>, the engine takes the log's health
    /// <paramref name="hp"/>, the health after the event: the log writer (0x145296FB0) reads a hit's health after it, and a
    /// heal's <c>hitPoints</c> is the health after it (the hero's next event with no hit or heal on it reads it).
    /// </summary>
    private void Check(double time, double hp, double max, double before, double after)
    {
        var health = _ctx.HeroMember.Health;
        if (health.IsDead || max <= 0) return;
        double engine = Math.Abs(after - hp) <= Math.Abs(before - hp) ? after : before;
        bool corrected = Math.Abs(engine - hp) > _options.HealthCorrectionShare * max;
        if (corrected) health.Set(hp, _ctx);
        Readings.Add(new HealthReading(time, hp, max, engine, health.Max, corrected));
    }

    /// <summary>The enemy of a hit whose source the engine has no enemy for (an environment's hit): one of its own, in no fight.</summary>
    private EnemyTarget UnknownEnemy(UnitRef source)
    {
        if (!_unknownEnemies.TryGetValue(source, out var enemy)) _unknownEnemies[source] = enemy = new EnemyTarget(source.Id, source.Instance, "Environment");
        return enemy;
    }

    // ------------------------------------------------------------------ absorbs of other casters

    /// <summary>
    /// What a script's replays of health share, built once a script (free dice replays one script many times, on several
    /// threads, and reads it alone): each hit's school and preset, each hit's absorbed events of other casters' absorbs on the
    /// hero and their sum, each hit's absorbed events of every absorb on the hero, and the logged hits and heals of other
    /// casters on the hero in time order.
    /// </summary>
    private sealed record Prepared(double AbsorbedPairSeconds, Func<LogHitTaken, (DamageSchool School, EffectCalculationFlags Flags)> Terms,
        Dictionary<LogHitTaken, double> ExternalParts, Dictionary<LogHitTaken, List<LogAbsorbed>> SharesOf,
        Dictionary<LogHitTaken, List<LogAbsorbed>> AllSharesOf, List<(double Time, LogHitTaken? Hit, LogHeal? Heal)> Logged,
        List<(double From, double To)> PausedSpans, IReadOnlySet<int> LoggedIds);

    /// <summary>The log's spans of Epoch Break's pause on the player: each gain to the next loss, or its 6 s with none.</summary>
    private static List<(double From, double To)> PausedSpansOf(ReplayScript script)
    {
        int logId = LogIds.Effect(Core.Heroes.Aeona.Abilities.EpochBreak.MemberEffectId);
        var events = script.Observations.Auras.Where(a => a.AbilityId == logId && a.Target.Id == script.Player.Id).OrderBy(a => a.Time).ToList();
        var spans = new List<(double, double)>();
        for (int i = 0; i < events.Count; i++)
        {
            if (!events[i].IsGain) continue;
            var end = events.Skip(i + 1).FirstOrDefault(a => a.IsLoss);
            spans.Add((events[i].Time, end?.Time ?? events[i].Time + Core.Heroes.Aeona.Abilities.EpochBreak.AbilityDuration));
        }
        return spans;
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ReplayScript, Prepared> PreparedScripts = new();

    /// <summary>An absorb on the hero the replay takes from the log: another caster's, or a gem's of the hero's (<see cref="FollowedGemEffects"/>).</summary>
    private static bool IsLoggedAbsorb(int player, int source, int absorbId) =>
        source != player || FollowedGemEffects.Absorbs.Contains(absorbId) || absorbId == BoonShieldLogId;

    /// <summary>
    /// The White Witch's Boon: Shield (effect 2492), a Winter Rune's absorb the engine has no model of. Its applications have
    /// the dungeon modifier as their source, and its absorbed parts the player (7Zmfx9gq6HjvThzc fight 1 at 563,818 ms), so
    /// the replay takes the parts from the log as another caster's.
    /// </summary>
    public static readonly int BoonShieldLogId = LogIds.Effect(Core.Dungeons.Affixes.EiraTheWhiteWitch.TheWhiteWitchsBoonShieldEffectId);

    private bool IsLoggedAbsorb(int source, int absorbId) => IsLoggedAbsorb(_playerId, source, absorbId);

    /// <summary>
    /// A hit's absorbed events are those of the hit's attacker and ability within <paramref name="pairSeconds"/> of it that no
    /// earlier hit took, nearest first, while their sum stays within the hit's <c>absorbed</c> (<see cref="PairAbsorbed"/>).
    /// The logged hits come before the heals at one time, each kind in the log's order.
    /// </summary>
    private static Prepared Prepare(ReplayScript script, double pairSeconds)
    {
        int player = script.Player.Id;
        var allShares = PairAbsorbed(script, pairSeconds);
        var shares = new Dictionary<LogHitTaken, List<LogAbsorbed>>(ReferenceEqualityComparer.Instance);
        var parts = new Dictionary<LogHitTaken, double>(ReferenceEqualityComparer.Instance);
        foreach (var (hit, all) in allShares)
        {
            var loggedParts = all.Where(a => IsLoggedAbsorb(player, a.Source, a.AbilityId)).ToList();
            if (loggedParts.Count == 0) continue;
            shares[hit] = loggedParts;
            parts[hit] = loggedParts.Sum(p => p.Amount);
        }
        var logged = script.Observations.HitsTaken.Concat(script.Observations.HitsFromPlayers)
            .Select((h, i) => (h.Time, Kind: 0, i, Hit: (LogHitTaken?)h, Heal: (LogHeal?)null))
            .Concat(script.Observations.Heals.Where(h => h.Target == player && (h.Source != player || FollowedGemEffects.Heals.Contains(h.AbilityId))).Select((h, i) => (h.Time, Kind: 1, i, Hit: (LogHitTaken?)null, Heal: (LogHeal?)h)))
            .OrderBy(e => e.Time).ThenBy(e => e.Kind).ThenBy(e => e.i)
            .Select(e => (e.Time, e.Hit, e.Heal)).ToList();
        return new Prepared(pairSeconds, IncomingHitTerms.For(script.Observations.HitsTaken), parts, shares, allShares, logged, PausedSpansOf(script), IncomingHitTerms.LoggedIds(script.Observations.HitsTaken));
    }

    /// <summary>
    /// Each hit's absorbed events on the hero: those of its attacker and ability within <paramref name="pairSeconds"/> of it
    /// that no earlier hit took, nearest first, each while the sum stays within the hit's <c>absorbed</c> (the absorbs' parts
    /// and the hooks', answer.md (b)) and 1 for each event (the writer truncates each part). A hit's events straddle a
    /// millisecond: 1p7AXmHfwV9CYMxR fight 30 at 719.237 s, a hit of 2,302 absorbed with one part of 575 at its time and
    /// three of 575 a millisecond before it.
    /// </summary>
    internal static Dictionary<LogHitTaken, List<LogAbsorbed>> PairAbsorbed(ReplayScript script, double pairSeconds)
    {
        int player = script.Player.Id;
        // A hit from a player (another hero's Stagger tick) has its attacker's events as an enemy's hit has.
        var hits = script.Observations.HitsTaken.Concat(script.Observations.HitsFromPlayers).OrderBy(h => h.Time).ToList();
        var hitKeys = hits.Select(h => (h.Source, h.AbilityId)).ToHashSet();
        var byHit = script.Observations.Absorbed
            .Where(a => a.Target == player)
            .GroupBy(a => HitKey(hitKeys, a.Attacker, a.HitAbilityId ?? 0))
            .ToDictionary(g => g.Key, g => g.OrderBy(a => a.Time).ToList());
        var claimed = new HashSet<LogAbsorbed>(ReferenceEqualityComparer.Instance);
        var shares = new Dictionary<LogHitTaken, List<LogAbsorbed>>(ReferenceEqualityComparer.Instance);
        var first = new Dictionary<(UnitRef, int), int>();
        foreach (var hit in hits)
        {
            if (!byHit.TryGetValue((hit.Source, hit.AbilityId), out var events)) continue;
            // The events before the window are behind every later hit too.
            int from = first.GetValueOrDefault((hit.Source, hit.AbilityId));
            while (from < events.Count && events[from].Time < hit.Time - pairSeconds) from++;
            first[(hit.Source, hit.AbilityId)] = from;
            var candidates = new List<LogAbsorbed>();
            for (int i = from; i < events.Count && events[i].Time <= hit.Time + pairSeconds; i++)
            {
                if (!claimed.Contains(events[i])) candidates.Add(events[i]);
            }
            var taken = new List<LogAbsorbed>();
            double sum = 0;
            foreach (var e in candidates.OrderBy(e => Math.Abs(e.Time - hit.Time)))
            {
                if (sum + e.Amount > hit.Absorbed + taken.Count + 1) continue;
                taken.Add(e);
                sum += e.Amount;
            }
            if (taken.Count == 0) continue;
            foreach (var p in taken) claimed.Add(p);
            shares[hit] = taken.OrderBy(e => e.Time).ToList();
        }
        return shares;
    }

    /// <summary>
    /// The hit an <c>absorbed</c> event belongs to, as the attacker and the hit's log ID. The event's
    /// <c>extraAbilityGameID</c> is the game ID, and a hit of an effect has its log ID, the effect's ID + 1,000,000
    /// (<see cref="LogIds.EffectOffset"/>): 3ZFzwxmn4JaYqR12 fight 1 at 380,774 ms, a hit 1000703 on Aeona with the absorbed
    /// parts of Aura of Deferred Fate and Aura of Solace for 703. An ID the attacker's hits have as it is stays as it is.
    /// </summary>
    private static (UnitRef, int) HitKey(HashSet<(UnitRef, int)> hitKeys, UnitRef attacker, int hitAbilityId) =>
        !hitKeys.Contains((attacker, hitAbilityId)) && hitKeys.Contains((attacker, LogIds.Effect(hitAbilityId)))
            ? (attacker, LogIds.Effect(hitAbilityId))
            : (attacker, hitAbilityId);

    /// <summary>
    /// The logged effects whose <c>absorbed</c> part is a hook's after the absorbs, not an absorb's (driver 0x1450DCF40's hook
    /// maps at 0x1450DD441 and 0x1450DD475): Aeona's Aura of Deferred Fate (effect 2739, Stagger: H × 0.3 of the hit's health
    /// damage, listener 0x1452C85F0) and Xavian's Aura of Solace (effect 2666, the damage redirect, listener 0x14527DD90).
    /// </summary>
    public static readonly IReadOnlySet<int> HookEffects = new HashSet<int> { 1002739, 1002666 };

    /// <summary>
    /// The deduction crit of each absorb in <paramref name="hit"/> the log settles (<see cref="AbsorbCritReading"/>): the hit's
    /// absorbed parts but the hooks' (<see cref="HookEffects"/>), each absorb's scaler the hero's own absorb's of that log ID on
    /// the hero, else <see cref="LoggedAbsorbScalers"/>. Null without the pool before or after the hit.
    /// </summary>
    private Dictionary<int, bool>? AbsorbCrits(LogHitTaken hit)
    {
        if (hit.AbsorbBefore is not { } before || hit.AbsorbLeft is not { } after || !_prepared.AllSharesOf.TryGetValue(hit, out var shares)) return null;
        var parts = shares.Where(p => !HookEffects.Contains(p.AbilityId)).GroupBy(p => p.AbilityId).Select(g => (g.Key, g.Sum(p => p.Amount))).ToList();
        var now = _ctx.CurrentTime;
        double? ScalerOf(int logId)
        {
            foreach (var absorb in _ctx.HeroMember.Absorbs)
            {
                if (ReferenceEquals(absorb.Caster, _hero) && LogIds.Effect(absorb.EffectId) == logId && absorb.IsActive(now)) return absorb.ConsumptionScaler;
            }
            return LoggedAbsorbScalers.Of(logId);
        }
        return AbsorbCritReading.Read(parts, before, after, ScalerOf);
    }

    /// <summary>
    /// The hit's logged parts of <see cref="HookEffects"/>, the hero's own among them: Aeona's Stagger of her own hits is an
    /// <c>absorbed</c> event of 1002739 with Aeona as its source, and H is the hit's <c>amount</c> less its absorbed damage
    /// alone.
    /// </summary>
    private double HookParts(LogHitTaken hit) =>
        _prepared.AllSharesOf.TryGetValue(hit, out var parts) ? parts.Where(p => HookEffects.Contains(p.AbilityId)).Sum(p => p.Amount) : 0.0;

    /// <summary>The engine's part <paramref name="taken"/> of a hit's external absorbs, split over their absorbs as the log's parts.</summary>
    private IEnumerable<(int Id, bool ByHero, double Part)> ExternalShares(LogHitTaken hit, double taken)
    {
        if (taken <= 0 || !_prepared.SharesOf.TryGetValue(hit, out var parts)) yield break;
        double logged = parts.Sum(p => p.Amount);
        if (logged <= 0) yield break;
        foreach (var p in parts) yield return (p.AbilityId, p.Source == _playerId, taken * p.Amount / logged);
    }
}
