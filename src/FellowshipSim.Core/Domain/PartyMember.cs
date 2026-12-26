namespace FellowshipSim.Core.Domain;

public sealed class PartyMember
{
    internal PartyMember(PartyMemberSpec spec, Actor actor, GameHeroRecord record, bool takesDamage)
    {
        Spec = spec;
        TallyName = TallyName.Of(string.IsNullOrEmpty(spec.Name) ? spec.Hero : spec.Name);
        Actor = actor;
        Record = record;
        TakesDamage = takesDamage;
        Health = new Health(this);
        AllyEffects = actor is not Hero && takesDamage && spec.Role == Role.Tank ? TankMemberEffects.For(record) : null;
        OwnDamageTaken = actor is not Hero && takesDamage ? spec.OwnDamageTaken : 1.0;
        Sustain = actor is not Hero && takesDamage ? spec.Sustain : 1.0;
    }

    public double Sustain { get; }

    public double OwnDamageTaken { get; }

    public TankMemberEffect? AllyEffects { get; }

    public PartyMemberSpec Spec { get; }

    public TallyName TallyName { get; }

    public Actor Actor { get; }

    public Health Health { get; }

    public GameHeroRecord Record { get; }

    public bool IsHero => Actor is Hero;

    public bool TakesDamage { get; }

    public DamageTakenShares? TankShares => !IsHero && Spec.Role == Role.Tank ? Spec.DamageTaken : null;

    public event Func<PartyMember, SimulationContext, bool>? BeforeDeath;

    public event Action<PartyMember, SimulationContext>? Died;

    public event Action<PartyMember, SimulationContext>? Revived;

    public event Action<PartyMember, DamageTaken, IncomingHit, SimulationContext>? DamageTaken;

    public event Func<PartyMember, double, SimulationContext, double>? HitReductions;

    public event Func<PartyMember, double, SimulationContext, double>? ExternalAbsorbs;

    public event Func<PartyMember, SimulationContext, double>? IncomingDamageFactors;

    internal double IncomingDamageFactor(SimulationContext ctx)
    {
        if (IncomingDamageFactors == null) return 1.0;
        var factor = 1.0;
        foreach (Func<PartyMember, SimulationContext, double> handler in IncomingDamageFactors.GetInvocationList()) factor *= handler(this, ctx);
        return factor;
    }

    internal double TakeByExternalAbsorbs(double amount, SimulationContext ctx)
    {
        if (ExternalAbsorbs == null) return 0.0;
        var taken = 0.0;
        foreach (Func<PartyMember, double, SimulationContext, double> handler in ExternalAbsorbs.GetInvocationList())
        {
            taken += Math.Clamp(handler(this, amount - taken, ctx), 0.0, amount - taken);
        }
        return taken;
    }

    private double _staggeredInHit;

    internal void AddStaggered(double amount) => _staggeredInHit += amount;

    internal double ReduceHit(double amount, SimulationContext ctx, out double staggered)
    {
        _staggeredInHit = 0.0;
        staggered = 0.0;
        if (HitReductions == null) return 0.0;
        var removed = 0.0;
        foreach (Func<PartyMember, double, SimulationContext, double> handler in HitReductions.GetInvocationList())
        {
            removed += Math.Clamp(handler(this, amount - removed, ctx), 0.0, amount - removed);
        }
        staggered = Math.Min(_staggeredInHit, removed);
        return removed;
    }

    public event Action<PartyMember, double, double, SimulationContext>? SelfDamageTaken;

    internal void TakeSelfDamage(double amount, DeathCause cause, SimulationContext ctx)
    {
        var absorbed = TakeByAbsorbs(amount, ctx);
        var lost = Math.Max(0.0, amount - absorbed);
        Health.Lose(lost, ctx, cause);
        SelfDamageTaken?.Invoke(this, lost, absorbed, ctx);
    }

    internal void RaiseDamageTaken(in DamageTaken taken, in IncomingHit hit, SimulationContext ctx)
    {
        DamageHistory.Add(ctx.CurrentTime, taken.Amount);
        HitHistory.Add(ctx.CurrentTime, taken.Amount + taken.Absorbed);
        DamageTaken?.Invoke(this, taken, hit, ctx);
        if (Actor is Hero hero) hero.RaiseDamageTaken(taken, hit, ctx);
    }

    public DamageTakenHistory DamageHistory { get; } = new();

    public DamageTakenHistory HitHistory { get; } = new();

    internal void RaiseHealthChanged(double before, SimulationContext ctx)
    {
        if (Actor is Hero hero) hero.RaiseHealthChanged(before, ctx);
    }

    private readonly List<Absorb> _absorbs = new();

    public IReadOnlyList<Absorb> Absorbs => _absorbs;

    public double AbsorbAmount(SimTime now)
    {
        var sum = 0.0;
        foreach (var absorb in _absorbs)
        {
            if (absorb.IsActive(now)) sum += absorb.Amount;
        }
        return sum;
    }

    public event Action<PartyMember, HealingDone, Hero, Ability?, SimulationContext>? HealingTaken;

