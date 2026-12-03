namespace FellowshipSim.Core.Customization.CommonAbilities;

public class BloodriteFervor : RelicPower
{
    public const int AbilityId = 185;
    public const string AbilityName = "Bloodrite Fervor";

    public const double CooldownSeconds = 90.0;

    public const int BuffEffectId = 156;

    public const double BuffSeconds = 12.0;

    public static readonly AuraDef Buff = AuraDef.Effect(AbilityName, BuffEffectId, BuffSeconds);

    public BloodriteFervor(Hero owner) : base(owner, AbilityId, AbilityName, CooldownSeconds)
    {
        IgnoresGcd = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        Owner.Auras.Apply(Buff, ctx.CurrentTime);
        TriggerCooldown(ctx);
    }
}
