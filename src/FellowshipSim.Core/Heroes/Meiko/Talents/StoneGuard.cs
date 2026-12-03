using FellowshipSim.Core.Heroes.Meiko.Abilities;

namespace FellowshipSim.Core.Heroes.Meiko.Talents;

public partial class StoneGuard : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<StoneShield>() is not { } stoneShield) return;
        hero.OnHealingDone += (done, ability, member, ctx) =>
        {
            if (ability is not MeikoAbility and not Peacefield.Hot || !ReferenceEquals(member, ctx.HeroMember) || done.Amount <= 0) return;
            stoneShield.Replenish(Constants.HealMultiplier * done.Amount, ctx.CurrentTime);
        };
    }
}
