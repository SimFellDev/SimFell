namespace FellowshipSim.Core.Heroes.Xavian.Talents;

public partial class HallowedShield : Talent
{
    public const int BuffEffectId = 2649;
    public static readonly ProcKey ProcKey = ProcKey.Of("hallowed_shield_parry");

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(TalentName, BuffEffectId,
        t.Of<Tuning>().ParryBoostDuration, t.Of<Tuning>().ParryBoostStackCap));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var shield = ((Xavian)hero).SolarShield;
        hero.AddDefensiveProc(ProcKey, (ctx, _) => hero.Auras.Apply(Buff, ctx.CurrentTime));
        ((Xavian)hero).Parried += (ctx, _) => hero.Auras.Apply(Buff, ctx.CurrentTime);
        shield.AbsorbMultipliers.Add(ctx => 1.0 + Tuned.SingleTargetAbsorbTalentParryBoostExtraAbsorbPerStack * hero.Auras.GetStacks(Buff, ctx.CurrentTime));
        shield.AddedShares.Add(ctx => Tuned.SingleTargetAbsorbTalentParryBoostExtraAbsorbPerStack * hero.Auras.GetStacks(Buff, ctx.CurrentTime));
        shield.Shielded += (ctx, _) => hero.Auras.Remove(Buff, ctx.CurrentTime);
    }
}
