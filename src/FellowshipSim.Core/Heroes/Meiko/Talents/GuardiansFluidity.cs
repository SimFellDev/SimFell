using FellowshipSim.Core.Heroes.Meiko.Abilities;

namespace FellowshipSim.Core.Heroes.Meiko.Talents;

public partial class GuardiansFluidity : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero is not Meiko meiko) return;
        meiko.Finished += (ctx, _, _) =>
            hero.ReduceCooldown<StoneShield>(SimTime.FromSeconds(Constants.CooldownReductionInSeconds), ctx.CurrentTime);
    }
}
