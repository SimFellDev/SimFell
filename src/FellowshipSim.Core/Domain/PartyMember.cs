namespace FellowshipSim.Core.Domain;

/// <summary>
/// One member of a fight's party (<see cref="SimulationContext.Party"/>): its spec, its actor (the <see cref="Domain.Hero"/>
/// for the hero, a <see cref="PartyActor"/> for another member), its <see cref="Health"/> and its hero record.
/// </summary>
public sealed class PartyMember
{
    internal PartyMember(PartyMemberSpec spec, Actor actor, GameHeroRecord record, bool takesDamage)
    {
        Spec = spec;
        Actor = actor;
        Record = record;
        TakesDamage = takesDamage;
        Health = new Health(this);
        AllyEffects = actor is not Hero && takesDamage && spec.Role == Role.Tank ? TankMemberEffects.For(spec.Hero) : null;
        OwnDamageTaken = actor is not Hero && takesDamage ? spec.OwnDamageTaken : 1.0;
        Sustain = actor is not Hero && takesDamage ? spec.Sustain : 1.0;
    }

    /// <summary>
    /// The share of a hit the member leaves to the hero after the heals and absorbs of the players the sim has no cast of
    /// (<see cref="PartyMemberSpec.Sustain"/>), in a sim where it takes damage; 1 for the hero and every other member.
    /// </summary>
    public double Sustain { get; }

    /// <summary>
    /// The share of the damage-taken formula's damage a member other than the hero takes for its own mitigation and healing
    /// (<see cref="PartyMemberSpec.OwnDamageTaken"/>), in a sim where it takes damage (a hero with role
    /// <see cref="Role.Healer"/>); 1 for the hero and every other member.
    /// </summary>
    public double OwnDamageTaken { get; }

    /// <summary>
    /// A tank member's effects on the other members while it lives (<see cref="TankMemberEffects.For"/>): a member other than the
    /// hero with role <see cref="Role.Tank"/> that takes damage, as in a sim of a hero with role <see cref="Role.Healer"/>.
    /// Null for every other member, and for a tank hero with no effects.
    /// </summary>
    public TankMemberEffect? AllyEffects { get; }

    public PartyMemberSpec Spec { get; }

    /// <summary>The hero for the hero's member, a <see cref="PartyActor"/> for another member.</summary>
    public Actor Actor { get; }

    public Health Health { get; }

    /// <summary>The record of the member's hero.</summary>
    public GameHeroRecord Record { get; }

    /// <summary>True for the hero's member.</summary>
    public bool IsHero => Actor is Hero;

    /// <summary>
    /// True for the hero, and for every member in a sim of a hero with role <see cref="Role.Healer"/>. An enemy's target
    /// rule picks among every member, and a hit goes to a member with it true.
    /// </summary>
    public bool TakesDamage { get; }

    /// <summary>
    /// The shares of the enemies' hits a member other than the hero takes (<see cref="PartyMemberSpec.DamageTaken"/>): a
    /// member with role <see cref="Role.Tank"/> and shares. Null for the hero and every other member, which take each hit
    /// through the damage-taken formula.
    /// </summary>
    public DamageTakenShares? TankShares => !IsHero && Spec.Role == Role.Tank ? Spec.DamageTaken : null;

    /// <summary>
    /// Raised as a loss would take the member to 0 health, before it dies. A handler returning true keeps the member at 1
    /// health for that loss; the next loss to 0 asks the handlers again.
    /// </summary>
    public event Func<PartyMember, SimulationContext, bool>? BeforeDeath;

    /// <summary>Raised as the member dies, once its cast, channel and auras have ended.</summary>
    public event Action<PartyMember, SimulationContext>? Died;

    /// <summary>Raised as the member is revived (<see cref="SimulationContext.Revive"/>).</summary>
    public event Action<PartyMember, SimulationContext>? Revived;

    /// <summary>
    /// Raised as an enemy's hit on the member has its result (<see cref="SimulationContext.DealDamageTo"/>), after the
    /// member's health has lost its amount.
    /// </summary>
    public event Action<PartyMember, DamageTaken, IncomingHit, SimulationContext>? DamageTaken;

