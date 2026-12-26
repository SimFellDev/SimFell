namespace FellowshipSim.Core.Heroes.Sylvie.Talents;

public partial class Symbiosis : Talent
{
    public const double ExtraTickPower = 0.25;

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var sylvie = (Sylvie)hero;
        sylvie.PricklyVine.Thrown += ctx => sylvie.LifePetal.ExtraTick(ctx, Tuned.ExtraTickPower);
        sylvie.PricklyVine.ThrowMultipliers.Add(_ => 1.0 + Tuned.DamageIncreasePerPinkButterflyDamageIncrease * sylvie.FluttercallHeal.AssignedCount);
    }
}
