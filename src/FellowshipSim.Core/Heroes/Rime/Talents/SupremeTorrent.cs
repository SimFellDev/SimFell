using FellowshipSim.Core.Heroes.Rime.Abilities;

namespace FellowshipSim.Core.Heroes.Rime.Talents;

public partial class SupremeTorrent : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var torrent = hero.GetAbility<FreezingTorrent>();
        torrent?.AddDamageMultiplier(Tuned.DamageBonusDamageScale);
        torrent?.ExtendChannel(Tuned.IncreasedChannelDurationAddedSeconds);
        if (torrent != null) torrent.FullFinalTick = true;
    }
}
