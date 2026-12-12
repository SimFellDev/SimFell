using FellowshipSim.Core.Heroes.Xavian;

namespace FellowshipSim.Core.Customization.Legendaries;

public partial class SolarGlare : Legendary
{
    public static readonly ProcKey ProcKey = ProcKey.Of("solar_glare");
    public const int DebuffEffectId = 2727;

    public static readonly AuraDef Debuff = AuraDef.Effect("Blinding Horizon", DebuffEffectId, Constants.DamageReductionDuration);

    public static readonly AuraDef SelfReduction = AuraDef.Internal("Blinding Horizon: Reduced Damage", 0, 1,
        StatModifier.More(StatType.IncomingDamageMultiplier, Constants.DamageReductionIncomingDamageMultiplier));

    public override void Bind(Hero hero)
    {
        if (hero is not Xavian xavian) return;
        var solarBlades = xavian.SolarBlades;
        xavian.EnemyAuraDependencies.Add(new(Debuff, SelfReduction));
        hero.OnCastResolving += cast =>
        {
            if (cast.Ability != solarBlades || hero.SimContext is not { } ctx) return;
            if (ctx.Outcomes.RollProc(ProcKey, Constants.GrievousCritChanceProcChance, ctx)) cast.CritChance += Constants.GrievousCritChanceCritChanceIncrease;
        };
        solarBlades.Struck += (ctx, struck) =>
        {
            for (var i = 0; i < struck.Count; i++) struck[i].Auras.Apply(Debuff, ctx.CurrentTime);
        };
    }
}
