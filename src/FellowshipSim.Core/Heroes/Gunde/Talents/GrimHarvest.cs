using FellowshipSim.Core.Heroes.Gunde.Abilities;

namespace FellowshipSim.Core.Heroes.Gunde.Talents;

public partial class GrimHarvest : Talent
{
    public const int EffectId = 3206;
    public static readonly ProcKey ProcKey = ProcKey.Of("grim_harvest");

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(TalentName, EffectId,
        t.Of<Tuning>().TalentDuration) with { IsProc = true });

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var grimCarve = hero.GetAbility<GrimCarve>();
        if (grimCarve == null) return;
        grimCarve.CastCritChanceBonuses.Add(ctx =>
        {
            if (!hero.Auras.HasAura(Buff, ctx.CurrentTime)) return 0.0;
            hero.Auras.Remove(Buff, ctx.CurrentTime);
            return Tuned.AddedCritChance;
        });
        hero.OnCastCompleted += (ability, _, now) =>
        {
            if (ability is not (ReaversEdge or BloodArc or HeartSplitter or Rupture) || hero.SimContext is not { } ctx) return;
            if (!ctx.Outcomes.RollProc(ProcKey, Tuned.ProcChance, ctx)) return;
            hero.CooldownOf(grimCarve).ResetAll();
            hero.Auras.Apply(Buff, now);
        };
    }
}
