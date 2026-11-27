using FellowshipSim.Core.Heroes.Aeona;

namespace FellowshipSim.Core.Customization.Legendaries;

/// <summary>
/// Legendary power 618 (Timeweaver Dress): "Your Unfolding Doom cooldown is reduced to 30 seconds, but its duration is also
/// reduced to 15 seconds. While Unfolding Doom is active, Time Shard has +100% critical strike chance and your Echoes of Ruin
/// and Entropy's Claim have +20% increased tick rate." Unfolding Doom's cooldown and Mana times
/// <c>Constants.AbilityDamageIncreaseCooldownMultiplier</c> and <c>Constants.AbilityDamageIncreaseManaMultiplier</c>, its debuff
/// 15 s (effect 2624's talent duration), and the two damage over time effects applied to an enemy with the debuff tick at
/// <c>Constants.TickIntervalMultiplier</c> of their period. Combat logs (every Aeona slice of data/fights wears the dress):
/// PFtrX9RZJxmv1QfT fight 2 has 1002624 for 15000 ms at each application. Time Shard's hits on an enemy with the debuff add
/// <c>Constants.AbilityDamageIncreaseCastedSingleTargetProjectileAdditionalCritChance</c> crit chance: 1,450 of the 1,593 Time Shard hits of the 8 Aeona slices crit.
/// </summary>
public partial class ChronoTrigger : Legendary
{
    /// <summary>
    /// Unfolding Doom's debuff seconds under the power: its 20 s times <c>Constants.AbilityDamageIncreaseDurationMultiplier</c>.
    /// </summary>
    public const double DebuffSeconds = Heroes.Aeona.Abilities.UnfoldingDoom.DebuffSeconds * Constants.AbilityDamageIncreaseDurationMultiplier;

    public override void Bind(Hero hero)
    {
        if (hero is not Aeona aeona) return;
        var doom = aeona.UnfoldingDoom;
        doom.ScaleCooldown(Constants.AbilityDamageIncreaseCooldownMultiplier);
        doom.ManaCostMultipliers.Add(_ => Constants.AbilityDamageIncreaseManaMultiplier);
        doom.DebuffDurationSeconds = DebuffSeconds;
        aeona.EchoesOfRuin.PeriodScaler = now => TickScaler(aeona, now);
        aeona.EntropysClaim.PeriodScaler = now => TickScaler(aeona, now);
        aeona.TimeShard.ExtraCritChance = (target, now) =>
            target.Auras.HasAura(Heroes.Aeona.Abilities.UnfoldingDoom.Debuff, now) ? Constants.AbilityDamageIncreaseCastedSingleTargetProjectileAdditionalCritChance : 0.0;
    }

    private static double TickScaler(Aeona aeona, SimTime now) =>
        aeona.CurrentTarget is { } target && target.Auras.HasAura(Heroes.Aeona.Abilities.UnfoldingDoom.Debuff, now)
            ? Constants.TickIntervalMultiplier : 1.0;
}
