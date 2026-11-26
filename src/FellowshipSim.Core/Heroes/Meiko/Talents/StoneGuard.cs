using FellowshipSim.Core.Heroes.Meiko.Abilities;

namespace FellowshipSim.Core.Heroes.Meiko.Talents;

/// <summary>
/// Talent 446: "Any time you gain health from your self healing abilities, 10% of the healing amount also replenishes your
/// Stone Shield's health. When you have less than 3 stones active, fully replenishing a Stone will add a new one to your
/// active Stone Shield." Each heal of Meiko's own abilities on her that restores health gives
/// <see cref="Constants.HealMultiplier"/> of it to the stones (<see cref="StoneShield.Replenish"/>; game data:
/// <c>GA_Meiko_Passive_Talent_SelfHealToStoneHealth</c> 1889 to 2523, the heals of Serenity, Peacefield, Lashing Stormkick
/// and Earthfist Barrage). UNVERIFIED: the heal's amount with its overheal or without; taken without.
/// </summary>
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
