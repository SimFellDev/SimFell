namespace FellowshipSim.Core.Heroes.Vigour.Abilities;

public abstract class RuneAbility : VigourAbility
{
    public const int GrandDesignTargets = 4;

    public const int GrandDesignRunes = RuneOfRenewal.Constants.ChargeUpMultipleCost;

    public const double GrandDesignPower = RuneOfRenewal.Constants.ChargeUpMultipleDamageMultiplier;

    public const int SingleRunes = RuneOfRenewal.Constants.ResourceFractionCost;

    protected RuneAbility(Vigour owner, int id, string name, AbilityCategory category) : base(owner, id, name, category) { }

    public bool GrandProliferation { get; set; }

    public List<Func<SimulationContext, double>> PowerMultipliers { get; } = new();

    private bool HasGrandDesignRunes => Vigour.RunesHeld + Tolerance.Comparison >= GrandDesignRunes;

    private bool GrandProliferationNow(SimTime now) => GrandProliferation && Vigour.Auras.HasAura(RunicProliferation.Buff, now);

    public bool GrandDesignNow(SimulationContext ctx) => (Held || GrandProliferationNow(ctx.CurrentTime)) && HasGrandDesignRunes;

    public override double RuneCostNow(SimulationContext ctx) => GrandDesignNow(ctx) ? GrandDesignRunes : SingleRunes;

    public override SimTime GetAdjustedCastTime(SimTime now = default)
    {
        if (!Held || GrandProliferationNow(now) || !HasGrandDesignRunes) return SimTime.Zero;
        return base.GetAdjustedCastTime(now);
    }

    protected double Power(SimulationContext ctx, bool grandDesign)
    {
        var proliferation = Vigour.Auras.HasAura(RunicProliferation.Buff, ctx.CurrentTime);
        LastCastPower = Vigour.TakeCastPower(ctx, this);
        var power = (proliferation ? RunicProliferation.RuneAbilityEnhancement : grandDesign ? GrandDesignPower : 1.0) * LastCastPower;
        foreach (var multiplier in PowerMultipliers) power *= multiplier(ctx);
        return power;
    }

    protected double LastCastPower { get; private set; } = 1.0;

    protected void PayRunes(SimulationContext ctx, bool grandDesign) => Vigour.SpendRunes(grandDesign ? GrandDesignRunes : SingleRunes, ctx);

    protected IReadOnlyList<PartyMember> CastMembers(SimulationContext ctx, int logId)
    {
        var picked = AreaMembers(ctx, GrandDesignNow(ctx) ? GrandDesignTargets : 0.0, logId);
        if (picked.Count > 0) return picked;
        var member = CastTargetMember(ctx);
        return member.Health.IsDead ? [] : [member];
    }
}
