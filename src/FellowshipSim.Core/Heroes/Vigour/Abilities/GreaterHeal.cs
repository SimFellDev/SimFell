namespace FellowshipSim.Core.Heroes.Vigour.Abilities;

public partial class GreaterHeal : VigourAbility
{
    public double CastTimeReduction { get; set; }

    public GreaterHeal(Vigour owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        CastTime = SimTime.FromSeconds(AbilityCastTime);
        ManaCost = AbilityCost;
        TargetKind = AbilityTargetKind.LivingMember;
    }

    public override SimTime GetAdjustedCastTime(SimTime now = default)
    {
        if (Vigour.Auras.HasAura(AvatarOfLight.Buff, now)) return SimTime.Zero;
        double seconds = Math.Max(0.0, AbilityCastTime - CastTimeReduction);
        return SimTime.FromSeconds(seconds / (1.0 + Owner.GetHaste(now)));
    }

    public override double ManaCostNow(SimulationContext ctx) =>
        Vigour.Auras.HasAura(AvatarOfLight.Buff, ctx.CurrentTime) ? ManaCost * AvatarOfLight.Constants.HealCostMultiplier : ManaCost;

    public bool FreeHealing { get; private set; }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        PayMana(ctx);
        Heal(ctx, CastTargetMember(ctx), Constants.IntellectCoefficient);
    }

    public void FreeHeal(SimulationContext ctx, double efficiency)
    {
        var member = PartyTargets.LeastHealth(ctx);
        if (member == null) return;
        FreeHealing = true;
        try
        {
            Heal(ctx, member, Constants.IntellectCoefficient * efficiency);
        }
        finally
        {
            FreeHealing = false;
        }
    }
}
