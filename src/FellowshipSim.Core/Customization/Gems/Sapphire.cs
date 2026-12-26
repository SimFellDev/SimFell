namespace FellowshipSim.Core.Customization.Gems;

public class Sapphire : Gem
{
    public const int AncestralSurgeSlot = 1;
    public const int MysticsIntuitionSlot = 2;
    public const int ResonatingSoulSlot = 3;
    public const int OraclesForesightSlot = 4;
    public const int BlessingOfTheProphetSlot = 5;

    public const int AncestralSurgeEffectId = 1919;
    public const int AncestralSurgeIIEffectId = 1920;

    public const int ResonatingSoulEffectId = 1929;

    private static double ResonatingSoulStepPercent(GemNode node) => Percentage.PerFraction * node.Value(GemValue.HealthInterval);

    private static int ResonatingSoulSteps(GemNode node, double healthShare) => node.Value(GemValue.HealthInterval) <= 0
        ? 0
        : (int)Math.Floor(Math.Round(Percentage.PerFraction * (1.0 - healthShare), MidpointRounding.AwayFromZero) / ResonatingSoulStepPercent(node));

    public static AuraDef? ResonatingSoulAura(GemNode node, double healthShare) =>
        ResonatingSoulSteps(node, healthShare) <= 0
            ? null
            : AuraDef.Effect(node.Name, ResonatingSoulEffectId, 0, 1,
                StatModifier.More(StatType.IncomingDamageMultiplier, ResonatingSoulMultiplier(node, healthShare)));

    public static double ResonatingSoulMultiplier(GemNode node, double healthShare)
    {
        var steps = ResonatingSoulSteps(node, healthShare);
        if (steps <= 0) return 1.0;
        var stepPercent = ResonatingSoulStepPercent(node);
        return Math.Max(0.0, 1.0 - steps * stepPercent * (node.Value(GemValue.DamageReduction) / stepPercent));
    }

    public static readonly GemNode[] AllNodes =
    [
        new(294, AncestralSurgeSlot, "Ancestral Surge", 80, NodeValues(new(GemValue.SpiritPointsBonus, 10), new(GemValue.PrimaryStatBonus, 0.08)),
            values => AuraDef.Effect("Ancestral Surge", AncestralSurgeEffectId, modifiers: StatModifier.More(StatType.PrimaryAttributeMultiplier, 1.0 + values[GemValue.PrimaryStatBonus]))),
        new(276, MysticsIntuitionSlot, "Mystic's Intuition", 150, NodeValues(new(GemValue.StaminaBonus, 4), new(GemValue.SpiritBonus, 8))),
        new(304, ResonatingSoulSlot, "Resonating Soul", 220, NodeValues(new(GemValue.HealthInterval, 0.1), new(GemValue.DamageReduction, 0.01))),
        new(286, OraclesForesightSlot, "Oracle's Foresight", 300, NodeValues(new GemNodeValue(GemValue.SpiritBonus, 0.02))),
        new(308, BlessingOfTheProphetSlot, "Blessing of the Prophet", 450, NodeValues(new(GemValue.CostReduction, 0.05), new(GemValue.DurationBonus, 6))),
        new(295, AncestralSurgeSlot + SlotsPerRank, "Ancestral Surge - II", 600, NodeValues(new(GemValue.SpiritPointsBonus, 30), new(GemValue.PrimaryStatBonus, 0.24)),
            values => AuraDef.Effect("Ancestral Surge - II", AncestralSurgeIIEffectId, modifiers: StatModifier.More(StatType.PrimaryAttributeMultiplier, 1.0 + values[GemValue.PrimaryStatBonus]))),
        new(277, MysticsIntuitionSlot + SlotsPerRank, "Mystic's Intuition - II", 800, NodeValues(new(GemValue.StaminaBonus, 12), new(GemValue.SpiritBonus, 24))),
        new(305, ResonatingSoulSlot + SlotsPerRank, "Resonating Soul - II", 1000, NodeValues(new(GemValue.HealthInterval, 0.1), new(GemValue.DamageReduction, 0.03))),
        new(287, OraclesForesightSlot + SlotsPerRank, "Oracle's Foresight - II", 1250, NodeValues(new GemNodeValue(GemValue.SpiritBonus, 0.06))),
        new(309, BlessingOfTheProphetSlot + SlotsPerRank, "Blessing of the Prophet - II", 1500, NodeValues(new(GemValue.CostReduction, 0.15), new(GemValue.DurationBonus, 18))),
    ];

