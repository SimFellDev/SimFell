using FellowshipSim.Core.Heroes.Tariq.Abilities;

namespace FellowshipSim.Core.Heroes.Tariq.Talents;

public class BloodAndThunder : Talent
{
    public const int TalentId = 74;
    public const string TalentName = "Blood & Thunder";
    public const double ProcChance = 0.20;
    public static readonly ProcKey ProcKey = ProcKey.Of("blood_and_thunder");

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<HeavyStrike>() is not { } heavyStrike || hero.GetAbility<ChainLightning>() is not { } chainLightning) return;
        heavyStrike.Struck += (ctx, target) =>
        {
            if (ctx.Outcomes.RollProc(ProcKey, ProcChance, ctx, target)) chainLightning.FreeCast(ctx, target, this);
        };
    }
}
