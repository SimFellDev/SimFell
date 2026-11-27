using FellowshipSim.Core.Heroes.Meiko.Abilities;

namespace FellowshipSim.Core.Heroes.Meiko.Talents;

/// <summary>
/// Talent 626: "When your Lashing Stormkick consumes a Stormfall, it adds 1 stack to your Serenity ability per target hit,
/// up to a maximum of 5 stacks per Lashing Stormkick" (Meiko.HighDamageCleave.Talent.InstantSelfDefensive.MaxStacks 5).
/// Each kick adds its stacks, Perfect Storm's extra kick (2310) too. Combat logs (7Zmfx9gq6HjvThzc fight 2,
/// GXFz3pZ94aQr2chV fight 3, Hzc78X3TFPvMVnhb fight 3): Serenity's stacks at a cast, from Earthwell's 2449 at 0.1 s a
/// stack, are the auto attacks + 5 a kick of 1106 or 2310 + 1 an Earthfist Barrage hit (+ 25 of Warden of the Temple) at
/// 79 of 96 casts under 50 stacks.
/// </summary>
public partial class WhippingApex : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<LashingStormkick>() is not { } lashing) return;
        lashing.KickLanded += (ctx, struck, stormfall) =>
        {
            int stacks = Math.Min(struck, Constants.InstantSelfDefensiveMaxStacks);
            if (stormfall && stacks > 0) hero.Auras.Apply(Serenity.Stacks, ctx.CurrentTime, stacks);
        };
    }
}
