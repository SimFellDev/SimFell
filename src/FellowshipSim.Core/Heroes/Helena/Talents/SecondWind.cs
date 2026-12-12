namespace FellowshipSim.Core.Heroes.Helena.Talents;

public partial class SecondWind : Talent
{
    public const int BuffEffectId = 1215;
    public static readonly ProcKey ProcKey = ProcKey.Of("second_wind");

    public const double MaxHealthShare = 0.3;

    public static readonly AuraDef Buff = AuraDef.Effect(TalentName, BuffEffectId, Constants.ToughnessBuffDuration,
        modifiers: StatModifier.More(StatType.PrimaryAttributeMultiplier, Constants.ToughnessBuffStrengthMultiplier));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        hero.AddDefensiveProc(ProcKey, (ctx, _) => hero.Auras.Apply(Buff, ctx.CurrentTime));
        if (hero is not Helena helena) return;
        var reduced = 0.0;
        hero.FightBegun += _ => reduced = 0.0;
        helena.ToughnessReduced += (amount, ctx) =>
        {
            if (hero.FollowsLog) return;
            reduced += amount;
            var threshold = MaxHealthShare * ctx.HeroMember.Health.Max;
            if (threshold <= 0 || reduced < threshold) return;
            reduced -= threshold;
            hero.Auras.Apply(Buff, ctx.CurrentTime);
        };
    }
}
