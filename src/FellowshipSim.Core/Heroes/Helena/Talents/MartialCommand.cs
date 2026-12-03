using FellowshipSim.Core.Heroes.Helena.Abilities;

namespace FellowshipSim.Core.Heroes.Helena.Talents;

public partial class MartialCommand : Talent
{
    public const double SiegebreakerDamage = 1.15;

    public const int PartyBuffEffectId = 1240;

    public const double AllyShare = 0.5;

    public const double AllyMultiplierAtTopLevel = 1.0 - AllyShare * SecondWind.Constants.PhysicalDamageReductionLevel4;

    public static readonly AuraDef PartyBuff = AuraDef.Effect(TalentName, PartyBuffEffectId,
        modifiers: [StatModifier.More(StatType.PhysicalIncomingDamageMultiplier, AllyMultiplierAtTopLevel),
            StatModifier.More(StatType.MagicalIncomingDamageMultiplier, AllyMultiplierAtTopLevel)]);

    public static readonly AuraDef Passive =AuraDef.Internal(TalentName, 0, modifiers: StatModifier.Add(StatType.Spirit, Constants.TalentAddedSpiritPassive));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        hero.PassiveAuras.Add(Passive);
        hero.AbilityDamageMultipliers.Add((_, now) => hero.Auras.HasAura(Siegebreaker.Buff, now) ? SiegebreakerDamage : 1.0);
        if (hero.GetAbility<ShieldThrow>() is { } shieldThrow)
        {
            shieldThrow.Thrown += ctx => hero.GainResource(Hero.SpiritPoints, Constants.SpiritPointGainNumPoints, ctx);
        }
    }
}
