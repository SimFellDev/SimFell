using FellowshipSim.Core.Heroes.Rime.Abilities;

namespace FellowshipSim.Core.Heroes.Rime.Talents;

public partial class IcyFlow : Talent
{
    public const int EffectId = 2308;
    public const int MaxStacks = 2;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("Icy Flow", EffectId,
        t.Of<Tuning>().InstantSingleDamageTalentReducesCastTimeOnOrbSpenderBuffDuration, t.Of<Tuning>().MaxStacks));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        hero.OnCastCompleted += (ability, _, now) =>
        {
            if (ability is ColdSnap) hero.Auras.Apply(Buff, now);
        };
        hero.OnCastResolving += cast =>
        {
            if (cast.Ability is not (GlacialBlast or IceComet) || cast.Source is Avalanche || !hero.Auras.HasAura(Buff, cast.Time)) return;
            hero.Auras.ConsumeStack(Buff, cast.Time);
            cast.CritChance += Tuned.InstantSingleDamageTalentReducesCastTimeOnOrbSpenderAddedCritChance;
            if (cast.Ability is IceComet) cast.DelayReductionSeconds += Tuned.InstantSingleDamageTalentReducesCastTimeOnOrbSpenderOnTargetPulsatingAoeInitialDelayReductionInSeconds;
        };
        hero.GetAbility<GlacialBlast>()?.CastHasteBonuses.Add(now => hero.Auras.HasAura(Buff, now) ? Tuned.InstantSingleDamageTalentReducesCastTimeOnOrbSpenderAddedHasteWhileCastingOrbSpender : 0.0);
        hero.OnCastStarted += (ability, _, now) =>
        {
            if (ability is GlacialBlast && hero.Auras.HasAura(Buff, now)) hero.Auras.Apply(CastingHaste, now);
        };
        hero.OnCastCompleted += (ability, _, now) =>
        {
            if (ability is GlacialBlast) hero.Auras.Remove(CastingHaste, now);
        };
        hero.OnCastCancelled += (ability, _, now) =>
        {
            if (ability is GlacialBlast) hero.Auras.Remove(CastingHaste, now);
        };
    }

    public static readonly AuraDef CastingHaste = AuraDef.Tuned(t => AuraDef.Internal("Icy Flow (casting)", 0, 1,
        StatModifier.Add(StatType.Haste, t.Of<Tuning>().InstantSingleDamageTalentReducesCastTimeOnOrbSpenderAddedHasteWhileCastingOrbSpender)));
}
