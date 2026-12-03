using FellowshipSim.Core.Heroes.Aeona;

namespace FellowshipSim.Core.Customization.Legendaries;

public partial class ChronoTrigger : Legendary
{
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
