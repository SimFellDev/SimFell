using FellowshipSim.Core.Heroes.Meiko.Abilities;

namespace FellowshipSim.Core.Heroes.Meiko.Talents;

public partial class PerfectStorm : Talent
{
    private static readonly TallyName TalentTallyName = TallyName.Of(TalentName);

    public static readonly ProcKey ProcKey = ProcKey.Of("perfect_storm");
    public const int DamageId = 2310;

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<LashingStormkick>() is not { } lashing) return;
        lashing.Kicked += (ctx, target, multiplier) =>
        {
            var chance = Tuned.Chance * (1.0 + hero.GetHaste(ctx.CurrentTime));
            if (!ctx.Outcomes.RollProc(ProcKey, chance, ctx, target)) return;
            ctx.Schedule(SimTime.FromSeconds(Tuned.DelayBetweenStrikes),
                c => lashing.Kick(c, target, multiplier * Tuned.DamageMultiplier, DamageId, TalentTallyName), TalentName);
        };
    }
}
