namespace FellowshipSim.Core.Heroes.Vigour.Abilities;

/// <summary>
/// Ability 110: "Place a Circle of Light on the ground, instantly healing all allies within its radius for (1146.6% of
/// Intellect)." Instant, cooldown 15 s, 118 Mana. The members in the circle are an area heal (<see cref="Ability.HealArea"/>)
/// of <see cref="MembersHealed"/>.
/// </summary>
public partial class CircleOfLight : VigourAbility
{
    /// <summary>
    /// The mean count of members a cast heals at once. Combat logs: 3.182 over the 1,415 casts of the 24 Vigour slices of the
    /// patch, in the cast's server frame; 3.225 in 1cAfr4DvZKzMqV76 fight 10 and 2.473 in D1fBhVPkwYKXWbpr fight 1
    /// (<c>data/research/tank-healer/wp15-vigour/members.txt</c>).
    /// </summary>
    public const double MembersHealed = 3.182;

    /// <summary>Raised as a cast resolves, with the members healed (Ceremony of Light, Enduring Light).</summary>
    public event Action<SimulationContext, IReadOnlyList<PartyMember>>? Placed;

    /// <summary>Raised for each heal of a cast's pulse, with the heal and its member (Enduring Light).</summary>
    public event Action<SimulationContext, HealingDone, PartyMember>? Healed;

    /// <summary>
    /// An aura of the hero's whose stack makes a cast free and multiplies its heal by <see cref="EmpoweredHealMultiplier"/>;
    /// the cast spends the stack (Divine Light).
    /// </summary>
    public AuraDef? Empowerment { get; set; }

    /// <summary>The heal multiplier of a cast that spends a stack of <see cref="Empowerment"/>.</summary>
    public double EmpoweredHealMultiplier { get; set; } = 1.0;

    private bool Empowered(SimTime now) => Empowerment != null && Vigour.Auras.HasAura(Empowerment, now);

    public CircleOfLight(Vigour owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        // The record's cooldownDurationScalesOff lists Haste: the cooldown is divided by Haste as it starts (GE_Shared_Cooldown_HasteScale).
        SetCooldown(AbilityCooldown, scalesWithHaste: true);
        ManaCost = AbilityCost;
    }

    /// <summary>Half the Mana under Avatar of Light (<c>HealCostMultiplier</c> 0.5 of ability 1000), none when free.</summary>
    public override double ManaCostNow(SimulationContext ctx) =>
        Empowered(ctx.CurrentTime) ? 0.0 : Vigour.Auras.HasAura(AvatarOfLight.Buff, ctx.CurrentTime) ? ManaCost * AvatarOfLight.Constants.HealCostMultiplier : ManaCost;

    /// <summary>No cooldown under Avatar of Light.</summary>
    protected override bool CanCast(SimulationContext ctx, bool explain, out string? reason)
    {
        if (Vigour.Auras.HasAura(AvatarOfLight.Buff, ctx.CurrentTime) && Vigour.ManaHeld >= ManaCostNow(ctx))
        {
            reason = null;
            return true;
        }
        return base.CanCast(ctx, explain, out reason);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        if (!Vigour.Auras.HasAura(AvatarOfLight.Buff, ctx.CurrentTime)) TriggerCooldown(ctx);
        PayMana(ctx);
        double multiplier = 1.0;
        if (Empowered(ctx.CurrentTime))
        {
            Vigour.Auras.ConsumeStack(Empowerment!, ctx.CurrentTime);
            multiplier = EmpoweredHealMultiplier;
        }
        var members = Pulse(ctx, Constants.HealIntellectCoefficient * multiplier, MembersHealed);
        Placed?.Invoke(ctx, members);
    }

    /// <summary>One pulse of the circle: a heal of <paramref name="coefficient"/> on the members drawn.</summary>
    public IReadOnlyList<PartyMember> Pulse(SimulationContext ctx, double coefficient, double members)
    {
        var healed = AreaMembers(ctx, members);
        for (int i = 0; i < healed.Count; i++)
        {
            var done = Heal(ctx, healed[i], coefficient);
            Healed?.Invoke(ctx, done, healed[i]);
        }
        return healed;
    }
}
