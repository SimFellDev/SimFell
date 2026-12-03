namespace FellowshipSim.Core.Customization.Sigils;

public partial class SeizedOpportunity : Sigil
{
    public const int CounterEffectId = 2111;
    public const int CritsNeeded = 20;
    public const int BuffEffectId = 2110;
    public const double DurationSeconds = 12.0;

    public static readonly AuraDef Counter = AuraDef.Effect("Seized Opportunity", CounterEffectId, maxStacks: CritsNeeded) with { KeepsOnDeath = true };

    public override int Id => SigilId;
    public override string Name => SigilName;

    public override void Bind(Hero hero)
    {
        var buff = hero.Register(AuraDef.Effect("Seized Opportunity", BuffEffectId, DurationSeconds,
            modifiers: StatModifier.Add(StatType.CritRating, ForRank(Constants.BuffAdditionalCritRatingByRank))) with { KeepsOnDeath = true });
        void Crit(SimTime now)
        {
            if (hero.Auras.HasAura(buff, now)) return;
            var stacks = hero.Auras.Apply(Counter, now).Stacks;
            if (stacks >= Counter.MaxStacks)
            {
                hero.Auras.Remove(Counter, now);
                hero.Auras.Apply(buff, now);
            }
        }
        hero.OnDamageDealt += (in dmg) =>
        {
            if (dmg.IsCrit) Crit(dmg.Timestamp);
        };
        hero.OnHealingDone += (done, _, _, ctx) =>
        {
            if (done.IsCrit) Crit(ctx.CurrentTime);
        };
    }
}
