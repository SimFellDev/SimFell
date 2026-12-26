using FellowshipSim.Core.Heroes.Helena.Abilities;

namespace FellowshipSim.Core.Heroes.Helena.Talents;

public partial class TheBestDefense : Talent
{
    public const int BuffEffectId = 1231;
    public static readonly ProcKey ProcKey = ProcKey.Of("the_best_defense");

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(TalentName, BuffEffectId, t.Of<Tuning>().DamageCooldownResetDuration));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        hero.AddDefensiveProc(ProcKey, (ctx, _) =>
        {
            if (hero.GetAbility<ShieldThrow>() is { } shieldThrow) hero.CooldownOf(shieldThrow).ResetAll();
            hero.Auras.Apply(Buff, ctx.CurrentTime);
        });
        var ppm = new RealPpm(ProcKey, Tuned.DamageCooldownResetPPM, usesHaste: true);
        hero.OnDamageTaken += (taken, hit, ctx) =>
        {
            if (hero.FollowsLog || taken.Outcome != IncomingHitOutcome.Block || !ppm.Roll(hero, ctx, hit.Enemy)) return;
            if (hero.GetAbility<ShieldThrow>() is { } shieldThrow) hero.CooldownOf(shieldThrow).ResetAll();
            hero.Auras.Apply(Buff, ctx.CurrentTime);
        };
        hero.OnCastResolving += cast =>
        {
            if (cast.Ability is not ShieldThrow || !hero.Auras.HasAura(Buff, cast.Time)) return;
            hero.Auras.Remove(Buff, cast.Time);
            cast.DamageMultiplier *= Tuned.DamageCooldownResetDamageMultiplier;
        };
    }
}
