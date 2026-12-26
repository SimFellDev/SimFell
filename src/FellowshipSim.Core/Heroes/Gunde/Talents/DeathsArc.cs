using FellowshipSim.Core.Heroes.Gunde.Abilities;

namespace FellowshipSim.Core.Heroes.Gunde.Talents;

public partial class DeathsArc : Talent
{
    public const int EffectId = 3208;
    public static readonly ProcKey ProcKey = ProcKey.Of("deaths_arc");

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(TalentName, EffectId,
        t.Of<Tuning>().EmpoweredDuration) with { IsProc = true });

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var bloodArc = hero.GetAbility<BloodArc>();
        if (bloodArc == null) return;
        hero.OnCastResolving += cast =>
        {
            if (cast.Ability != bloodArc || !hero.Auras.HasAura(Buff, cast.Time)) return;
            hero.Auras.Remove(Buff, cast.Time);
            cast.CritChance += Tuned.InstantAoeWithBuffTalentEmpoweredAddedCriticalStrikeChance;
        };
        bloodArc.Arced += (ctx, _) =>
        {
            if (!ctx.Outcomes.RollProc(ProcKey, Tuned.Chance, ctx)) return;
            hero.CooldownOf(bloodArc).ResetAll();
            hero.Auras.Apply(Buff, ctx.CurrentTime);
        };
    }
}
