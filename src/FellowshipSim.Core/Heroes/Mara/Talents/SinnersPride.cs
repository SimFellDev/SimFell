using FellowshipSim.Core.Heroes.Mara.Abilities;

namespace FellowshipSim.Core.Heroes.Mara.Talents;

public partial class SinnersPride : Talent
{
    public const double SecondsPerComboPoint = 0.6;

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        hero.OnResourceSpent += (resource, amount, now) =>
        {
            if (resource == Mara.ComboPoints && amount > 0) hero.ReduceCooldown<MaidenOfDeath>(SimTime.FromSeconds(Tuned.SecondsPerComboPoint * amount), now);
        };
    }
}
