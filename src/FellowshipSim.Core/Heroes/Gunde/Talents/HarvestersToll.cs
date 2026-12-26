using FellowshipSim.Core.Heroes.Gunde.Abilities;

namespace FellowshipSim.Core.Heroes.Gunde.Talents;

public partial class HarvestersToll : Talent
{
    public const int EffectId = 3218;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("Harvesters Toll", EffectId,
        t.Of<Tuning>().IncreasedDamageOnSelfDuration,
        modifiers: StatModifier.More(StatType.DamageScale, 1.0 + t.Of<Tuning>().IncreasedDamageOnSelfDamageScale)));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        hero.OnCastStarted += (ability, _, now) =>
        {
            if (ability is Rupture) hero.Auras.Apply(Buff, now);
        };
    }
}
