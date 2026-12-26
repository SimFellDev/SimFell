namespace FellowshipSim.Core.Heroes.Sylvie.Talents;

public partial class SynchronizedFluttering : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var heal = ((Sylvie)hero).FluttercallHeal;
        heal.Overcharged = true;
        heal.OverchargedTargets = Tuned.CastedMultiMaxTargets;
        heal.SynchronizedFlutteringManaMultiplier = Tuned.CastedMultiManaMultiplier;
    }
}
