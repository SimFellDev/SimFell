using FellowshipSim.Core.Heroes.Meiko.Abilities;

namespace FellowshipSim.Core.Heroes.Meiko.Talents;

/// <summary>
/// Talent 97: "Enemies hit by Spirited Vortex have 20% reduced attack speed for 5 seconds." Effect 1511 (named Harsh Winds in
/// the game data): AttackSpeed × <see cref="Constants.ReducedAttackSpeedAttackSpeedMultiplier"/> (MultiplyCompound) for
/// <see cref="Constants.ReducedAttackSpeedDuration"/> s on each enemy a vortex hit struck (tuning
/// <c>ReducedAttackSpeed.AttackSpeedMultiplier</c> and <c>.Duration</c> of talent 97). UNVERIFIED: none of the logged fights in
/// the measure's dungeons has the talent.
/// </summary>
public partial class DebilitatingVortex : Talent
{
    public const int DebuffEffectId = 1511;

    public static readonly AuraDef Debuff = AuraDef.Effect("Harsh Winds", DebuffEffectId, Constants.ReducedAttackSpeedDuration,
        modifiers: StatModifier.More(StatType.AttackSpeed, Constants.ReducedAttackSpeedAttackSpeedMultiplier));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<SpiritedVortex>() is not { } vortex) return;
        vortex.Hit += (in hit) => hit.Target?.Auras.Apply(Debuff, hit.Timestamp);
    }
}
