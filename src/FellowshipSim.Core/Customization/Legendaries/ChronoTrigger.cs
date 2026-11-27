using FellowshipSim.Core.Heroes.Aeona;

namespace FellowshipSim.Core.Customization.Legendaries;

/// <summary>
/// Legendary power 618 (Timeweaver Dress): "Your Unfolding Doom cooldown is reduced to 30 seconds, but its duration is also
/// reduced to 15 seconds. While Unfolding Doom is active, Time Shard has +100% critical strike chance and your Echoes of Ruin
/// and Entropy's Claim have +20% increased tick rate." Unfolding Doom's cooldown and Mana times
/// <c>Constants.AbilityDamageIncreaseCooldownMultiplier</c> and <c>Constants.AbilityDamageIncreaseManaMultiplier</c>, its debuff
/// 15 s, and the two damage over time effects tick at <c>Constants.TickIntervalMultiplier</c> of their period on every
/// enemy while an enemy in combat has the debuff. Combat logs (PFtrX9RZJxmv1QfT fight 2): Unfolding Doom on 12.1 from 21.314
/// to 36.343 s; Echoes of Ruin on 12.1, 15.2 and 17.1 ticks 1.40 to 1.51 s apart on all three to 35.007 s, then 1.60 s and
/// 2.04 to 2.11 s apart after the debuff's end. Combat logs (every Aeona slice of data/fights wears the dress):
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
        aeona.EchoesOfRuin.PeriodScaler = ctx => TickScaler(aeona, ctx);
        aeona.EntropysClaim.PeriodScaler = ctx => TickScaler(aeona, ctx);
        // The rate follows the debuff on every running instance: it starts with the debuff and ends with it.
        doom.Doomed += (ctx, _) =>
        {
            Rate(aeona, ctx);
            ctx.Schedule(SimTime.FromSeconds(doom.DebuffDurationSeconds + AuraContainer.ExpiryLagSeconds), c => Rate(aeona, c), Name);
        };
        aeona.TimeShard.ExtraCritChance = (target, now) =>
            target.Auras.HasAura(Heroes.Aeona.Abilities.UnfoldingDoom.Debuff, now) ? Constants.AbilityDamageIncreaseCastedSingleTargetProjectileAdditionalCritChance : 0.0;
    }

    private static double TickScaler(Aeona aeona, SimulationContext ctx) =>
        aeona.UnfoldingDoom.IsActive(ctx) ? Constants.TickIntervalMultiplier : 1.0;

    private static void Rate(Aeona aeona, SimulationContext ctx)
    {
        double scaler = TickScaler(aeona, ctx);
        aeona.EchoesOfRuin.Splinters.SetPeriodScaler(ctx, scaler);
        aeona.EntropysClaim.Erosion.SetPeriodScaler(ctx, scaler);
    }
}
