using FellowshipSim.Core.Heroes.Gunde;
using FellowshipSim.Core.Heroes.Gunde.Abilities;

namespace FellowshipSim.Core.Customization.Legendaries;

public partial class BleedingHearts : Legendary
{
    public const double ExtraStrikeDelaySeconds = 0.23;
    public const double HighHealthThreshold = 0.8;
    public const double HighHealthCritChance = 1.0;
    public static readonly ProcKey ProcKey = ProcKey.Of("bleeding_hearts");

    public override void Bind(Hero hero)
    {
        if (hero is not Gunde gunde || gunde.GetAbility<HeartSplitter>() is not { } heartSplitter) return;
        heartSplitter.SetCharges(Tuned.ChargesNumOfCharges);
        heartSplitter.TargetCritChanceBonuses.Add(target => target.HealthFraction > Tuned.HighHealthThreshold ? Tuned.HighHealthCritChance : 0.0);
        heartSplitter.Cast += (ctx, target, rend) =>
        {
            if (!ctx.Outcomes.RollProc(ProcKey, Tuned.ChargesDoubleStrikeChance, ctx, target)) return;
            ctx.Schedule(SimTime.FromSeconds(Tuned.ExtraStrikeDelaySeconds), c =>
            {
                if (target is { IsSleeping: false }) heartSplitter.Strike(c, target, rend, extra: true);
            }, Name);
        };
    }
}
