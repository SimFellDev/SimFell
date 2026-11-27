namespace FellowshipSim.Core.Heroes.Sylvie.Talents;

/// <summary>
/// Talent 197: "The cooldown of your Safe Haven is reduced each time one of your plants wither. Prickly Vine - 1 second, Life
/// Petal - 2 seconds, Heart Bloom - 3 seconds."
/// </summary>
public partial class NurturedHaven : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var sylvie = (Sylvie)hero;
        void Reduce(SimulationContext ctx, double seconds) =>
            hero.ReduceCooldown(sylvie.SafeHaven.Name, SimTime.FromSeconds(seconds), ctx.CurrentTime);
        sylvie.PricklyVine.Withered += ctx => Reduce(ctx, Constants.ReducedCooldownDespawnProjectileTurretReductionInSeconds);
        sylvie.LifePetal.Withered += ctx => Reduce(ctx, Constants.ReducedCooldownDespawnHealingAoeTotemReductionInSeconds);
        sylvie.HeartBloom.Withered += ctx => Reduce(ctx, Constants.ReducedCooldownDespawnDurationalAoeHealPlacementReductionInSeconds);
    }
}
