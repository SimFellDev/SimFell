namespace FellowshipSim.Core.Heroes.Vigour.Talents;

/// <summary>
/// Talent 62: "When an enemy dies while Soulbrand is active on them you instantly gain 50% of the Radiant Rune power it would
/// have generated in the time that was remaining and trigger an explosion dealing 16% of the damage that was remaining to all
/// nearby enemies." Tuning <c>DamageToAoe.ResourceGainMultiplier</c> 0.5 and <c>RemainingDamageMultiplier</c> 0.16.
/// UNVERIFIED: no Vigour slice of the patch has the talent; the explosion's damage ID.
/// </summary>
public partial class RupturedSoul : Talent
{
    private sealed class Explosion(Vigour owner) : Ability(owner, TalentId, TalentName)
    {
        public override void Execute(SimulationContext ctx, EnemyTarget target) { }

        public void Deal(SimulationContext ctx, double amount)
        {
            foreach (var enemy in ctx.Outcomes.SelectTargets(DamageLogId, ctx.ActiveEnemies, ctx))
                ctx.ApplyDamage(Owner, enemy, amount, DamageLogId, Name, canCrit: false, 0.0, 1.0);
        }
    }

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var vigour = (Vigour)hero;
        var explosion = new Explosion(vigour);
        vigour.Soulbrand.BrandedEnemyDied += (ctx, _, shareLeft, tickDamage) =>
        {
            double ticksLeft = shareLeft * Abilities.Soulbrand.AbilityDuration / Abilities.Soulbrand.AbilityPeriod;
            vigour.GainRunes(Constants.DamageToAoeResourceGainMultiplier * ticksLeft * Abilities.Soulbrand.Constants.ResourceFractionGainPerTick, ctx);
            double remaining = ticksLeft * tickDamage;
            if (remaining > 0) explosion.Deal(ctx, remaining * Constants.DamageToAoeRemainingDamageMultiplier);
        };
    }
}
