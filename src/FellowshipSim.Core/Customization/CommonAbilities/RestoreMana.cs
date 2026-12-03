namespace FellowshipSim.Core.Customization.CommonAbilities;

public class RestoreMana : RelicPower
{
    public const int AbilityId = 188;
    public const string AbilityName = "Restore Mana";
    public const double CooldownSeconds = 120.0;

    public const double MaxManaFraction = 0.4;

    public RestoreMana(Hero owner) : base(owner, AbilityId, AbilityName, CooldownSeconds)
    {
        IgnoresGcd = true;
        TargetKind = AbilityTargetKind.Hero;
    }

    private ResourceDef? Mana => Owner.FindResource("mana");

    protected override bool CanCast(SimulationContext ctx, bool explain, out string? reason)
    {
        if (Mana == null)
        {
            reason = explain ? $"{Owner.Name} has no Mana" : null;
            return false;
        }
        return base.CanCast(ctx, explain, out reason);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        if (Mana is { } mana) Owner.GainResource(mana, Owner.Resources.Get(mana).Max * MaxManaFraction, ctx);
    }
}
