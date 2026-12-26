using FellowshipSim.Core.Heroes.Rime.Abilities;

namespace FellowshipSim.Core.Heroes.Rime.Talents;

public partial class FrostweaversWrath : Talent
{
    public const int EffectId = 2305;
    public const int MaxStacks = 2;
    public static readonly ProcKey ProcKey = ProcKey.Of("frostweavers_wrath");

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("Frostweaver's Wrath", EffectId, t.Of<Tuning>().BuffDuration, t.Of<Tuning>().MaxStacks) with { IsProc = true });

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        void Roll(ResourceDef resource, SimulationContext ctx)
        {
            if (resource == Rime.WinterOrbsResource && ctx.Outcomes.RollProc(ProcKey, Tuned.ProcChance, ctx)) hero.Auras.Apply(Buff, ctx.CurrentTime);
        }
        hero.OnResourceGained += (resource, _, _, ctx) => Roll(resource, ctx);
        hero.OnResourceRefunded += (resource, _, ctx) => Roll(resource, ctx);
        double UseOnImpact(SimulationContext ctx)
        {
            if (!hero.Auras.HasAura(Buff, ctx.CurrentTime)) return 0.0;
            hero.Auras.ConsumeStack(Buff, ctx.CurrentTime);
            return Tuned.TalentChanceOnOrbGainNextSpenderCritIncreaseBuffCritChance;
        }
        foreach (var comets in hero.Abilities.OfType<IceComet>()) comets.ImpactCritChanceBonuses.Add(UseOnImpact);
        var blast = hero.Abilities.FirstOrDefault(a => a.GetType() == typeof(GlacialBlast));
        if (blast != null)
        {
            blast.HitCritChanceBonuses.Add(ctx => hero.Auras.HasAura(Buff, ctx.CurrentTime) ? Tuned.TalentChanceOnOrbGainNextSpenderCritIncreaseBuffCritChance : 0.0);
            hero.OnDamageDealtBy(blast.DamageLogId, (in dmg) =>
            {
                if (hero.Auras.HasAura(Buff, dmg.Timestamp)) hero.Auras.ConsumeStack(Buff, dmg.Timestamp);
            });
        }
        var talons = hero.GetAbility<TalonStrike>();
        var talonFirstSpike = false;
        if (talons != null)
        {
            talons.HitCritChanceBonuses.Add(ctx => talonFirstSpike && hero.Auras.HasAura(Buff, ctx.CurrentTime) ? Tuned.TalentChanceOnOrbGainNextSpenderCritIncreaseBuffCritChance : 0.0);
            hero.OnDamageDealtBy(talons.DamageLogId, (in dmg) =>
            {
                if (!talonFirstSpike) return;
                talonFirstSpike = false;
                if (hero.Auras.HasAura(Buff, dmg.Timestamp)) hero.Auras.ConsumeStack(Buff, dmg.Timestamp);
            });
        }
        hero.OnCastResolving += cast =>
        {
            if (cast.Ability == talons)
            {
                talonFirstSpike = true;
                return;
            }
            if (cast.Ability is IceComet || cast.Ability == blast || cast.Ability is not GlacialBlast || !hero.Auras.HasAura(Buff, cast.Time)) return;
            hero.Auras.ConsumeStack(Buff, cast.Time);
            cast.CritChance += Tuned.TalentChanceOnOrbGainNextSpenderCritIncreaseBuffCritChance;
        };
    }
}
