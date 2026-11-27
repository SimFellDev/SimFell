namespace FellowshipSim.Core.Heroes.Sylvie.Talents;

/// <summary>
/// Talent 660: "Your Fluttercall: Heal has 25% increased healing on targets that have Flutterfly: Restore Life active."
/// Effect 3132 (IncomingHealMultiplier 1.25) while the target has Restore Life's heal over time, read on Fluttercall: Heal alone.
/// </summary>
public partial class ShimmeringWings : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var sylvie = (Sylvie)hero;
        sylvie.FluttercallHeal.HealMultipliers.Add((member, _) =>
            sylvie.RestoreLife.HasHot(member) ? Constants.IncreaseHealingToSimplePinkFlutterflyHealScaler : 1.0);
    }
}
