using FellowshipSim.Core.Domain;

namespace FellowshipSim.Core.Dungeons.Affixes;

/// <summary>
/// Dungeon affix 14: "Periodically, burning meteors crash down on heroes, splitting up into fragments that damage and stun on
/// impact." With the setting <c>incoming_damage</c> the meteors come every <see cref="Constants.SpawnPeriodMin"/> to
/// <see cref="Constants.SpawnPeriodMax"/> seconds (<see cref="ModifierTimer"/>; ability 143, WaitForModifierTrigger(40, 55, false,
/// true, true, true)), one for each living member. Meteor <c>i</c> of the members lands
/// <c>max(0.5 i, 0.01)</c> + <see cref="Constants.IndicatorDuration"/> + <see cref="MeteorFallDelay"/> seconds after the trigger
/// on a random point within <see cref="Constants.PlacementMaxRadius"/> of its member. It hits a member within
/// <see cref="Constants.MeteorRadius"/> of the point: <see cref="Constants.MeteorFlatDamage"/> through the preset EnemyMagicalArea.
/// A meteor hitting nobody splits into four fragments, which a sim does not model.
/// </summary>
public sealed partial class MeteorRain : DungeonAffix
{
    public override int Id => AffixId;
    public override string Name => AffixName;

    /// <summary>The name of the meteor's hit.</summary>
    public const string MeteorName = "Meteor Rain: Meteor";

    /// <summary>Game data: <c>BP_DungeonModifier_MeteorRain</c>'s meteor <c>MeteorFallDelay</c>, seconds from the indicator's end to the impact.</summary>
    public const double MeteorFallDelay = 0.55;

    /// <summary>
    /// The chance a meteor lands on the member it was placed for: the share of the placement disc the meteor's radius covers,
    /// (<see cref="Constants.MeteorRadius"/> over <see cref="Constants.PlacementMaxRadius"/>) squared. UNVERIFIED: the game
    /// draws the point as a random navigable point, and its density is not read.
    /// </summary>
    public const double HitChance = (double)Constants.MeteorRadius * Constants.MeteorRadius / ((double)Constants.PlacementMaxRadius * Constants.PlacementMaxRadius);

    internal override void Begin(AffixRun run)
    {
        if (!run.IncomingDamage) return;
        _ = new ModifierTimer(run, Constants.SpawnPeriodMin, Constants.SpawnPeriodMax, paused: false, c =>
        {
            var members = run.Living.Where(m => m.TakesDamage).ToList();
            for (int i = 0; i < members.Count; i++)
            {
                var member = members[i];
                double delay = Math.Clamp(0.5 * i, 0.01, 20) + Constants.IndicatorDuration + MeteorFallDelay;
                c.Schedule(SimTime.FromSeconds(delay), x =>
                {
                    if (x.PartyRng.NextDouble() < HitChance)
                    {
                        run.Hit(member, AffixAbilityId, MeteorName, Constants.MeteorFlatDamage, EffectCalculationPresets.EnemyMagicalArea);
                    }
                }, MeteorName);
            }
        });
    }
}
