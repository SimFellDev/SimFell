namespace FellowshipSim.Core.Heroes.Xavian.Abilities;

public partial class BrilliantFlare : XavianAbility
{
    public event Action<SimulationContext>? Flared;

    public BrilliantFlare(Xavian owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        CastTime = SimTime.FromSeconds(AbilityCastTime);
        ManaCost = AbilityCost;
        TargetKind = AbilityTargetKind.LivingMember;
    }

    protected override bool CanCast(SimulationContext ctx, bool explain, out string? reason)
    {
        var now = ctx.CurrentTime;
        if (Xavian.SwiftReprievals(now) > 0 || Xavian.Auras.HasAura(OmegaReprieval.Buff, now))
        {
            reason = explain ? $"{Name} is Brilliant Flash while Swift Reprieval or Omega Reprieval is held" : null;
            return false;
        }
        return base.CanCast(ctx, explain, out reason);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        PayMana(ctx);
        Heal(ctx, CastTargetMember(ctx), Constants.HealStrengthCoefficient);
        Flared?.Invoke(ctx);
    }
}
