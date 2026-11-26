using FellowshipSim.Core.Heroes.Meiko.Abilities;

namespace FellowshipSim.Core.Heroes.Meiko.Talents;

/// <summary>
/// Talent 96: "Each hit with Earthfist Barrage adds 1 stack to your Serenity ability. Serenity now prevents your Stone
/// Shield from losing health for 0.1 seconds per stack of Serenity consumed." The stacks count for Everlasting Spirit's
/// pulse. A Serenity of one stack or more puts effect 2449 on Meiko for stacks ×
/// <see cref="Serenity.Constants.InstantSelfDefensiveChargeDamageSoakBuffInvinsibilityDurationPerStack"/> s, and the stones
/// lose nothing while it is up (game data: Serenity's graph 1620 to 1924, the Stone Shield monitor 5025 to 5095). Combat
/// logs (7Zmfx9gq6HjvThzc fight 2): 42 applications of 1002449 from ability 1119.
/// </summary>
public partial class Earthwell : Talent
{
    public const int BuffEffectId = 2449;

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<EarthfistBarrage>() is not { } barrage) return;
        barrage.Punched += (ctx, _) => hero.Auras.Apply(Serenity.Stacks, ctx.CurrentTime);
        if (hero.GetAbility<Serenity>() is not { } serenity || hero.GetAbility<StoneShield>() is not { } stoneShield) return;
        serenity.Soothed += (ctx, stacks) =>
        {
            if (stacks < 1) return;
            var until = ctx.CurrentTime + SimTime.FromSeconds(stacks * Serenity.Constants.InstantSelfDefensiveChargeDamageSoakBuffInvinsibilityDurationPerStack);
            if (until > stoneShield.NoLossUntil) stoneShield.NoLossUntil = until;
        };
    }
}
