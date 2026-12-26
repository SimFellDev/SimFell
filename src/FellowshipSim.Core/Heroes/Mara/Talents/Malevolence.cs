using FellowshipSim.Core.Heroes.Mara.Abilities;

namespace FellowshipSim.Core.Heroes.Mara.Talents;

public partial class Malevolence : Talent
{
    public const int QueensFangEffectId = 2430;
    public const int ArachnidAssaultEffectId = 2431;

    public static readonly AuraDef QueensFangBuff = AuraDef.Tuned(t => AuraDef.Effect("Malevolence: Queen's Fang", QueensFangEffectId,
        t.Of<Tuning>().TalentDamageSpendersBuffOtherSpenderDuration, t.Of<Tuning>().TalentDamageSpendersBuffOtherSpenderMaxNumberOfStacks));
    public static readonly AuraDef ArachnidAssaultBuff = AuraDef.Tuned(t => AuraDef.Effect("Malevolence: Arachnid Assault", ArachnidAssaultEffectId,
        t.Of<Tuning>().TalentDamageSpendersBuffOtherSpenderDuration, t.Of<Tuning>().TalentDamageSpendersBuffOtherSpenderMaxNumberOfStacks));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (Tuned.TalentDamageSpendersBuffOtherSpenderMaxNumberOfStacks == 0) return;
        hero.OnCastResolving += cast =>
        {
            var own = cast.Ability switch { QueensFang => QueensFangBuff, ArachnidAssault => ArachnidAssaultBuff, _ => null };
            if (own == null || !hero.Auras.HasAura(own, cast.Time)) return;
            hero.Auras.ConsumeStack(own, cast.Time);
            cast.DamageMultiplier *= Tuned.TalentDamageSpendersBuffOtherSpenderDamageScaler;
        };
        hero.OnCastCompleted += (ability, _, now) =>
        {
            if (ability is QueensFang) hero.Auras.Apply(ArachnidAssaultBuff, now);
            else if (ability is ArachnidAssault) hero.Auras.Apply(QueensFangBuff, now);
        };
    }
}
