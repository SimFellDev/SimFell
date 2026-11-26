using FellowshipSim.Core.Domain;

namespace FellowshipSim.Core.Dungeons.Affixes;

/// <summary>
/// Dungeon affix 11: "Periodically, one hero is afflicted by an icy curse. After 5 seconds the curse erupts, dealing magic
/// damage to all heroes within the radius and rooting them for 3 seconds." With the setting <c>incoming_damage</c> the curse comes
/// every <see cref="Constants.SpawnPeriodMin"/> to <see cref="Constants.SpawnPeriodMax"/> seconds (<see cref="ModifierTimer"/>;
/// ability 9, WaitForModifierTrigger(35, 50, false, true, true, true)) and erupts <see cref="Constants.WindupDuration"/> +
/// <see cref="Constants.ExplosionDelay"/> seconds later: <see cref="Constants.FlatDamage"/> through the preset EnemyMagicalArea on
/// each living member. The game's radius is 600 around the afflicted hero; a sim has no positions, so every member is within it
/// (UNVERIFIED). The root of <see cref="Constants.RootDuration"/> seconds is not modelled.
/// </summary>
public sealed partial class BindingIce : DungeonAffix
{
    public override int Id => AffixId;
    public override string Name => AffixName;

    /// <summary>The name of the eruption's hit.</summary>
    public const string EruptionName = "Binding Ice";

    internal override void Begin(AffixRun run)
    {
        if (!run.IncomingDamage) return;
        _ = new ModifierTimer(run, Constants.SpawnPeriodMin, Constants.SpawnPeriodMax, paused: false, c =>
            c.Schedule(SimTime.FromSeconds(Constants.WindupDuration + Constants.ExplosionDelay), _ =>
            {
                foreach (var member in run.Living.ToList())
                {
                    run.Hit(member, AffixAbilityId, EruptionName, Constants.FlatDamage, EffectCalculationPresets.EnemyMagicalArea);
                }
            }, EruptionName));
    }
}
