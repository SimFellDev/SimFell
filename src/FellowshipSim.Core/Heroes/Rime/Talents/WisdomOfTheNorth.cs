using FellowshipSim.Core.Heroes.Rime.Abilities;

namespace FellowshipSim.Core.Heroes.Rime.Talents;

public partial class WisdomOfTheNorth : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        Ability?[] reduced = [hero.GetAbility<IceBlitz>(), hero.GetAbility<FlightOfTheNavir>(), hero.GetAbility<WintersBlessing>()];
        void ReduceCooldowns(int orbs, SimTime now)
        {
            var amount = SimTime.FromSeconds(Constants.CooldownReductionPerOrbSpent * orbs);
            foreach (var ability in reduced)
            {
                if (ability != null) hero.ReduceCooldown(ability.Name, amount, now);
            }
        }
        hero.OnResourceSpent += (resource, amount, now) =>
        {
            if (resource == Rime.WinterOrbsResource) ReduceCooldowns((int)amount, now);
        };
        hero.OnResourceOverflow += (resource, amount, now) =>
        {
            if (resource == Rime.WinterOrbsResource) ReduceCooldowns((int)amount, now);
        };
    }
}
