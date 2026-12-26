namespace FellowshipSim.Core.Heroes.Xavian.Abilities;

public partial class BrilliantFlare : XavianAbility
{
    public event Action<SimulationContext>? Flared;

    public BrilliantFlare(Xavian owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        CastTime = SimTime.FromSeconds(AbilityCastTime);
        ManaCost = Tunings.Of<Tuning>().AbilityCost;
        TargetKind = AbilityTargetKind.LivingMember;
    }

    protected override bool CanCast(SimulationContext ctx, bool explain, out CastRefusal refusal)
    {
        var now = ctx.CurrentTime;
        if (Xavian.SwiftReprievals(now) > 0 || Xavian.Auras.HasAura(OmegaReprieval.Buff, now))
        {
            refusal = new(CastRefusalKind.Requirement, explain ? $"{Name} is Brilliant Flash while Swift Reprieval or Omega Reprieval is held" : null);
            return false;
        }
        return base.CanCast(ctx, explain, out refusal);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        PayMana(ctx);
        Heal(ctx, CastTargetMember(ctx), Tuned.HealStrengthCoefficient);
        Flared?.Invoke(ctx);
    }
}
