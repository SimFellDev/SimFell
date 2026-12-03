namespace FellowshipSim.Core.Customization.CommonAbilities;

public class MajorInvisibility : Ability
{
    public const int AbilityId = 1486;
    public const string AbilityName = "Major Invisibility";
    public const double CooldownSeconds = 360.0;
    public const int BuffEffectId = 2146;
    public const double BuffSeconds = 15.0;

    public static readonly AuraDef Buff = AuraDef.Effect(AbilityName, BuffEffectId, BuffSeconds);

    public MajorInvisibility(Hero owner) : base(owner, AbilityId, AbilityName, AbilityCategory.Relic)
    {
        SetCooldown(CooldownSeconds);
        owner.OnDamageDealt += (in dmg) =>
        {
            if (!_cast || dmg.Target == null || dmg.Amount <= 0) return;
            _cast = false;
            Owner.Auras.Remove(Buff, dmg.Timestamp);
        };
    }

    private bool _cast;

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        Owner.Auras.Apply(Buff, ctx.CurrentTime);
        _cast = true;
        TriggerCooldown(ctx);
    }
}
