namespace FellowshipSim.Core.Heroes.Vigour.Abilities;

/// <summary>
/// A rune ability of Vigour's (Soulbrand, Rune of Renewal, Luminous Barrier): it spends a Radiant Rune, and Runic
/// Proliferation raises it by <see cref="RunicProliferation.RuneAbilityEnhancement"/>. "GRAND DESIGN: Hold down the ability
/// button until a cast bar is displayed to cast this ability on up to 4 targets at 60% power. Requires 2 Radiant Runes."
/// With Grand Proliferation the cast under Runic Proliferation is a Grand Design at 120% power whenever the hero has 2 runes.
/// </summary>
public abstract class RuneAbility : VigourAbility
{
    /// <summary>The Grand Design's targets: "up to 4 targets" (ability 995's tooltip).</summary>
    public const int GrandDesignTargets = 4;

    /// <summary>Tuning <c>ChargeUpMultiple.Cost</c> of abilities 994, 995 and 996: the runes of a Grand Design.</summary>
    public const int GrandDesignRunes = RuneOfRenewal.Constants.ChargeUpMultipleCost;

    /// <summary>Tuning <c>ChargeUpMultiple.DamageMultiplier</c> of abilities 994, 995 and 996: a Grand Design's power.</summary>
    public const double GrandDesignPower = RuneOfRenewal.Constants.ChargeUpMultipleDamageMultiplier;

    /// <summary>The runes of a cast of one target: tuning <c>ResourceFractionCost</c>.</summary>
    public const int SingleRunes = RuneOfRenewal.Constants.ResourceFractionCost;

    protected RuneAbility(Vigour owner, int id, string name, AbilityCategory category) : base(owner, id, name, category) { }

    /// <summary>Grand Proliferation: a cast under Runic Proliferation with 2 runes is a Grand Design of full power.</summary>
    public bool GrandProliferation { get; set; }

    /// <summary>Multipliers on the ability's heal, absorb or damage (Radiant Soul).</summary>
    public List<Func<SimulationContext, double>> PowerMultipliers { get; } = new();

    /// <summary>True when the cast now is a Grand Design of Grand Proliferation.</summary>
    public bool GrandDesignNow(SimulationContext ctx) =>
        GrandProliferation && Vigour.Auras.HasAura(RunicProliferation.Buff, ctx.CurrentTime) && Vigour.RunesHeld + 1e-9 >= GrandDesignRunes;

    public override double RuneCostNow(SimulationContext ctx) => GrandDesignNow(ctx) ? GrandDesignRunes : SingleRunes;

    /// <summary>
    /// Instant under Grand Proliferation's Grand Design (<c>GA_Vigor_SingleTargetChargedHot</c> L2632 to 2705: the cast under
    /// Runic Proliferation commits at once; game-data-authority). Combat logs (1cAfr4DvZKzMqV76 fight 10): the 56 Soulbrands,
    /// 38 Runes of Renewal and 32 Luminous Barriers the log casts instantly.
    /// </summary>
    public override SimTime GetAdjustedCastTime(SimTime now = default)
    {
        if (GrandProliferation && Vigour.Auras.HasAura(RunicProliferation.Buff, now) && Vigour.RunesHeld + 1e-9 >= GrandDesignRunes) return SimTime.Zero;
        return base.GetAdjustedCastTime(now);
    }

    /// <summary>
    /// The power of a cast now on <paramref name="targets"/> targets: under Runic Proliferation ×1.2; a Grand Design without it
    /// ×0.6. Combat logs (1cAfr4DvZKzMqV76 fight 10 @ 25.355): Rune of Renewal on 4 members under Runic Proliferation heals
    /// 12,609, and a cast on one member before it 11,330, the ratio of 1.2 within the spread; at 1.472 on 4 members without
    /// it 3,005, 0.6 of a cast on one within the spread.
    /// </summary>
    protected double Power(SimulationContext ctx, int targets)
    {
        bool proliferation = Vigour.Auras.HasAura(RunicProliferation.Buff, ctx.CurrentTime);
        LastCastPower = Vigour.TakeCastPower(ctx, this);
        double power = (proliferation ? RunicProliferation.RuneAbilityEnhancement : targets > 1 ? GrandDesignPower : 1.0) * LastCastPower;
        foreach (var multiplier in PowerMultipliers) power *= multiplier(ctx);
        return power;
    }

    /// <summary>The <see cref="Vigour.CastPowers"/> the last cast took in <see cref="Power"/>.</summary>
    protected double LastCastPower { get; private set; } = 1.0;

    /// <summary>Spends the cast's runes: 2 for a Grand Design of more than one target, else 1.</summary>
    protected void PayRunes(SimulationContext ctx, int targets) => Vigour.SpendRunes(targets > 1 ? GrandDesignRunes : SingleRunes, ctx);

    /// <summary>
    /// The members of a cast with a member target: in a sim, the cast's member, or up to <see cref="GrandDesignTargets"/>
    /// living members for a Grand Design; in an exact replay, the members the log's events of <paramref name="logId"/> name
    /// now (<see cref="IOutcomeSource.SelectMembers"/>), the cast's member when they name none.
    /// </summary>
    protected IReadOnlyList<PartyMember> CastMembers(SimulationContext ctx, int logId)
    {
        var picked = AreaMembers(ctx, GrandDesignNow(ctx) ? GrandDesignTargets : 0.0, logId);
        if (picked.Count > 0) return picked;
        var member = CastTargetMember(ctx);
        return member.Health.IsDead ? [] : [member];
    }
}
