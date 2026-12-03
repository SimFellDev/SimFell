namespace FellowshipSim.Core.Heroes.Ardeos.Talents;

public partial class BurningInitiative : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var cinders = hero.Resources.Get(Ardeos.Cinders);
        cinders.Initial += Constants.AdditionalOrbResources * Ardeos.CindersPerBurningEmber;
        cinders.Current = cinders.Initial;
    }
}
