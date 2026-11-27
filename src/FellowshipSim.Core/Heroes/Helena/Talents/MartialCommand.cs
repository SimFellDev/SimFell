using FellowshipSim.Core.Heroes.Helena.Abilities;

namespace FellowshipSim.Core.Heroes.Helena.Talents;

/// <summary>
/// Talent 14: "While Siegebreaker is active you deal 25% more damage and 50% your damage reduction from Toughness is shared
/// with all allies. Your Spirit is increased by +5% and each time you use your Shield Throw abililty you generate 2 Spirit
/// Points." Game data: Warmaster.BouncyProjectile.Talent.SpiritPointGain.NumPoints 2; the damage is effect 1239's
/// DamageScale x1.15 (codex), not the tooltip's 25%. Combat logs (17 fights): hits under Siegebreaker deal 0.92-0.94 of
/// what x1.25 gives.
/// </summary>
public partial class MartialCommand : Talent
{
    public const double SiegebreakerDamage = 1.15;

    /// <summary>Effect 1240 (<c>GE_Warmaster_SharedToughnessAura_PartyBuff</c>), on each ally within 40 m while Siegebreaker's 1239 lasts.</summary>
    public const int PartyBuffEffectId = 1240;

    /// <summary>
    /// The ally's share of Helena's Toughness damage reduction: the literal 0.5 at offset 461 of
    /// <c>GA_Warmaster_Passive_SharedToughnessAura_PartyControl.UpdateEffectToughness</c>, which sets effect 1240's
    /// PhysicalIncomingDamageMultiplier and MagicalIncomingDamageMultiplier (MultiplyCompound, <c>SetByCaller.IncomingDamageScale</c>)
    /// to 1 − 0.5 × the reduction of Helena's Toughness level, live.
    /// </summary>
    public const double AllyShare = 0.5;

    /// <summary>
    /// The ally's multiplier at Toughness level 4: 1 − <see cref="AllyShare"/> × <c>PhysicalDamageReductionLevel4</c> (0.35) =
    /// 0.825. A replay of another player has no reading of Helena's Toughness, so its aura takes the level-4 value. Logs: the
    /// hits on Elarion, Vigour, Sylvie and Mara under 1001240 have a median engine over log ratio of 1.212 on magic hits (227,
    /// 183, 275 and 348 hits), and Sylvie's physical hits 1.212 (244); by fight, Vigour's magic hits in Prvc4XmbdHBaVRKy fight 12
    /// (35 of 88 at 1.212) and YFXWfABdbaMRPV6Q fight 6 (32 of 64), Sylvie's in xkGbdm8aNDwTcgjF fight 17 (39 of 69).
    /// UNVERIFIED: Helena's level at each hit.
    /// </summary>
    public const double AllyMultiplierAtTopLevel = 1.0 - AllyShare * SecondWind.Constants.PhysicalDamageReductionLevel4;

    /// <summary>Effect 1240 on an ally, at Helena's Toughness level 4.</summary>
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
