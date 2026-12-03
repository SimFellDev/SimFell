using FellowshipSim.Core.Heroes.Elarion.Abilities;

namespace FellowshipSim.Core.Heroes.Elarion.Talents;

public partial class SwiftReload : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<HighwindArrow>() is not { } highwind) return;
        var reduction = SimTime.FromSeconds(Constants.HitReducesCooldownCooldownReductionInSeconds);
        highwind.Hit += (in DamageContext hit) => hero.ReduceCooldown(highwind.Name, reduction, hit.Timestamp);
    }
}
