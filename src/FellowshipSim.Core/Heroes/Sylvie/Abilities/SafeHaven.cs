namespace FellowshipSim.Core.Heroes.Sylvie.Abilities;

public partial class SafeHaven : SylvieAbility
{
    public const int BuffEffectId = 2269;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(AbilityName, BuffEffectId, t.Of<Tuning>().AbilityDuration,
        modifiers: StatModifier.More(StatType.IncomingHealMultiplier, t.Of<Tuning>().BuffIncomingHealMultiplier)));

    public event Action<SimulationContext, PartyMember>? Covered;

    public event Action<SimulationContext>? Placed;

    public event Action<SimulationContext>? Ended;

    public SafeHaven(Sylvie owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        ManaCost = Tunings.Of<Tuning>().AbilityCost;
        SetCooldown(AbilityCooldown);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        PayMana(ctx);
        TriggerCooldown(ctx);
        var party = ctx.Party;
        for (var i = 0; i < party.Count; i++)
        {
            if (party[i].Health.IsDead) continue;
            Owner.ApplyMemberAura(party[i], Buff, ctx.CurrentTime);
            Covered?.Invoke(ctx, party[i]);
        }
        Placed?.Invoke(ctx);
        ctx.Schedule(SimTime.FromSeconds(Tuned.AbilityDuration), c => Ended?.Invoke(c), AbilityName);
    }
}
