using FellowshipSim.Core.Heroes.Helena.Abilities;

namespace FellowshipSim.Core.Heroes.Helena.Talents;

/// <summary>
/// Talent 207: "Each time you Block an attack with your shield, you have a chance to reset the cooldown of Shield Throw and
/// cause your next Shield Throw within 12 seconds to deal 20% increased damage. (2.0 PPM)" The buff is effect 1231. A block
/// is a defensive proc: a replay fires it at each gain of the buff in the log.
/// </summary>
public partial class TheBestDefense : Talent
{
    public const int BuffEffectId = 1231;
    public const string ProcKey = "the_best_defense";

    public static readonly AuraDef Buff = AuraDef.Effect(TalentName, BuffEffectId, Constants.DamageCooldownResetDuration);

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        hero.AddDefensiveProc(ProcKey, (ctx, _) =>
        {
            if (hero.GetAbility<ShieldThrow>() is { } shieldThrow) hero.CooldownOf(shieldThrow).ResetAll();
            hero.Auras.Apply(Buff, ctx.CurrentTime);
        });
        // A sim's trigger: each block rolls the 2.0 PPM, scaled by Haste (RollProcPerMinute with ScaleWithHaste true, the
        // talent's ubergraph @229). A replay fires it at the log's buff.
        var ppm = new RealPpm(ProcKey, Constants.DamageCooldownResetPPM, usesHaste: true);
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
            cast.DamageMultiplier *= Constants.DamageCooldownResetDamageMultiplier;
        };
    }
}
