using FellowshipSim.Core.Heroes.Meiko.Abilities;

namespace FellowshipSim.Core.Heroes.Meiko.Talents;

public partial class ConclusiveStrikes : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        foreach (var finisher in hero.Abilities.OfType<MeikoFinisher>())
        {
            if (finisher is not EarthfistBarrage) finisher.AddDamageMultiplier(Constants.FinishersTalentIncreasedDamageScaler);
        }
    }
}
