namespace FellowshipSim.Core.Heroes.Sylvie.Abilities;

/// <summary>
/// Ability 1059: "Place a Safe Haven in target location. For the next 15 seconds, all allies standing within the radius have
/// 40% increased healing taken." 120 s, 117 Mana, radius 800. The buff is effect 2269 (IncomingHealMultiplier MultiplyCompound
/// 1.4) on each living member: the party stands in it. UNVERIFIED: the members inside the radius (combat logs: 1,135
/// applications of 1002269 for 233 casts in the 21 Sylvie slices, members leaving and coming back).
/// </summary>
public partial class SafeHaven : SylvieAbility
{
    public const int BuffEffectId = 2269;

    public static readonly AuraDef Buff = AuraDef.Effect(AbilityName, BuffEffectId, AbilityDuration,
        modifiers: StatModifier.More(StatType.IncomingHealMultiplier, Constants.BuffIncomingHealMultiplier));

    /// <summary>Raised with each member the haven covers as it is placed (Natural Protector, Dryad's Haven).</summary>
    public event Action<SimulationContext, PartyMember>? Covered;

    /// <summary>Raised as the haven is placed (Natural Protector).</summary>
    public event Action<SimulationContext>? Placed;

    /// <summary>Raised as the haven ends (Dryad's Haven).</summary>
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
