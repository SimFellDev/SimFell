using FellowshipSim.Core.Heroes.Elarion.Abilities;

namespace FellowshipSim.Core.Heroes.Elarion.Talents;

public partial class FocusedExpanse : Talent
{
    public const int BuffEffectId = 2271;
    public const double BuffSeconds = 15.0;
    public const int MaxCharges = 2;
    public static readonly ProcKey ProcKey = ProcKey.Of("focused_expanse");

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("Focused Expanse", BuffEffectId,
        t.Of<Tuning>().BuffSeconds, t.Of<Tuning>().MaxCharges) with { IsProc = true });

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var multishot = hero.GetAbility<Multishot>();
        if (multishot == null) return;
        multishot.EmpoweringBuffs.Add(new Multishot.EmpoweringBuff(now => hero.Auras.HasAura(Buff, now), now => hero.Auras.ConsumeStack(Buff, now)));
        multishot.DamageMultipliers.Add((_, empowered) => empowered ? Tuned.DamageBonus : 1.0);
        hero.OnCastCompleted += (ability, _, now) =>
        {
            if (ability is not FocusedShot || hero.SimContext is not { } ctx) return;
            if (ctx.Outcomes.RollProc(ProcKey, Tuned.ProcChance, ctx)) hero.Auras.Apply(Buff, now);
        };
    }
}
