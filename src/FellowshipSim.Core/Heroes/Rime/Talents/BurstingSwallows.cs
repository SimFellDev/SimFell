using FellowshipSim.Core.Heroes.Rime.Abilities;

namespace FellowshipSim.Core.Heroes.Rime.Talents;

public partial class BurstingSwallows : Talent
{
    public const double ProcChance = 0.12;

    public override string Name => TalentName;
    public override int Id => TalentId;

    public static readonly ProcKey ProcKey = ProcKey.Of("bursting_swallows");

    public override void Bind(Hero hero)
    {
        var burstingIce = hero.GetAbility<BurstingIce>();
        if (burstingIce == null) return;
        var swallows = new FrostSwallows?[] { hero.GetAbility<FrostSwallows>(), hero.GetAbility<FlightOfTheNavir>()?.Swallows };
        foreach (var frostSwallows in swallows.OfType<FrostSwallows>())
        {
            frostSwallows.Hit += (in hit) =>
            {
                var ctx = hit.SimContext;
                if (ctx == null || hit.Target == null) return;
                if (ctx.Outcomes.RollProc(ProcKey, Tuned.ProcChance, ctx)) burstingIce.DealPulse(ctx, hit.Target);
            };
        }
    }
}