    /// <summary>
    /// Raised in <see cref="SimulationContext.DealDamageTo"/> after the absorbs, with the amount that would reach the
    /// member's health. A handler returns the part of that amount it removes (0 for none); the next handler sees the amount
    /// less that part. Game data: the hooks after the absorbs (driver 0x1450D4920) each change the health amount alone, and
    /// the log counts a hook's reduction as absorbed.
    /// </summary>
    public event Func<PartyMember, double, SimulationContext, double>? HitReductions;

    /// <summary>
    /// Raised in <see cref="SimulationContext.DealDamageTo"/> before the member's own absorbs (<see cref="Absorbs"/>), with the
    /// amount they would take. A handler returns the part of that amount absorbs outside <see cref="Absorbs"/> took (0 for
    /// none), and the member's absorbs take their part of the rest. A replay's absorbs of other casters are such absorbs: the
    /// log has each one's part of each hit.
    /// </summary>
    public event Func<PartyMember, double, SimulationContext, double>? ExternalAbsorbs;

    /// <summary>
    /// Raised in <see cref="SimulationContext.DealDamageTo"/> with <see cref="StatType.IncomingDamageMultiplier"/>: each handler
    /// returns a factor the hit's amount is multiplied by beside the auras' multiplier. A replay's Resonating Soul is such a
    /// factor, so the replayed health changes no aura of the hero's (<see cref="Hero.FollowsLog"/>).
    /// </summary>
    public event Func<PartyMember, SimulationContext, double>? IncomingDamageFactors;

    /// <summary>The product of the <see cref="IncomingDamageFactors"/>; 1 for none.</summary>
    internal double IncomingDamageFactor(SimulationContext ctx)
    {
        if (IncomingDamageFactors == null) return 1.0;
        double factor = 1.0;
        foreach (Func<PartyMember, SimulationContext, double> handler in IncomingDamageFactors.GetInvocationList()) factor *= handler(this, ctx);
        return factor;
    }

    /// <summary>The sum of the parts <see cref="ExternalAbsorbs"/> take of <paramref name="amount"/>.</summary>
    internal double TakeByExternalAbsorbs(double amount, SimulationContext ctx)
    {
        if (ExternalAbsorbs == null) return 0.0;
        double taken = 0.0;
        foreach (Func<PartyMember, double, SimulationContext, double> handler in ExternalAbsorbs.GetInvocationList())
        {
            taken += Math.Clamp(handler(this, amount - taken, ctx), 0.0, amount - taken);
        }
        return taken;
    }

    /// <summary>The sum of the parts <see cref="HitReductions"/> remove from a health <paramref name="amount"/>.</summary>
    internal double ReduceHit(double amount, SimulationContext ctx)
    {
        if (HitReductions == null) return 0.0;
        double removed = 0.0;
        foreach (Func<PartyMember, double, SimulationContext, double> handler in HitReductions.GetInvocationList())
        {
            removed += Math.Clamp(handler(this, amount - removed, ctx), 0.0, amount - removed);
        }
        return removed;
    }

    internal void RaiseDamageTaken(in DamageTaken taken, in IncomingHit hit, SimulationContext ctx)
    {
        DamageHistory.Add(ctx.CurrentTime, taken.Amount);
        HitHistory.Add(ctx.CurrentTime, taken.Amount + taken.Absorbed);
        DamageTaken?.Invoke(this, taken, hit, ctx);
        if (Actor is Hero hero) hero.RaiseDamageTaken(taken, hit, ctx);
    }

    /// <summary>The health the member lost to each enemy hit of the fight, for the action lists' <c>incoming_damage_&lt;n&gt;s</c>.</summary>
    public DamageTakenHistory DamageHistory { get; } = new();

    /// <summary>
    /// The damage of each enemy hit of the fight before the member's absorbs (<see cref="DamageTaken.Amount"/> +
    /// <see cref="DamageTaken.Absorbed"/>), for the action lists' <c>incoming_hits_&lt;n&gt;s</c>.
    /// </summary>
    public DamageTakenHistory HitHistory { get; } = new();

