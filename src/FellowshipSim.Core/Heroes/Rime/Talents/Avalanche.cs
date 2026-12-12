using FellowshipSim.Core.Heroes.Rime.Abilities;

namespace FellowshipSim.Core.Heroes.Rime.Talents;

public partial class Avalanche : Talent
{
    public const double AnyExtraChance = Constants.MultiStrikeChanceToStrikeTwice + Constants.MultiStrikeChanceToStrikeTrice;
    public const double SecondExtraChance = Constants.MultiStrikeChanceToStrikeTrice / AnyExtraChance;
    public const double CometSpacingSeconds = 5.0 / 30.0;
    public const int CometsFromStrikingTwice = 1;
    public const int CometsFromStrikingTrice = 2;
    public static readonly ProcKey ProcKey = ProcKey.Of("avalanche");
    public static readonly ProcKey SecondProcKey = ProcKey.Of("avalanche_second");

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var comet = hero.GetAbility<IceComet>();
        if (comet == null) return;
        foreach (var source in hero.Abilities.OfType<IceComet>()) source.Struck += (ctx, target) =>
        {
            if (!ctx.Outcomes.RollProc(ProcKey, AnyExtraChance, ctx)) return;
            var extra = ctx.Outcomes.RollProc(SecondProcKey, SecondExtraChance, ctx) ? CometsFromStrikingTrice : CometsFromStrikingTwice;
            for (var i = 1; i <= extra; i++)
            {
                comet.FreeCast(ctx, target, source: this, countsAsCast: false, impactDelaySeconds: CometSpacingSeconds * i);
            }
        };
    }
}
