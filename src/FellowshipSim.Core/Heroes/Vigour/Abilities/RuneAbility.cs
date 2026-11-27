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

    private bool HasGrandDesignRunes => Vigour.RunesHeld + 1e-9 >= GrandDesignRunes;

    private bool GrandProliferationNow(SimTime now) => GrandProliferation && Vigour.Auras.HasAura(RunicProliferation.Buff, now);

    /// <summary>
    /// True when the cast now is a Grand Design: a held press (<see cref="Ability.Held"/>), or a cast of Grand Proliferation,
    /// with 2 runes.
    /// </summary>
    public bool GrandDesignNow(SimulationContext ctx) => (Held || GrandProliferationNow(ctx.CurrentTime)) && HasGrandDesignRunes;

    public override double RuneCostNow(SimulationContext ctx) => GrandDesignNow(ctx) ? GrandDesignRunes : SingleRunes;

    /// <summary>
    /// A tap is instant on one target ("Instantly heal target ally", ability 995); the held Grand Design has the cast time of
    /// the record (1.2 s, hasted); Grand Proliferation's Grand Design is instant (<c>GA_Vigor_SingleTargetChargedHot</c> L2632
    /// to 2705: the cast under Runic Proliferation commits at once; game-data-authority). Combat logs, the casts of the 26
    /// Vigour slices: outside Runic Proliferation, each instant cast has one target (519 Soulbrands, 929 Runes of Renewal,
    /// 311 Luminous Barriers), and the casts after a begincast mostly 4 (768, 566 and 587 of 815, 596 and 958); under it, every
    /// cast is instant.
    /// </summary>
    public override SimTime GetAdjustedCastTime(SimTime now = default)
    {
        if (!Held || GrandProliferationNow(now) || !HasGrandDesignRunes) return SimTime.Zero;
        return base.GetAdjustedCastTime(now);
    }

    /// <summary>
    /// The power of a cast now: under Runic Proliferation ×1.2; a Grand Design without it ×0.6 on any number of targets. Combat
    /// logs (1cAfr4DvZKzMqV76 fight 10 @ 25.355): Rune of Renewal on 4 members under Runic Proliferation heals 12,609, and a cast
    /// on one member before it 11,330, the ratio of 1.2 within the spread; at 1.472 on 4 members without it 3,005, 0.6 of a
    /// cast on one within the spread. Fc8v6yWxD14GQMnV fight 19: Luminous Barrier absorbs 6,759 a target on a tap, 4,103 a
    /// target on a held cast of 3 targets and 3,994 of 1, and 8,219 under Runic Proliferation.
    /// </summary>
    protected double Power(SimulationContext ctx, bool grandDesign)
    {
        bool proliferation = Vigour.Auras.HasAura(RunicProliferation.Buff, ctx.CurrentTime);
        LastCastPower = Vigour.TakeCastPower(ctx, this);
        double power = (proliferation ? RunicProliferation.RuneAbilityEnhancement : grandDesign ? GrandDesignPower : 1.0) * LastCastPower;
        foreach (var multiplier in PowerMultipliers) power *= multiplier(ctx);
        return power;
    }

    /// <summary>The <see cref="Vigour.CastPowers"/> the last cast took in <see cref="Power"/>.</summary>
    protected double LastCastPower { get; private set; } = 1.0;

    /// <summary>
    /// Spends the cast's runes: 2 for a Grand Design on any number of targets, else 1. Combat logs (D1fBhVPkwYKXWbpr fight 1,
    /// Fc8v6yWxD14GQMnV fight 19): the runes drop by 2 at each held Luminous Barrier and Soulbrand of 1 to 4 targets, and at
    /// each one of Grand Proliferation on 1 target.
    /// </summary>
    protected void PayRunes(SimulationContext ctx, bool grandDesign) => Vigour.SpendRunes(grandDesign ? GrandDesignRunes : SingleRunes, ctx);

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
