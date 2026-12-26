using FellowshipSim.Core.Heroes.Meiko.Abilities;

namespace FellowshipSim.Core.Heroes.Meiko.Talents;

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
        var soothing = hero.Tunings.Of<Serenity.Tuning>();
        serenity.Soothed += (ctx, stacks) =>
        {
            if (stacks < 1) return;
            var until = ctx.CurrentTime + SimTime.FromSeconds(stacks * soothing.InstantSelfDefensiveChargeDamageSoakBuffInvinsibilityDurationPerStack);
            if (until > stoneShield.NoLossUntil) stoneShield.NoLossUntil = until;
        };
    }
}
