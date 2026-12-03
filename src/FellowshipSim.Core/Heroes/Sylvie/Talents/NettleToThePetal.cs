namespace FellowshipSim.Core.Heroes.Sylvie.Talents;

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
