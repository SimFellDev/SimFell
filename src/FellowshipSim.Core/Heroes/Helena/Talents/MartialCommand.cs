using FellowshipSim.Core.Heroes.Helena.Abilities;
using FellowshipSim.Core.Overrides;

namespace FellowshipSim.Core.Heroes.Helena.Talents;

public partial class MartialCommand : Talent
{
    public const double SiegebreakerDamage = 1.15;

    public const int PartyBuffEffectId = 1240;

    public const double AllyShare = 0.5;

    public static double AllyMultiplierAtTopLevel { get; } = AllyMultiplier(Tunings.Default);

    public static readonly AuraDef PartyBuff = AuraDef.Tuned(t => AuraDef.Effect(TalentName, PartyBuffEffectId,
        modifiers: [StatModifier.More(StatType.PhysicalIncomingDamageMultiplier, AllyMultiplier(t)),
            StatModifier.More(StatType.MagicalIncomingDamageMultiplier, AllyMultiplier(t))]));

    public static readonly AuraDef Passive = AuraDef.Tuned(t => AuraDef.Internal(TalentName, 0,
        modifiers: StatModifier.Add(StatType.Spirit, t.Of<Tuning>().TalentAddedSpiritPassive)));

    private static double AllyMultiplier(Tunings tunings) =>
        1.0 - tunings.Of<Tuning>().AllyShare * tunings.Of<SecondWind.Tuning>().PhysicalDamageReductionLevel4;

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        hero.PassiveAuras.Add(Passive);
        hero.AbilityDamageMultipliers.Add((_, now) => hero.Auras.HasAura(Siegebreaker.Buff, now) ? Tuned.SiegebreakerDamage : 1.0);
        if (hero.GetAbility<ShieldThrow>() is { } shieldThrow)
        {
            shieldThrow.Thrown += ctx => hero.GainResource(Hero.SpiritPoints, Tuned.SpiritPointGainNumPoints, ctx);
        }
    }
}
