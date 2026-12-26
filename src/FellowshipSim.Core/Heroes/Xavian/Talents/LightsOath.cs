using FellowshipSim.Core.Heroes.Xavian.Abilities;

namespace FellowshipSim.Core.Heroes.Xavian.Talents;

public partial class LightsOath : Talent
{
    public const int BuffEffectId = 2655;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(TalentName, BuffEffectId,
        t.Of<Tuning>().ProcDuration, t.Of<Tuning>().ProcStackCap));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var xavian = (Xavian)hero;
        xavian.GetAbility<Omnistrike>()!.Struck += ctx => hero.Auras.Apply(Buff, ctx.CurrentTime);
        xavian.SolarBlades.Struck += (ctx, _) => hero.Auras.Apply(Buff, ctx.CurrentTime);
        xavian.ShiningHalo.CastDamageMultipliers.Add(ctx => hero.Auras.GetStacks(Buff, ctx.CurrentTime) >= Tuned.TalentCost ? Tuned.DamageScaler : 1.0);
        xavian.ShiningHalo.Placed += ctx =>
        {
            if (hero.Auras.GetStacks(Buff, ctx.CurrentTime) >= Tuned.TalentCost) hero.Auras.Remove(Buff, ctx.CurrentTime);
        };
    }
}
