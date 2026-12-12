namespace FellowshipSim.Core.Customization.CommonAbilities;

public class RelicTeleport : Ability
{
    public const int AbilityId = 1506;
    public const string AbilityName = "Relic Teleport";

    public const int PortalSicknessEffectId = 2176;

    public const double PortalSicknessSeconds = 20.0;

    public static readonly AuraDef PortalSickness = AuraDef.Effect("Portal Sickness", PortalSicknessEffectId, PortalSicknessSeconds);

    public RelicTeleport(Hero owner) : base(owner, AbilityId, AbilityName, AbilityCategory.Relic)
    {
        IgnoresGcd = true;
    }

    protected override bool CanCast(SimulationContext ctx, bool explain, out CastRefusal refusal)
    {
        if (Owner.Auras.HasAura(PortalSickness, ctx.CurrentTime))
        {
            refusal = new(CastRefusalKind.Requirement, explain ? $"{Name} waits for Portal Sickness to end" : null);
            return false;
        }
        return base.CanCast(ctx, explain, out refusal);
    }

    public override SimTime NextCastChange(SimulationContext ctx) =>
        Owner.Auras.Get(PortalSickness, ctx.CurrentTime)?.ExpiresAt ?? base.NextCastChange(ctx);

    public override void Execute(SimulationContext ctx, EnemyTarget target) => Owner.Auras.Apply(PortalSickness, ctx.CurrentTime);
}
