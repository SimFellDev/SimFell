namespace FellowshipSim.Core.Heroes.Mara.Abilities;

public abstract class MaraAbility : Ability
{
    protected MaraAbility(Mara owner, int id, string name, AbilityCategory category = AbilityCategory.None)
        : base(owner, id, name, category) { }

    protected Mara Mara => (Mara)Owner;

    public double EnergyCost { get; protected set; }

    public virtual double NetEnergyCost => EnergyCost;

    protected bool BreaksStealth { get; set; }

    protected bool RequiresStealth { get; set; }

    protected bool UnusableInStealth { get; set; }

    protected bool HasCreepingDeath { get; set; }

    protected override bool CanCast(SimulationContext ctx, bool explain, out CastRefusal refusal)
    {
        var now = ctx.CurrentTime;
        if (RequiresStealth && !Mara.IsStealthed(now))
        {
            refusal = new(CastRefusalKind.Requirement, explain ? $"{Name} needs Stealth" : null);
            return false;
        }
        if (UnusableInStealth && Mara.IsStealthed(now))
        {
            refusal = new(CastRefusalKind.Requirement, explain ? $"{Name} cannot be used in Stealth" : null);
            return false;
        }
        if (EnergyCost > 0)
        {
            var energy = Mara.EnergyAt(now);
            if (energy < EnergyCost)
            {
                refusal = new(CastRefusalKind.Requirement, explain ? $"{Name} needs {EnergyCost:0} Energy (have {energy:0.#})" : null);
                return false;
            }
        }
        return base.CanCast(ctx, explain, out refusal);
    }

    protected void Pay(SimulationContext ctx)
    {
        _maidenAtCast = Mara.Auras.HasAura(MaidenOfDeath.Buff, ctx.CurrentTime);
        if (EnergyCost > 0) Mara.SpendEnergy(EnergyCost, ctx);
        if (!BreaksStealth || !Mara.IsStealthed(ctx.CurrentTime)) return;
        Mara.Auras.Remove(BroodingShadows.Stealth, ctx.CurrentTime);
        Mara.GetAbility<BroodingShadows>()!.EndedBySecondarySkill(ctx);
        Mara.RaiseAttackedFromStealth(ctx, this);
    }

    public List<Func<EnemyTarget, SimulationContext, double>> TargetMultipliers { get; } = new();

    public override double BaseDamage(SimulationContext ctx, EnemyTarget? target, double damageMultiplier = 1.0)
    {
        var damage = base.BaseDamage(ctx, target, damageMultiplier);
        if (HasCreepingDeath) damage *= Mara.CreepingDeath(ctx.CurrentTime);
        if (target != null)
        {
            foreach (var targetMultiplier in TargetMultipliers) damage *= targetMultiplier(target, ctx);
        }
        return damage;
    }

    protected void GenerateComboPoints(SimulationContext ctx, double points, EnemyTarget? from) =>
        Mara.GainComboPoints(_maidenAtCast ? Mara.MaidenTuning.ComboPointsPerGenerator : points, ctx, from);

    private bool _maidenAtCast;
}
