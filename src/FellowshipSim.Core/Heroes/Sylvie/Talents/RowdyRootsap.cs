namespace FellowshipSim.Core.Heroes.Sylvie.Talents;

/// <summary>
/// Talent 196: "Your Enfeebling Rootsap causes the target and all enemies within a 700 radius of the target to have 50% reduced
/// Attack Speed and 50% reduced Movement Speed while active."
/// </summary>
public partial class RowdyRootsap : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero) { }
}
