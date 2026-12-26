using FellowshipSim.Core.Heroes.Helena.Abilities;

namespace FellowshipSim.Core.Heroes.Helena.Talents;

public partial class MasterOfWar : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<GrandMelee>() is not { } grandMelee) return;
        hero.OnDamageTaken += (taken, _, ctx) =>
        {
            if (taken.Outcome != IncomingHitOutcome.Block) return;
            hero.CooldownOf(grandMelee).Reduce(SimTime.FromSeconds(Tuned.CooldownReductionInSeconds), ctx.CurrentTime);
        };
    }
}
