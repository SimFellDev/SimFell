namespace FellowshipSim.Core.Heroes.Aeona.Talents;

/// <summary>
/// Talent 624: "While Unfolding Doom is active on an enemy, your Haste is increased by +20%." Effect 2822 on Aeona (Haste
/// Additive <c>Constants.InstigatorBuffAdditionalHaste</c>) for as long as the debuff Unfolding Doom put on. UNVERIFIED: the
/// buff's end at the last debuff's end.
/// </summary>
public partial class HasteningDoom : Talent
{
    public const int BuffEffectId = 2822;

    public static readonly AuraDef Buff = AuraDef.Effect(TalentName, BuffEffectId,
        modifiers: StatModifier.Add(StatType.Haste, Constants.InstigatorBuffAdditionalHaste));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var aeona = (Aeona)hero;
        aeona.UnfoldingDoom.Doomed += (ctx, _) =>
            aeona.Auras.Apply(Buff.WithDuration(aeona.UnfoldingDoom.DebuffDurationSeconds), ctx.CurrentTime);
    }
}
