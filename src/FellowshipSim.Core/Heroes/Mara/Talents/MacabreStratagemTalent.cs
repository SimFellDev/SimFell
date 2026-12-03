namespace FellowshipSim.Core.Heroes.Mara.Talents;

public class MacabreStratagemTalent : Talent
{
    public const int TalentId = 10000;
    public const string TalentName = "Macabre Stratagem";

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero) => ((Mara)hero).HasMacabreStratagem = true;
}
