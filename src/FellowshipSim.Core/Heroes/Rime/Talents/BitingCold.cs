using FellowshipSim.Core.Heroes.Rime.Abilities;

namespace FellowshipSim.Core.Heroes.Rime.Talents;

public partial class BitingCold : Talent
{
    public const int EffectId = 1372;

    public static readonly AuraDef Passive = AuraDef.Tuned(t => AuraDef.Effect(TalentName, EffectId,
        modifiers: StatModifier.More(StatType.CritMultiplier, t.Of<Tuning>().MultistrikePassiveCritStrikePowerIncrease)));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero) => hero.PassiveAuras.Add(Passive);
}
