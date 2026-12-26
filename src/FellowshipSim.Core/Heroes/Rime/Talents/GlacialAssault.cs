using FellowshipSim.Core.Heroes.Rime.Abilities;

namespace FellowshipSim.Core.Heroes.Rime.Talents;

public partial class GlacialAssault : Talent
{
    public const int BuffEffectId = 1377;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("Glacial Assault", BuffEffectId, maxStacks: t.Of<Tuning>().InstantAndBonusDamageMaxStacks));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        hero.OnCastCompleted += (ability, _, now) =>
        {
            if (ability is ColdSnap) hero.Auras.Apply(Buff, now);
        };
    }
}
