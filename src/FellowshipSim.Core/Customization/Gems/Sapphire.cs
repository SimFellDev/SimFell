namespace FellowshipSim.Core.Customization.Gems;

public class Sapphire : Gem
{
    public const int AncestralSurgeEffectId = 1919;
    public const int AncestralSurgeIIEffectId = 1920;

    /// <summary>
    /// Resonating Soul's effect <c>GE_GemBonus_IncomingHealMultiplierForMissingHealth_IncHealBuff</c>: effect 1929, IncomingDamageMultiplier
    /// MultiplyCompound, its value set at runtime (the export's record has no magnitude). Despite the name it changes the damage the
    /// hero takes alone (combat logs: kYCNMwGW6cRKngr2 fight 2 and 1p7AXmHfwV9CYMxR fight 30, 61 hits; WP03).
    /// </summary>
    public const int ResonatingSoulEffectId = 1929;

    /// <summary>
    /// Resonating Soul's reduction for each step of missing health, node 3 (rank I). <c>CT_GemConstants</c> row
    /// <c>GemBonus.IncomingHealMultiplierForMissingHealth.MultiplierPerMissingHealthPercentage.Small</c>, a point of missing health.
    /// </summary>
    public const double ResonatingSoulSmallPerPercent = 0.001;

    /// <summary>The same for node 8 (rank II): row <c>...MultiplierPerMissingHealthPercentage.Medium</c>.</summary>
    public const double ResonatingSoulMediumPerPercent = 0.003;

    /// <summary>Resonating Soul's step of missing health, in points ("For every 10% Health you are missing"; node value HealthInterval 0.1).</summary>
    public const int ResonatingSoulStepPercent = 10;

    /// <summary>
    /// The number of steps of missing health at <paramref name="healthShare"/>: floor(round(100 × missing share) / 10), with no cap
    /// (Blueprint <c>GA_GemBonus_IncomingHealMultiplierForMissingHealth_Base</c>, ubergraph offsets 1414 to 1933 and 329 to 1239;
    /// WP03's research, <c>data/research/tank-healer/wp03/gda3</c>).
    /// </summary>
    public static int ResonatingSoulSteps(double healthShare) =>
        (int)Math.Floor(Math.Round(100.0 * (1.0 - healthShare), MidpointRounding.AwayFromZero) / ResonatingSoulStepPercent);

    /// <summary>
    /// Resonating Soul's aura of a node (3 or 8) at <paramref name="healthShare"/>: IncomingDamageMultiplier ×
    /// (1 − step percent × steps × the row's per-percent value); null with no missing step. The record's own values are the
    /// node's DamageReduction (0.01 and 0.03 a step), which equal the step percent times the rows.
    /// </summary>
    public static AuraDef? ResonatingSoulAura(GemNode node, double healthShare) =>
        ResonatingSoulSteps(healthShare) <= 0
            ? null
            : AuraDef.Effect(node.Name, ResonatingSoulEffectId, 0, 1,
                StatModifier.More(StatType.IncomingDamageMultiplier, ResonatingSoulMultiplier(node, healthShare)));

    /// <summary>Resonating Soul's IncomingDamageMultiplier of a node (3 or 8) at <paramref name="healthShare"/>; 1 with no missing step.</summary>
    public static double ResonatingSoulMultiplier(GemNode node, double healthShare)
    {
        int steps = ResonatingSoulSteps(healthShare);
        if (steps <= 0) return 1.0;
        double perPercent = node.IsRankTwo ? ResonatingSoulMediumPerPercent : ResonatingSoulSmallPerPercent;
        return 1.0 - steps * ResonatingSoulStepPercent * perPercent;
    }

    public static readonly GemNode[] AllNodes =
    [
        new(294, 1, "Ancestral Surge", 80, V(("SpiritPointsBonus", 10), ("PrimaryStatBonus", 0.08)),
            AuraDef.Effect("Ancestral Surge", AncestralSurgeEffectId, modifiers: StatModifier.More(StatType.PrimaryAttributeMultiplier, 1.08))),
        new(276, 2, "Mystic's Intuition", 150, V(("StaminaBonus", 4), ("SpiritBonus", 8))),
        new(304, 3, "Resonating Soul", 220, V(("HealthInterval", 0.1), ("DamageReduction", 0.01))),
        new(286, 4, "Oracle's Foresight", 300, V(("SpiritBonus", 0.02))),
        new(308, 5, "Blessing of the Prophet", 450, V(("CostReduction", 0.05), ("DurationBonus", 6))),
        new(295, 6, "Ancestral Surge - II", 600, V(("SpiritPointsBonus", 30), ("PrimaryStatBonus", 0.24)),
            AuraDef.Effect("Ancestral Surge - II", AncestralSurgeIIEffectId, modifiers: StatModifier.More(StatType.PrimaryAttributeMultiplier, 1.24))),
        new(277, 7, "Mystic's Intuition - II", 800, V(("StaminaBonus", 12), ("SpiritBonus", 24))),
        new(305, 8, "Resonating Soul - II", 1000, V(("HealthInterval", 0.1), ("DamageReduction", 0.03))),
        new(287, 9, "Oracle's Foresight - II", 1250, V(("SpiritBonus", 0.06))),
        new(309, 10, "Blessing of the Prophet - II", 1500, V(("CostReduction", 0.15), ("DurationBonus", 18))),
    ];

    public override GemColor Color => GemColor.Sapphire;
    protected override IReadOnlyList<GemNode> NodeTable => AllNodes;