    /// <summary>The member's health changed from <paramref name="before"/>: the hero's member tells its hero.</summary>
    internal void RaiseHealthChanged(double before, SimulationContext ctx)
    {
        if (Actor is Hero hero) hero.RaiseHealthChanged(before, ctx);
    }

    private readonly List<Absorb> _absorbs = new();

    /// <summary>The member's absorbs, in the order they came. A hit splits over those active at its time (<see cref="Absorb.IsActive"/>).</summary>
    public IReadOnlyList<Absorb> Absorbs => _absorbs;

    /// <summary>The sum of the amounts of the member's absorbs active at <paramref name="now"/>.</summary>
    public double AbsorbAmount(SimTime now)
    {
        double sum = 0.0;
        foreach (var absorb in _absorbs)
        {
            if (absorb.IsActive(now)) sum += absorb.Amount;
        }
        return sum;
    }

    /// <summary>
    /// Raised as a heal restores the member's health (<see cref="SimulationContext.ApplyHeal"/>): the heal's result, its
    /// caster and its ability (null for a heal of no ability).
    /// </summary>
    public event Action<PartyMember, HealingDone, Hero, Ability?, SimulationContext>? HealingTaken;

    internal void RaiseHealingTaken(in HealingDone heal, Hero source, Ability? ability, SimulationContext ctx) =>
        HealingTaken?.Invoke(this, heal, source, ability, ctx);

    /// <summary>
    /// Adds <paramref name="absorb"/> to <see cref="Absorbs"/>, in place of the member's absorb of the same effect from the
    /// same caster: a member has one absorb of an effect from a caster (game data: absorb effects stack
    /// <c>AggregateByTarget</c> with a <c>StackCountMax</c> of 1, <c>GE_Sune_SingleTargetAbsorb_Absorb</c>). A dead member takes
    /// none.
    /// </summary>
    public void AddAbsorb(Absorb absorb)
    {
        if (Health.IsDead) return;
        _absorbs.RemoveAll(a => ReferenceEquals(a.Caster, absorb.Caster) && a.EffectId == absorb.EffectId);
        _absorbs.Add(absorb);
    }

    /// <summary>
    /// Damage with its mitigation already in <paramref name="amount"/> (a replay's hit from another player): the member's
    /// absorbs take their part (<see cref="TakeByAbsorbs"/>) and its health loses the rest. Returns the part the absorbs took.
    /// </summary>
    public double TakeMitigatedDamage(double amount, SimulationContext ctx)
    {
        if (amount <= 0 || Health.IsDead) return 0.0;
        double absorbed = TakeByAbsorbs(amount, ctx);
        Health.Lose(Math.Max(amount - absorbed, 0.0), ctx);
        return absorbed;
    }

