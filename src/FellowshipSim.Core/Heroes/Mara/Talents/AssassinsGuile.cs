using FellowshipSim.Core.Heroes.Mara.Abilities;

namespace FellowshipSim.Core.Heroes.Mara.Talents;

public partial class AssassinsGuile : Talent
{
    public const int EffectId = 2245;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(TalentName, EffectId, t.Of<Tuning>().SpenderIncreasedDamageDuration) with { KeepsOnDeath = true });

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var mara = (Mara)hero;
        mara.AttackedFromStealth += (ctx, _) => hero.Auras.Apply(Buff, ctx.CurrentTime);
        hero.OnCastResolving += cast =>
        {
            if (cast.Ability is QueensFang or ArachnidAssault && hero.Auras.HasAura(Buff, cast.Time)) cast.DamageMultiplier *= Tuned.StealthTalentSpenderIncreasedDamageDamageMultiplier;
        };
    }
}
