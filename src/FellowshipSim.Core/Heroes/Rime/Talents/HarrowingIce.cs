using FellowshipSim.Core.Heroes.Rime.Abilities;

namespace FellowshipSim.Core.Heroes.Rime.Talents;

public partial class HarrowingIce : Talent
{
    public const int EffectId = 2839;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("Harrowing Ice", EffectId,
        t.Of<Tuning>().CastedDebuffAoeDamageTalentStackingDamageBonusDuration,
        t.Of<Tuning>().CastedDebuffAoeDamageTalentStackingDamageBonusMaxStacks));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var burstingIce = hero.GetAbility<BurstingIce>();
        if (burstingIce == null) return;
        var flightOfTheNavir = hero.GetAbility<FlightOfTheNavir>();
        var maxStacks = hero.Tunings.Aura(Buff).MaxStacks;
        burstingIce.PulseDamageMultipliers.Add(ctx => 1.0 + Tuned.CastedDebuffAoeDamageTalentStackingDamageBonusDamageScalerPerStack * hero.Auras.GetStacks(Buff, ctx.CurrentTime));
        burstingIce.Pulsed += ctx =>
        {
            var now = ctx.CurrentTime;
            hero.Auras.Apply(Buff, now);
            if (hero.Auras.GetStacks(Buff, now) >= maxStacks)
            {
                hero.Auras.Remove(Buff, now);
                if (flightOfTheNavir != null) hero.ReduceCooldown(flightOfTheNavir, SimTime.FromSeconds(Tuned.CastedDebuffAoeDamageTalentStackingDamageBonusCooldownReductionToFlightOfNavirSeconds), now);
            }
        };
    }
}
