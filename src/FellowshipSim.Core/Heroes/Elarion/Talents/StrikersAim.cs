using FellowshipSim.Core.Heroes.Elarion.Abilities;

namespace FellowshipSim.Core.Heroes.Elarion.Talents;

public partial class StrikersAim : Talent
{
    public const int BuffEffectId = 3179;
    public const int MaxStacks = 8;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("Striker's Aim", BuffEffectId,
        t.Of<Tuning>().NoBounceBuffBuffDuration, t.Of<Tuning>().MaxStacks,
        StatModifier.Add(StatType.Expertise, t.Of<Tuning>().NoBounceBuffExpertiseAdded)));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<HighwindArrow>() is not { } highwind) return;
        highwind.RicochetsMissed += (ctx, missed) =>
        {
            var stacks = Math.Min(Tuned.MaxStacks, missed);
            if (stacks <= hero.Auras.GetStacks(Buff, ctx.CurrentTime)) return;
            hero.Auras.Apply(Buff, ctx.CurrentTime, setStacks: stacks);
            Decay(ctx, hero.Auras.Get(Buff, ctx.CurrentTime)!);
        };

        void Decay(SimulationContext ctx, Aura aura)
        {
            var at = aura.ExpiresAt;
            ctx.ScheduleAt(at - SimTime.FromSeconds(AuraContainer.ExpiryLagSeconds), c =>
            {
                var held = hero.Auras.Get(Buff, c.CurrentTime);
                if (held != aura || held.ExpiresAt != at || held.Stacks <= 1) return;
                hero.Auras.Apply(Buff, c.CurrentTime, setStacks: held.Stacks - 1);
                Decay(c, held);
            }, TalentName);
        }
    }
}
