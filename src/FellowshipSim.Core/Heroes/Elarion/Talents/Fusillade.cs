using FellowshipSim.Core.Heroes.Elarion.Abilities;

namespace FellowshipSim.Core.Heroes.Elarion.Talents;

public partial class Fusillade : Talent
{
    public const double CritChance = 0.2;

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<HeartseekerBarrage>() is not { } barrage) return;
        barrage.ExtendChannel(Tuned.ChanneledMultiProjectileDebuffTalentIncreasedChannelDurationAmount);
        barrage.ArrowCritChance += Tuned.CritChance;
    }
}