    /// <summary>
    /// The member's absorbs take <paramref name="amount"/> of a hit at the context's time; returns the amount they took.
    /// The amount divides evenly over the active absorbs. Each absorb's amount drops by its share times its consumption
    /// scaler; an absorb with less than that left takes the share its amount covers and ends, and the rest of its share
    /// divides evenly over the absorbs left. Absorbs run out or past their end leave the list. Binary: the absorb loop
    /// 0x1450E4BE0 of driver 0x1450DCF40 splits the hit by the active count (0x1450E4D99), lowers an absorb by share ×
    /// scaler (0x1450E4E73), and takes remaining ÷ scaler from an absorb that runs out (0x1450E4F06). Its passes take the
    /// absorbs by remaining ÷ scaler, smallest first (sort 0x1450D4FE0), so a pass ends its first absorb or gives every
    /// absorb the share; an absorb at its end ends the pass, and the driver runs the target formula on the rest again with
    /// block zeroed and the pass on the absorbs left, up to 30 times (0x1450DD326 to 0x1450DD370). With the member's
    /// attributes unchanged inside the hit that gives the rest unchanged and the same amounts as this split
    /// (data/research/tank-healer/absorb-driver/answer.md). The scaler of an absorb of a hero's is times <see cref="DamageTakenFormula.AbsorbDeductionCritScaler"/>
    /// in a hit whose crit roll of the absorb succeeds (<see cref="IOutcomeSource.RollAbsorbCrit"/>, at
    /// <see cref="DamageTakenFormula.AbsorbCritChance"/> of the caster's crit chance; 0x1450D90F0, multiplied at 0x1450E4E5E).
    /// Each absorb of a hero's that took a part raises the hero's <see cref="Hero.OnAbsorbed"/> once with the part it took.
    /// </summary>
    internal double TakeByAbsorbs(double amount, SimulationContext ctx)
    {
        var now = ctx.CurrentTime;
        _absorbs.RemoveAll(a => !a.IsActive(now));
        if (_absorbs.Count == 0) return 0.0;
        var taking = _absorbs.ToArray();
        foreach (var absorb in taking)
        {
            absorb.TakenInHit = 0.0;
            // One crit roll of each absorb a hit, of its hero caster's crit chance (0x1450D90F0, cached per absorb).
            double chance = absorb.Caster is Hero caster ? DamageTakenFormula.AbsorbCritChance(caster.CritChance(now)) : 0.0;
            absorb.ScalerInHit = absorb.ConsumptionScaler
                * (chance > 0 && ctx.Outcomes.RollAbsorbCrit(absorb, chance, ctx) ? DamageTakenFormula.AbsorbDeductionCritScaler : 1.0);
        }
        double remaining = amount, absorbed = 0.0;
        while (remaining > 0 && _absorbs.Count > 0)
        {
            double share = remaining / _absorbs.Count;
            remaining = 0.0;
            foreach (var absorb in _absorbs)
            {
                double cost = share * absorb.ScalerInHit;
                if (cost <= absorb.Amount)
                {
                    absorb.Amount -= cost;
                    absorbed += share;
                    absorb.TakenInHit += share;
                    continue;
                }
                // The absorb's amount covers amount / scaler of the share.
                double covered = absorb.Amount / absorb.ScalerInHit;
                absorb.Amount = 0.0;
                absorbed += covered;
                absorb.TakenInHit += covered;
                remaining += share - covered;
            }
            _absorbs.RemoveAll(a => a.Amount <= 0);
        }
        foreach (var absorb in taking)
        {
            if (absorb.TakenInHit > 0 && absorb.Caster is Hero hero) hero.RaiseAbsorbed(absorb, this, absorb.TakenInHit, ctx);
        }
        return absorbed;
    }

    /// <summary>The member has no absorb: a fight's start and its death.</summary>
    internal void ClearAbsorbs() => _absorbs.Clear();

    /// <summary>True when a <see cref="BeforeDeath"/> handler keeps the member at 1 health; the first one that does ends the asking.</summary>
    internal bool KeptFromDeath(SimulationContext ctx)
    {
        if (BeforeDeath == null) return false;
        foreach (Func<PartyMember, SimulationContext, bool> handler in BeforeDeath.GetInvocationList())
        {
            if (handler(this, ctx)) return true;
        }
        return false;
    }

    /// <summary>
    /// The member dies: the hero's cast and channel end and <see cref="Domain.Hero.OnDied"/> is raised, then every aura on the
    /// actor ends but those of <see cref="AuraDef.KeepsOnDeath"/>, the hero's passive and situational auras and the
    /// engine's own (no log ID), and <see cref="Died"/> is raised.
    /// </summary>
    internal void Die(SimulationContext ctx)
    {
        var now = ctx.CurrentTime;
        ClearAbsorbs();
        if (Actor is Hero hero)
        {
            if (hero.CurrentCast != null) ctx.CancelCast(hero);
            if (hero.CurrentChannel != null) ctx.StopChannel(hero);
            hero.TriggerDied(ctx);
            foreach (var aura in hero.Auras.Active(now).ToList())
            {
                if (aura.LogId <= 0 || aura.Def.KeepsOnDeath || hero.PassiveAuras.Contains(aura.Def) || hero.SituationalAuras.Contains(aura.Def)) continue;
                hero.Auras.Remove(aura.Def, now);
            }
        }
        else
        {
            foreach (var aura in Actor.Auras.Active(now).ToList())
            {
                if (!aura.Def.KeepsOnDeath) Actor.Auras.Remove(aura.Def, now);
            }
        }
        Died?.Invoke(this, ctx);
    }

    internal void RaiseRevived(SimulationContext ctx) => Revived?.Invoke(this, ctx);
}
