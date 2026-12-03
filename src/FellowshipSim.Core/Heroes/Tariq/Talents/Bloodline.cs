namespace FellowshipSim.Core.Heroes.Tariq.Talents;

public partial class Bloodline : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero is Tariq tariq) tariq.FuryPerSecond += Constants.PassiveResourceGenerationFuryPerTick * Tariq.Fury.Max;
    }
}
