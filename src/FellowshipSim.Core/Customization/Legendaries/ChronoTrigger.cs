using FellowshipSim.Core.Heroes.Aeona;

namespace FellowshipSim.Core.Customization.Legendaries;

public partial class ChronoTrigger : Legendary
{
    public override void Bind(Hero hero)
    {
        if (hero is not Aeona aeona) return;
        var doom = aeona.UnfoldingDoom;
        doom.ScaleCooldown(Tuned.AbilityDamageIncreaseCooldownMultiplier);
        doom.ManaCostMultipliers.Add(_ => Tuned.AbilityDamageIncreaseManaMultiplier);
        doom.DebuffDurationSeconds *= Tuned.AbilityDamageIncreaseDurationMultiplier;
        aeona.EchoesOfRuin.PeriodScaler = ctx => TickScaler(aeona, ctx);
        aeona.EntropysClaim.PeriodScaler = ctx => TickScaler(aeona, ctx);
        doom.Doomed += (ctx, _) =>
        {
            Rate(aeona, ctx);
            ctx.Schedule(SimTime.FromSeconds(doom.DebuffDurationSeconds + AuraContainer.ExpiryLagSeconds), c => Rate(aeona, c), Name);
        };
        aeona.TimeShard.ExtraCritChance = (target, now) =>
            target.Auras.HasAura(Heroes.Aeona.Abilities.UnfoldingDoom.Debuff, now) ? Tuned.AbilityDamageIncreaseCastedSingleTargetProjectileAdditionalCritChance : 0.0;
    }

    private double TickScaler(Aeona aeona, SimulationContext ctx) =>
        aeona.UnfoldingDoom.IsActive(ctx) ? Tuned.TickIntervalMultiplier : 1.0;

    private void Rate(Aeona aeona, SimulationContext ctx)
    {
        var scaler = TickScaler(aeona, ctx);
        aeona.EchoesOfRuin.Splinters.SetPeriodScaler(ctx, scaler);
        aeona.EntropysClaim.Erosion.SetPeriodScaler(ctx, scaler);
    }
}
