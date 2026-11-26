using FellowshipSim.Core.Heroes.Meiko.Abilities;

namespace FellowshipSim.Core.Heroes.Meiko.Talents;

/// <summary>
/// Talent 90: "When you activate Stone Shield you take 20% reduced damage for 8 seconds." Effect 1512:
/// IncomingDamageMultiplier × <see cref="Constants.IncomingDamageMultiplierDamageMultiplier"/> (MultiplyCompound) for
/// <see cref="Constants.IncomingDamageMultiplierDuration"/> s (tuning <c>IncomingDamageMultiplier.DamageMultiplier</c> and
/// <c>.Duration</c> of talent 90). Combat logs (7Zmfx9gq6HjvThzc fight 2): 35 applications of 1001512 of 8 s from ability 1122,
/// one at each of the 37 Stone Shield casts but two refreshes.
/// </summary>
public partial class ResonanceOfEarth : Talent
{
    public const int BuffEffectId = 1512;

    public static readonly AuraDef Buff = AuraDef.Effect(TalentName, BuffEffectId, Constants.IncomingDamageMultiplierDuration,
        modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, Constants.IncomingDamageMultiplierDamageMultiplier));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<StoneShield>() is not { } stoneShield) return;
        stoneShield.Activated += ctx => hero.Auras.Apply(Buff, ctx.CurrentTime);
    }
}
