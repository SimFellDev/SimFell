namespace FellowshipSim.Core.Heroes.Vigour.Abilities;

public partial class CircleOfLight : VigourAbility
{
    public const double MembersHealed = 3.182;

    public event Action<SimulationContext, IReadOnlyList<PartyMember>>? Placed;

    public event Action<SimulationContext, HealingDone, PartyMember>? Healed;

    public AuraDef? Empowerment { get; set; }

    public double EmpoweredHealMultiplier { get; set; } = 1.0;

    private bool Empowered(SimTime now) => Empowerment != null && Vigour.Auras.HasAura(Empowerment, now);

    public CircleOfLight(Vigour owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown, scalesWithHaste: true);
        ManaCost = Tunings.Of<Tuning>().AbilityCost;
    }

    public override double ManaCostNow(SimulationContext ctx) =>
        Empowered(ctx.CurrentTime) ? 0.0 : Vigour.Auras.HasAura(AvatarOfLight.Buff, ctx.CurrentTime) ? ManaCost * Vigour.AvatarOfLight.Tuned.HealCostMultiplier : ManaCost;

    protected override bool CanCast(SimulationContext ctx, bool explain, out CastRefusal refusal)
    {
        if (Vigour.Auras.HasAura(AvatarOfLight.Buff, ctx.CurrentTime) && Vigour.ManaHeld >= ManaCostNow(ctx))
        {
            refusal = default;
            return true;
        }
        return base.CanCast(ctx, explain, out refusal);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        if (!Vigour.Auras.HasAura(AvatarOfLight.Buff, ctx.CurrentTime)) TriggerCooldown(ctx);
        PayMana(ctx);
        var multiplier = 1.0;
        if (Empowered(ctx.CurrentTime))
        {
            Vigour.Auras.ConsumeStack(Empowerment!, ctx.CurrentTime);
            multiplier = EmpoweredHealMultiplier;
        }
        var members = Pulse(ctx, Tuned.HealIntellectCoefficient * multiplier, Tuned.MembersHealed);
        Placed?.Invoke(ctx, members);
    }

    public IReadOnlyList<PartyMember> Pulse(SimulationContext ctx, double coefficient, double members)
    {
        var healed = AreaMembers(ctx, members);
        for (var i = 0; i < healed.Count; i++)
        {
            var done = Heal(ctx, healed[i], coefficient);
            Healed?.Invoke(ctx, done, healed[i]);
        }
        return healed;
    }
}
