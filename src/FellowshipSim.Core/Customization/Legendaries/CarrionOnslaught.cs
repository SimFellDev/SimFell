using FellowshipSim.Core.Heroes.Gunde;
using FellowshipSim.Core.Heroes.Gunde.Abilities;

namespace FellowshipSim.Core.Customization.Legendaries;

public partial class CarrionOnslaught : Legendary
{
    public const string EffectName = "Carrion Onslaught";
    public const int BuffEffectId = 3256;
    public const int FeathersEffectId = 3257;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(EffectName, BuffEffectId,
        t.Of<Tuning>().DotTransferTalentInstantAoeWithBuffDamageAndOrbsDuration));

    public static readonly AuraDef Feathers = AuraDef.Tuned(t => AuraDef.Effect(EffectName, FeathersEffectId,
        maxStacks: t.Of<Tuning>().InstantAoeWithBuffDamageAndOrbsNewMaxStackLimit));

    private int FeathersFor(int stacksConsumed) =>
        Math.Min(Tuned.InstantAoeWithBuffDamageAndOrbsNewMaxStackLimit,
            Math.Max(1, (int)Math.Round((double)stacksConsumed / Tuned.DotTransferTalentInstantAoeWithBuffDamageAndOrbsStacksPerOrb)));

    public override void Bind(Hero hero)
    {
        if (hero is not Gunde gunde || gunde.GetAbility<OwedInBlood>() is not { } owedInBlood || gunde.GetAbility<BloodArc>() is not { } bloodArc) return;
        owedInBlood.RaiseMaxStacks(Tuned.InstantAoeWithBuffDamageAndOrbsNewMaxStackLimit);
        var held = 0;
        var consumed = 0;
        PeriodicEffect? dropping = null;
        SimulationContext? fight = null;

        owedInBlood.Spent += (ctx, _, stacks) =>
        {
            held = stacks;
            hero.Auras.Apply(Buff, ctx.CurrentTime);
        };
        hero.OnCastResolving += cast =>
        {
            if (cast.Ability != bloodArc || !hero.Auras.HasAura(Buff, cast.Time)) return;
            consumed = held;
            hero.Auras.Remove(Buff, cast.Time);
            cast.DamageMultiplier *= Tuned.DotTransferTalentInstantAoeWithBuffDamageAndOrbsDamageMultiplier
                + Tuned.DotTransferTalentInstantAoeWithBuffDamageAndOrbsAdditionalDamagePerStack * consumed;
        };
        hero.OnCastCompleted += (ability, _, _) =>
        {
            if (Tuned.DotTransferTalentInstantAoeWithBuffDamageAndOrbsOrbsPerPeriod == 0) return;
            if (ability != bloodArc || consumed == 0 || hero.SimContext is not { } ctx) return;
            var feathers = FeathersFor(consumed);
            consumed = 0;
            if (fight == ctx) dropping?.Stop(ctx);
            fight = ctx;
            hero.Auras.Apply(Feathers, ctx.CurrentTime, setStacks: feathers);
            var dropsAfterFirst = (feathers - 1) / Tuned.DotTransferTalentInstantAoeWithBuffDamageAndOrbsOrbsPerPeriod;
            dropping = PeriodicEffect.Begin(ctx, EffectName, dropsAfterFirst * Tuned.DotTransferTalentInstantAoeWithBuffDamageAndOrbsPeriod,
                Tuned.DotTransferTalentInstantAoeWithBuffDamageAndOrbsPeriod, tickOnStart: true, partialFinalTick: false,
                onTick: (c, _) =>
                {
                    var left = hero.Auras.GetStacks(Feathers, c.CurrentTime);
                    if (left == 0) return;
                    var lost = Math.Min(Tuned.DotTransferTalentInstantAoeWithBuffDamageAndOrbsOrbsPerPeriod, left);
                    gunde.CollectFeathers(c, lost);
                    hero.Auras.ConsumeStack(Feathers, c.CurrentTime, lost);
                },
                onEnd: (c, _) => hero.Auras.Remove(Feathers, c.CurrentTime));
        };
    }
}
