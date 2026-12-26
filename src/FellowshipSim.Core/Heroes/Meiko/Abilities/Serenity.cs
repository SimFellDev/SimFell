namespace FellowshipSim.Core.Heroes.Meiko.Abilities;

public partial class Serenity : MeikoAbility
{
    public static readonly AuraDef Stacks = AuraDef.Tuned(t => AuraDef.Internal("Serenity Stacks", 0, t.Of<Tuning>().HealMaxStacks));

    public event Action<SimulationContext, int>? Soothed;

    public event Action<SimulationContext, HealingDone>? Healed;

    public double CoefficientAt(int stacks) => Tuned.HealAgilityCoefficient * (1.0 + Tuned.HealHealMultiplierPerFinishingMove * stacks);

    public Serenity(Meiko owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown, scalesWithHaste: true);
        IgnoresGcd = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        var now = ctx.CurrentTime;
        var stacks = Owner.Auras.GetStacks(Stacks, now);
        Owner.Auras.Remove(Stacks, now);
        var healed = ctx.ApplyHeal(Owner, this, ctx.HeroMember, BaseHeal(ctx, CoefficientAt(stacks)), canCrit: true,
            Owner.CritChance(now) + CritChanceBonus, CritMultiplierAt(now), Tuned.HealSpread);
        Soothed?.Invoke(ctx, stacks);
        Healed?.Invoke(ctx, healed);
    }
}
