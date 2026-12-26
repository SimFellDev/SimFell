using FellowshipSim.Core.Heroes.Helena.Abilities;

namespace FellowshipSim.Core.Heroes.Helena.Talents;

public partial class Aftershock : Talent
{
    public const int DebuffEffectId = 2428;
    public const double DebuffSeconds = 5.0;
    public const double DamageTaken = 1.2;

    public static readonly AuraDef Debuff = AuraDef.Tuned(t => AuraDef.Effect(TalentName, DebuffEffectId, t.Of<Tuning>().DebuffSeconds));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<Shockwave>() is not { } shockwave) return;
        shockwave.Struck += (ctx, enemy) => enemy.Auras.Apply(Debuff, ctx.CurrentTime);
        hero.TargetDamageMultipliers.Add((target, now) => target.Auras.HasAura(Debuff, now) ? Tuned.DamageTaken : 1.0);
    }
}