    /// <summary>Blessing of the Prophet: seconds added to Spirit of Heroism.</summary>
    public double HeroismDurationBonus { get; private set; }

    protected override bool BindNode(Hero hero, GemNode node)
    {
        switch (node.Slot)
        {
            case 1: // Ancestral Surge: more maximum Spirit Points, and Main Stat while Spirit of Heroism is active.
                hero.AddMaxSpiritPoints(node.Value("SpiritPointsBonus"));
                hero.SpiritOfHeroismAuras.Add(hero.Register(node.Grants!));
                return true;
            case 2: // Mystic's Intuition: flat Stamina and Spirit rating.
                hero.Stats.SpiritRating += node.Value("SpiritBonus");
                hero.Stats.Stamina += node.Value("StaminaBonus");
                return true;
            case 4: // Oracle's Foresight: Spirit.
                hero.Stats.BonusSpirit += node.Value("SpiritBonus");
                return true;
            case 5: // Blessing of the Prophet: a cheaper Spirit ability and a longer Spirit of Heroism.
                hero.SpiritAbilityCostReduction += node.Value("CostReduction");
                HeroismDurationBonus = node.Value("DurationBonus");
                hero.SpiritOfHeroismDurationBonus += HeroismDurationBonus;
                return true;
            case 3: // Resonating Soul: less damage taken for each step of missing health.
                BindResonatingSoul(hero);
                return true;
            default:
                return true;
        }
    }

    private bool _resonatingBound;

    /// <summary>
    /// The hero's aura of the active rank follows its health at every change (Blueprint: recomputed on every Health change). The
    /// aura of the old step is replaced by the new one's, and removed with no step. No log has the aura's events, so a replay
    /// (<see cref="Hero.FollowsLog"/>) gives no aura: each hit on the hero has the multiplier of its health then as a factor of
    /// the hero's member (<see cref="PartyMember.IncomingDamageFactors"/>), and the hero's auras change at no replayed hit or
    /// heal (an aura's change moves the order of the hero's events at one time).
    /// </summary>
    private void BindResonatingSoul(Hero hero)
    {
        if (_resonatingBound) return;
        _resonatingBound = true;
        hero.OnHealthChanged += (_, ctx) =>
        {
            if (!hero.FollowsLog) UpdateResonatingSoul(hero, ctx);
        };
        hero.FightBegun += ctx =>
        {
            if (hero.FollowsLog) ctx.HeroMember.IncomingDamageFactors += (member, _) => ReplayFactor(member);
        };
    }

    /// <summary>A replay's Resonating Soul multiplier at the member's health.</summary>
    private double ReplayFactor(PartyMember member) =>
        NodeInSlot(3) is { } node ? ResonatingSoulMultiplier(node, member.Health.Share) : 1.0;

    private AuraDef? _resonatingAura;

    private void UpdateResonatingSoul(Hero hero, SimulationContext ctx)
    {
        if (_resonatingAura != null) hero.Auras.Remove(_resonatingAura, ctx.CurrentTime);
        _resonatingAura = NodeInSlot(3) is { } node ? ResonatingSoulAura(node, ctx.HeroMember.Health.Share) : null;
        if (_resonatingAura != null) hero.Auras.Apply(_resonatingAura, ctx.CurrentTime);
    }

    protected override void BindLater(Hero hero, GemNode node, SimTime now)
    {
        if (node.Slot == 3) BindResonatingSoul(hero);
    }

    /// <summary>
    /// Ancestral Surge's Spirit Points and aura and Blessing of the Prophet's cost and duration follow the active nodes of slots 1 and 5
    /// (a rank, or a node reached or lost in a fight, or back to the bound ones).
    /// </summary>
    protected override void NodesChanged(Hero hero, IReadOnlyList<GemNode> before, SimTime? now)
    {
        var oldSurge = before.FirstOrDefault(n => n.Slot == 1);
        var surge = NodeInSlot(1);
        if (oldSurge != surge)
        {
            if (oldSurge != null)
            {
                hero.AddMaxSpiritPoints(-oldSurge.Value("SpiritPointsBonus"));
                hero.SpiritOfHeroismAuras.Remove(oldSurge.Grants!);
            }
            if (surge != null)
            {
                hero.AddMaxSpiritPoints(surge.Value("SpiritPointsBonus"));
                hero.SpiritOfHeroismAuras.Add(hero.Register(surge.Grants!));
            }
        }
        if (now != null && _resonatingBound && !hero.FollowsLog && hero.SimContext is { } ctx) UpdateResonatingSoul(hero, ctx);
        var oldProphet = before.FirstOrDefault(n => n.Slot == 5);
        var prophet = NodeInSlot(5);
        if (oldProphet != prophet)
        {
            if (oldProphet != null)
            {
                hero.SpiritAbilityCostReduction -= oldProphet.Value("CostReduction");
                hero.SpiritOfHeroismDurationBonus -= HeroismDurationBonus;
                HeroismDurationBonus = 0;
            }
            if (prophet != null)
            {
                hero.SpiritAbilityCostReduction += prophet.Value("CostReduction");
                HeroismDurationBonus = prophet.Value("DurationBonus");
                hero.SpiritOfHeroismDurationBonus += HeroismDurationBonus;
            }
        }
    }

    protected override IEnumerable<StatModifier> StatEffects(GemNode node) => node.Slot switch
    {
        2 => [StatModifier.Add(StatType.SpiritRating, node.Value("SpiritBonus"))],
        4 => [StatModifier.Add(StatType.Spirit, node.Value("SpiritBonus"))],
        _ => [],
    };
}
