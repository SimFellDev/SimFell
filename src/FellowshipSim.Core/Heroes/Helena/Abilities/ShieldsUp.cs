namespace FellowshipSim.Core.Heroes.Helena.Abilities;

public partial class ShieldsUp : HelenaAbility
{
    public const int BuffEffectId = 1282;

    public const int LossProtectionEffectId = 2475;
    public const double ToughnessShare = 0.3;

    public static readonly AuraDef Buff = AuraDef.Effect(AbilityName, BuffEffectId, AbilityDuration,
        modifiers: StatModifier.Add(StatType.BlockChance, Constants.BlockChanceScale));

    public event Action<SimulationContext>? Raised;

    public ShieldsUp(Helena owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown, AbilityCharges, scalesWithHaste: true);
        IgnoresGcd = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        Helena.Auras.Apply(Buff, ctx.CurrentTime);
        Helena.Auras.Apply(Helena.ToughnessLossProtection, ctx.CurrentTime);
        Helena.GainToughness(ToughnessShare, ctx);
        Raised?.Invoke(ctx);
    }
}