    public override GemColor Color => GemColor.Sapphire;
    protected override IReadOnlyList<GemNode> CompiledNodes => AllNodes;

    public double HeroismDurationBonus { get; private set; }

    protected override bool BindNode(Hero hero, GemNode node)
    {
        switch (node.Slot)
        {
            case AncestralSurgeSlot:
                hero.AddMaxSpiritPoints(node.Value(GemValue.SpiritPointsBonus));
                hero.SpiritOfHeroismAuras.Add(hero.Register(node.Grants!));
                return true;
            case MysticsIntuitionSlot:
                hero.Stats.SpiritRating += node.Value(GemValue.SpiritBonus);
                hero.Stats.Stamina += node.Value(GemValue.StaminaBonus);
                return true;
            case OraclesForesightSlot:
                hero.Stats.BonusSpirit += node.Value(GemValue.SpiritBonus);
                return true;
            case BlessingOfTheProphetSlot:
                hero.SpiritAbilityCostReduction += node.Value(GemValue.CostReduction);
                HeroismDurationBonus = node.Value(GemValue.DurationBonus);
                hero.SpiritOfHeroismDurationBonus += HeroismDurationBonus;
                return true;
            case ResonatingSoulSlot:
                BindResonatingSoul(hero);
                return true;
            default:
                return true;
        }
    }

    private bool _resonatingBound;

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

    private double ReplayFactor(PartyMember member) =>
        NodeInSlot(ResonatingSoulSlot) is { } node ? ResonatingSoulMultiplier(node, member.Health.Share) : 1.0;

    private AuraDef? _resonatingAura;

    private void UpdateResonatingSoul(Hero hero, SimulationContext ctx)
    {
        if (_resonatingAura != null) hero.Auras.Remove(_resonatingAura, ctx.CurrentTime);
        _resonatingAura = NodeInSlot(ResonatingSoulSlot) is { } node ? ResonatingSoulAura(node, ctx.HeroMember.Health.Share) : null;
        if (_resonatingAura != null) hero.Auras.Apply(_resonatingAura, ctx.CurrentTime);
    }

    protected override void BindLater(Hero hero, GemNode node, SimTime now)
    {
        if (node.Slot == ResonatingSoulSlot) BindResonatingSoul(hero);
    }

    protected override void NodesChanged(Hero hero, IReadOnlyList<GemNode> before, SimTime? now)
    {
        var oldSurge = before.FirstOrDefault(n => n.Slot == AncestralSurgeSlot);
        var surge = NodeInSlot(AncestralSurgeSlot);
        if (oldSurge != surge)
        {
            if (oldSurge != null)
            {
                hero.AddMaxSpiritPoints(-oldSurge.Value(GemValue.SpiritPointsBonus));
                hero.SpiritOfHeroismAuras.Remove(oldSurge.Grants!);
            }
            if (surge != null)
            {
                hero.AddMaxSpiritPoints(surge.Value(GemValue.SpiritPointsBonus));
                hero.SpiritOfHeroismAuras.Add(hero.Register(surge.Grants!));
            }
        }
        if (now != null && _resonatingBound && !hero.FollowsLog && hero.SimContext is { } ctx) UpdateResonatingSoul(hero, ctx);
        var oldProphet = before.FirstOrDefault(n => n.Slot == BlessingOfTheProphetSlot);
        var prophet = NodeInSlot(BlessingOfTheProphetSlot);
        if (oldProphet != prophet)
        {
            if (oldProphet != null)
            {
                hero.SpiritAbilityCostReduction -= oldProphet.Value(GemValue.CostReduction);
                hero.SpiritOfHeroismDurationBonus -= HeroismDurationBonus;
                HeroismDurationBonus = 0;
            }
            if (prophet != null)
            {
                hero.SpiritAbilityCostReduction += prophet.Value(GemValue.CostReduction);
                HeroismDurationBonus = prophet.Value(GemValue.DurationBonus);
                hero.SpiritOfHeroismDurationBonus += HeroismDurationBonus;
            }
        }
    }

    protected override IEnumerable<StatModifier> StatEffects(GemNode node) => node.Slot switch
    {
        MysticsIntuitionSlot => [StatModifier.Add(StatType.SpiritRating, node.Value(GemValue.SpiritBonus))],
        OraclesForesightSlot => [StatModifier.Add(StatType.Spirit, node.Value(GemValue.SpiritBonus))],
        _ => [],
    };
}
