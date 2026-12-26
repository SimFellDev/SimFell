using FellowshipSim.Core.Heroes.Xavian;

namespace FellowshipSim.Core.Customization.Legendaries;

public partial class SolarGlare : Legendary
{
    public static readonly ProcKey ProcKey = ProcKey.Of("solar_glare");
    public const int DebuffEffectId = 2727;

    public static readonly AuraDef Debuff = AuraDef.Tuned(t => AuraDef.Effect("Blinding Horizon", DebuffEffectId, t.Of<Tuning>().DamageReductionDuration));

    public static readonly AuraDef SelfReduction = AuraDef.Tuned(t => AuraDef.Internal("Blinding Horizon: Reduced Damage", 0, 1,
        StatModifier.More(StatType.IncomingDamageMultiplier, t.Of<Tuning>().DamageReductionIncomingDamageMultiplier)));

    public override void Bind(Hero hero)
    {
        if (hero is not Xavian xavian) return;
        var solarBlades = xavian.SolarBlades;
        xavian.EnemyAuraDependencies.Add(new(Debuff, hero.Tunings.Aura(SelfReduction)));
        hero.OnCastResolving += cast =>
        {
            if (cast.Ability != solarBlades || hero.SimContext is not { } ctx) return;
            if (ctx.Outcomes.RollProc(ProcKey, Tuned.GrievousCritChanceProcChance, ctx)) cast.CritChance += Tuned.GrievousCritChanceCritChanceIncrease;
        };
        solarBlades.Struck += (ctx, struck) =>
        {
            for (var i = 0; i < struck.Count; i++) struck[i].Auras.Apply(Debuff, ctx.CurrentTime);
        };
    }
}
