namespace FellowshipSim.Core.Heroes.Sylvie.Talents;

/// <summary>
/// Talent 661: "Each time your Prickly Vines deal damage, your Life Petal triggers an additional tick of its healing at 25%
/// power. Your Prickly Vines deal 12% more damage for each player that has a Pink Flutterfly." Game data: the extra tick is
/// ×0.25 at the petal's wane now (ubergraph 3363), and the throw is ×(1 + 0.12 × the Pink Flutterflies healing through
/// Fluttercall: Heal) (game-data-authority: the GMMC's <c>CalculateBaseMagnitude</c> 217 to 534 reads
/// <c>Get Amount of Butterflies</c>, the pink ones in the Activated state; Restore Life's Pollinating effect has them
/// Occupied, and Sylvie's Idle effect has them Available).
/// </summary>
public partial class Symbiosis : Talent
{
    /// <summary>The talent text: "an additional tick of its healing at 25% power".</summary>
    public const double ExtraTickPower = 0.25;

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var sylvie = (Sylvie)hero;
        sylvie.PricklyVine.Thrown += ctx => sylvie.LifePetal.ExtraTick(ctx, ExtraTickPower);
        sylvie.PricklyVine.ThrowMultipliers.Add(_ => 1.0 + Constants.DamageIncreasePerPinkButterflyDamageIncrease * sylvie.FluttercallHeal.AssignedCount);
    }
}
