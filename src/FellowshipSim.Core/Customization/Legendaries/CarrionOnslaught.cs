using FellowshipSim.Core.Heroes.Gunde;
using FellowshipSim.Core.Heroes.Gunde.Abilities;

namespace FellowshipSim.Core.Customization.Legendaries;

public class CarrionOnslaught : Legendary
{
    public const int PowerId = 0;
    public const int WrapsItemId = 5900;
    public const string EffectName = "Carrion Onslaught";
    public const int BuffEffectId = 3256;
    public const int FeathersEffectId = 3257;
    public const double EffectSeconds = 12.0;
    public const double DamageMultiplier = 1.2;
    public const double DamagePerStack = 0.02;
    public const int StacksPerFeather = 3;
    public const int FeathersPerTick = 10;
    public const double TickSeconds = 2.0;

    public static readonly AuraDef Buff = AuraDef.Effect(EffectName, BuffEffectId, EffectSeconds);

    public static readonly AuraDef Feathers = AuraDef.Effect(EffectName, FeathersEffectId, EffectSeconds, OwedInBlood.Constants.MaxStacks);

    public override int LegendaryPowerId => PowerId;
    public override string Name => EffectName;
    public override string HeroName => "Gunde";
    public override IReadOnlyList<int> ItemIds => [WrapsItemId];

    public override void Bind(Hero hero)
    {
        if (hero is not Gunde gunde || gunde.GetAbility<OwedInBlood>() is not { } owedInBlood || gunde.GetAbility<BloodArc>() is not { } bloodArc) return;
        int held = 0, consumed = 0;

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
            cast.DamageMultiplier *= DamageMultiplier + DamagePerStack * consumed;
        };
        hero.OnCastCompleted += (ability, _, _) =>
        {
            if (ability != bloodArc || consumed == 0 || hero.SimContext is not { } ctx) return;
            int feathers = (int)Math.Round((double)consumed / StacksPerFeather);
            consumed = 0;
            if (feathers == 0) return;
            hero.Auras.Apply(Feathers, ctx.CurrentTime, setStacks: Math.Min(feathers, OwedInBlood.Constants.MaxStacks));
            PeriodicEffect.Begin(ctx, EffectName, EffectSeconds, TickSeconds, tickOnStart: true, partialFinalTick: false,
                onTick: (c, _) =>
                {
                    int left = hero.Auras.GetStacks(Feathers, c.CurrentTime);
                    if (left == 0) return;
                    int lost = Math.Min(FeathersPerTick, left);
                    gunde.CollectFeathers(c, lost);
                    if (lost == left) hero.Auras.Remove(Feathers, c.CurrentTime);
                    else hero.Auras.Apply(Feathers, c.CurrentTime, setStacks: left - lost);
                },
                onEnd: (c, _) => hero.Auras.Remove(Feathers, c.CurrentTime));
        };
    }
}