    internal void RaiseHealingTaken(in HealingDone heal, Hero source, Ability? ability, SimulationContext ctx) =>
        HealingTaken?.Invoke(this, heal, source, ability, ctx);

    public void AddAbsorb(Absorb absorb)
    {
        if (Health.IsDead) return;
        _absorbs.RemoveAll(a => ReferenceEquals(a.Caster, absorb.Caster) && a.EffectId == absorb.EffectId);
        _absorbs.Add(absorb);
    }

    public double TakeMitigatedDamage(double amount, SimulationContext ctx)
    {
        if (amount <= 0 || Health.IsDead) return 0.0;
        var absorbed = TakeByAbsorbs(amount, ctx);
        Health.Lose(Math.Max(amount - absorbed, 0.0), ctx);
        return absorbed;
    }

    internal double TakeByAbsorbs(double amount, SimulationContext ctx) => TakeByAbsorbs(amount, ctx, out _);

    internal double TakeByAbsorbs(double amount, SimulationContext ctx, out double othersAbsorbed)
    {
        othersAbsorbed = 0.0;
        var now = ctx.CurrentTime;
        _absorbs.RemoveAll(a => !a.IsActive(now));
        if (_absorbs.Count == 0) return 0.0;
        var taking = _absorbs.ToArray();
        foreach (var absorb in taking)
        {
            absorb.TakenInHit = 0.0;
            var chance = absorb.Caster is Hero caster ? DamageTakenFormula.AbsorbCritChance(caster.CritChance(now)) : 0.0;
            absorb.ScalerInHit = absorb.ConsumptionScaler
                * (chance > 0 && ctx.Outcomes.RollAbsorbCrit(absorb, chance, ctx) ? DamageTakenFormula.AbsorbDeductionCritScaler : 1.0);
        }
        var remaining = amount;
        var absorbed = 0.0;
        while (remaining > 0 && _absorbs.Count > 0)
        {
            var share = remaining / _absorbs.Count;
            remaining = 0.0;
            foreach (var absorb in _absorbs)
            {
                var cost = share * absorb.ScalerInHit;
                if (cost <= absorb.Amount)
                {
                    absorb.Amount -= cost;
                    absorbed += share;
                    absorb.TakenInHit += share;
                    continue;
                }
                var covered = absorb.Amount / absorb.ScalerInHit;
                absorb.Amount = 0.0;
                absorbed += covered;
                absorb.TakenInHit += covered;
                remaining += share - covered;
            }
            _absorbs.RemoveAll(a => a.Amount <= 0);
        }
        foreach (var absorb in taking)
        {
            if (!ReferenceEquals(absorb.Caster, Actor)) othersAbsorbed += absorb.TakenInHit;
            if (absorb.TakenInHit > 0 && absorb.Caster is Hero hero) hero.RaiseAbsorbed(absorb, this, absorb.TakenInHit, ctx);
        }
        return absorbed;
    }

    public void TakeLoggedAbsorbedPart(Absorb absorb, double part, SimulationContext ctx)
    {
        var now = ctx.CurrentTime;
        if (part <= 0 || !absorb.IsActive(now) || !_absorbs.Contains(absorb)) return;
        var chance = absorb.Caster is Hero caster ? DamageTakenFormula.AbsorbCritChance(caster.CritChance(now)) : 0.0;
        var scaler = absorb.ConsumptionScaler
            * (chance > 0 && ctx.Outcomes.RollAbsorbCrit(absorb, chance, ctx) ? DamageTakenFormula.AbsorbDeductionCritScaler : 1.0);
        absorb.Amount = Math.Max(0.0, absorb.Amount - part * scaler);
        if (absorb.Amount <= 0) _absorbs.Remove(absorb);
        if (absorb.Caster is Hero hero) hero.RaiseAbsorbed(absorb, this, part, ctx);
    }

    internal void ClearAbsorbs() => _absorbs.Clear();

    internal bool KeptFromDeath(SimulationContext ctx)
    {
        if (BeforeDeath == null) return false;
        foreach (Func<PartyMember, SimulationContext, bool> handler in BeforeDeath.GetInvocationList())
        {
            if (handler(this, ctx)) return true;
        }
        return false;
    }

    internal void Die(SimulationContext ctx)
    {
        var now = ctx.CurrentTime;
        ClearAbsorbs();
        bool Includes(List<AuraDef> auras, AuraDef held) => auras.Exists(aura => (Actor.Auras.Tunings?.Aura(aura) ?? aura) == held);
        if (Actor is Hero hero)
        {
            if (hero.CurrentCast != null) ctx.CancelCast(hero);
            if (hero.CurrentChannel != null) ctx.StopChannel(hero);
            hero.TriggerDied(ctx);
            foreach (var aura in hero.Auras.Active(now).ToList())
            {
                if (aura.LogId <= 0 || aura.Def.KeepsOnDeath || Includes(hero.PassiveAuras, aura.Def) || Includes(hero.SituationalAuras, aura.Def)) continue;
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
