namespace FellowshipSim.Core.Heroes.Vigour.Abilities;

public partial class GreaterHeal : VigourAbility
{
    public double CastTimeReduction { get; set; }

    public GreaterHeal(Vigour owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        CastTime = SimTime.FromSeconds(AbilityCastTime);
        ManaCost = Tunings.Of<Tuning>().AbilityCost;
        TargetKind = AbilityTargetKind.LivingMember;
    }

    public override SimTime GetAdjustedCastTime(SimTime now = default)
    {
        if (Vigour.Auras.HasAura(AvatarOfLight.Buff, now)) return SimTime.Zero;
        var seconds = Math.Max(0.0, CastTime.TotalSeconds - CastTimeReduction);
        return SimTime.FromSeconds(seconds / (1.0 + Owner.GetHaste(now)));
    }

    public override double ManaCostNow(SimulationContext ctx) =>
        Vigour.Auras.HasAura(AvatarOfLight.Buff, ctx.CurrentTime) ? ManaCost * Vigour.AvatarOfLight.Tuned.HealCostMultiplier : ManaCost;

    public bool FreeHealing { get; private set; }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        PayMana(ctx);
        Heal(ctx, CastTargetMember(ctx), Tuned.IntellectCoefficient);
    }

    public void FreeHeal(SimulationContext ctx, double efficiency)
    {
        var member = PartyTargets.LeastHealth(ctx);
        if (member == null) return;
        FreeHealing = true;
        try
        {
            Heal(ctx, member, Tuned.IntellectCoefficient * efficiency);
        }
        finally
        {
            FreeHealing = false;
        }
    }
}
