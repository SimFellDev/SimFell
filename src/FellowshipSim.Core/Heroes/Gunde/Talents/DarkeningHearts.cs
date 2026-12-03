using FellowshipSim.Core.Heroes.Gunde.Abilities;

namespace FellowshipSim.Core.Heroes.Gunde.Talents;

public partial class DarkeningHearts : Talent
{
    public const double LowHealthThreshold = 0.3;

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var heartSplitter = hero.GetAbility<HeartSplitter>();
        if (heartSplitter == null) return;
        heartSplitter.AddDamageMultiplier(Constants.IncreasedDirectDamageDamageScale);
        heartSplitter.TargetCritChanceBonuses.Add(target => target.HealthFraction <= LowHealthThreshold ? Constants.LowHealthTargetAddedCriticalStrikeChance : 0.0);
    }
}
