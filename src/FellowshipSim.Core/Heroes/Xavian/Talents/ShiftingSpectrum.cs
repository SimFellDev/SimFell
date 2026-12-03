namespace FellowshipSim.Core.Heroes.Xavian.Talents;

public partial class ShiftingSpectrum : Talent
{
    public static readonly AuraDef Buff = AuraDef.Effect(TalentName, 2653,
        modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, Constants.IncomingDamageMultiplier));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        hero.SituationalAuras.Add(Buff);
        void Follow(SimulationContext ctx)
        {
            if (hero.FollowsLog) return;
            var now = ctx.CurrentTime;
            bool low = ctx.HeroMember.Health is { IsDead: false, Max: > 0 } health && health.Current / health.Max <= Constants.HealthThreshold;
            if (low == hero.Auras.HasAura(Buff, now)) return;
            if (low) hero.Auras.Apply(Buff, now);
            else hero.Auras.Remove(Buff, now);
        }
        hero.FightBegun += Follow;
        hero.OnHealthChanged += (_, ctx) => Follow(ctx);
    }
}
