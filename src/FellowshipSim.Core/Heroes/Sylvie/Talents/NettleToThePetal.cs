namespace FellowshipSim.Core.Heroes.Sylvie.Talents;

/// <summary>
/// Talent 176: "Each time you deal damage with Nettlebolt, your Life Petal triggers an additional tick of its healing." A full
/// tick of each Life Petal alive, at its wane now (game data: the extra tick reads the time scale and moves nothing).
/// </summary>
public partial class NettleToThePetal : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var sylvie = (Sylvie)hero;
        sylvie.Nettlebolt.Damaged += (ctx, _) => sylvie.LifePetal.ExtraTick(ctx, 1.0);
    }
}
