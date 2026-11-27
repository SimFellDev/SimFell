namespace FellowshipSim.Core.Heroes.Sylvie.Talents;

/// <summary>
/// Talent 661: "Each time your Prickly Vines deal damage, your Life Petal triggers an additional tick of its healing at 25%
/// power. Your Prickly Vines deal 12% more damage for each player that has a Pink Flutterfly." Game data: the extra tick is
/// ×0.25 at the petal's wane now (ubergraph 3363), and the throw is ×(1 + 0.12 × the players with a Pink Flutterfly)
/// (GMMC 488 to 534). A player has Pink Flutterflies from Fluttercall: Heal and from Fluttercall: Restore Life's wait and heal
/// over time ("Beckon two Pink Flutterflies to dance around target ally"). Combat logs: with Restore Life's counted, Prickly
/// Vine's normal hits read 0.997 of the log over the 18 Sylvie fights (45,364 pairs), against 1.009 with Fluttercall: Heal's
/// alone once Restore Life calls two of them away.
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
        sylvie.PricklyVine.ThrowMultipliers.Add(ctx =>
        {
            int players = 0;
            foreach (var member in ctx.Party)
                if (sylvie.FluttercallHeal.HasFlutterfly(member) || sylvie.RestoreLife.HasPinkFlutterflies(member, ctx.CurrentTime)) players++;
            return 1.0 + Constants.DamageIncreasePerPinkButterflyDamageIncrease * players;
        });
    }
}
