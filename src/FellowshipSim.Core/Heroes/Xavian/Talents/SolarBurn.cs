using FellowshipSim.Core.Heroes.Xavian.Abilities;

namespace FellowshipSim.Core.Heroes.Xavian.Talents;

public partial class SolarBurn : Talent
{
    public const int DotEffectId = 2660;

    public static readonly AuraDef SelfReduction = AuraDef.Tuned(t => AuraDef.Internal("Sunburn: Reduced Damage", 0, 1,
        StatModifier.More(StatType.IncomingDamageMultiplier, t.Of<Tuning>().AtTargetInstantAoeTalentAddsDotDotOutgoingDamageMultiplier)));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var xavian = (Xavian)hero;
        var dot = new XavianDot(xavian, DotEffectId, "Sunburn", Tuned.AtTargetInstantAoeTalentAddsDotDotPeriod, Tuned.AtTargetInstantAoeTalentAddsDotDotDuration);
        hero.Register(dot.Debuff);
        xavian.EnemyAuraDependencies.Add(new(dot.Debuff, hero.Tunings.Aura(SelfReduction)));
        xavian.SolarBlades.MainTargetHit += (ctx, enemy, dealt) => dot.Apply(ctx, enemy, dealt * Tuned.AtTargetInstantAoeTalentAddsDotDotDamageScaler);
    }
}
