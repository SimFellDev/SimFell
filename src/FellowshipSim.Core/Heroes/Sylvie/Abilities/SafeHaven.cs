namespace FellowshipSim.Core.Heroes.Sylvie.Abilities;

public partial class SafeHaven : SylvieAbility
{
    public const int BuffEffectId = 2269;

    public static readonly AuraDef Buff = AuraDef.Effect(AbilityName, BuffEffectId, AbilityDuration,
        modifiers: StatModifier.More(StatType.IncomingHealMultiplier, Constants.BuffIncomingHealMultiplier));

    public event Action<SimulationContext, PartyMember>? Covered;

    public event Action<SimulationContext>? Placed;

    public event Action<SimulationContext>? Ended;

    public SafeHaven(Sylvie owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        ManaCost = AbilityCost;
        SetCooldown(AbilityCooldown);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        PayMana(ctx);
        TriggerCooldown(ctx);
        var party = ctx.Party;
        for (int i = 0; i < party.Count; i++)
        {
            if (party[i].Health.IsDead) continue;
            Owner.ApplyMemberAura(party[i], Buff, ctx.CurrentTime);
            Covered?.Invoke(ctx, party[i]);
        }
        Placed?.Invoke(ctx);
        ctx.Schedule(SimTime.FromSeconds(AbilityDuration), c => Ended?.Invoke(c), AbilityName);
    }
}
