namespace FellowshipSim.Core.Heroes.Elarion.Abilities;

public partial class SkystridersSupremacy : ElarionAbility
{
    public const int BuffEffectId = 2009;

    public static readonly AuraDef Buff = AuraDef.Effect("Skystrider's Supremacy", BuffEffectId, AbilityDuration, Constants.MaxStacks);

    public AuraDef CastBuff { get; set; } = Buff;

    public int ChargesGranted { get; set; }

    public SkystridersSupremacy(Elarion owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown);
        IgnoresGcd = true;
    }

    public void ShortenCooldown(double seconds) => Cooldown -= SimTime.FromSeconds(seconds);

    public override void Connect()
    {
        Elarion.GetAbility<Multishot>()?.EmpoweringBuffs.Insert(0, new Multishot.EmpoweringBuff(
            now => Owner.Auras.HasAura(CastBuff, now),
            now =>
            {
                if (ChargesGranted > 0) Owner.Auras.ConsumeStack(CastBuff, now);
            }));
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        Owner.Auras.Apply(CastBuff, ctx.CurrentTime, setStacks: Math.Max(1, ChargesGranted));
    }
}
