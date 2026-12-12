namespace FellowshipSim.Core.Customization.Gems;

public class Emerald : Gem
{
    public const int FirstStrikeSlot = 1;
    public const int VanguardsResolveSlot = 2;
    public const int SentinelsBastionSlot = 3;
    public const int TacticiansAccumenSlot = 4;
    public const int BlessingOfTheCommanderSlot = 5;

    public const int FirstStrikeEffectId = 1943;
    public const int FirstStrikeIIEffectId = 1944;
    public const double FirstStrikeSeconds = 15.0;

    public static readonly GemNode[] AllNodes =
    [
        new(322, FirstStrikeSlot, "First Strike", 80, NodeValues(new(GemValue.ExpertiseBonus, 0.05), new(GemValue.Duration, FirstStrikeSeconds)),
            AuraDef.Effect("First Strike", FirstStrikeEffectId, FirstStrikeSeconds, modifiers: StatModifier.Add(StatType.Expertise, 0.05))),
        new(282, VanguardsResolveSlot, "Vanguard's Resolve", 150, NodeValues(new(GemValue.StaminaBonus, 4), new(GemValue.ExpertiseBonus, 8))),
        new(346, SentinelsBastionSlot, "Sentinel's Bastion", 220, NodeValues(new(GemValue.Cooldown, 60), new(GemValue.ShieldPercent, 0.05), new(GemValue.ShieldDuration, 60))),
        new(328, TacticiansAccumenSlot, "Tactician's Accumen", 300, NodeValues(new GemNodeValue(GemValue.ExpertiseBonus, 0.02))),
        new(342, BlessingOfTheCommanderSlot, "Blessing of the Commander", 450, NodeValues(new GemNodeValue(GemValue.CooldownReduction, 0.04))),
        new(323, FirstStrikeSlot + SlotsPerRank, "First Strike - II", 600, NodeValues(new(GemValue.ExpertiseBonus, 0.15), new(GemValue.Duration, FirstStrikeSeconds)),
            AuraDef.Effect("First Strike - II", FirstStrikeIIEffectId, FirstStrikeSeconds, modifiers: StatModifier.Add(StatType.Expertise, 0.15))),
        new(283, VanguardsResolveSlot + SlotsPerRank, "Vanguard's Resolve - II", 800, NodeValues(new(GemValue.StaminaBonus, 12), new(GemValue.ExpertiseBonus, 24))),
        new(347, SentinelsBastionSlot + SlotsPerRank, "Sentinel's Bastion - II", 1000, NodeValues(new(GemValue.Cooldown, 60), new(GemValue.ShieldPercent, 0.15), new(GemValue.ShieldDuration, 60))),
        new(329, TacticiansAccumenSlot + SlotsPerRank, "Tactician's Accumen - II", 1250, NodeValues(new GemNodeValue(GemValue.ExpertiseBonus, 0.06))),
        new(343, BlessingOfTheCommanderSlot + SlotsPerRank, "Blessing of the Commander - II", 1500, NodeValues(new GemNodeValue(GemValue.CooldownReduction, 0.12))),
    ];

    public static readonly AuraDef FirstStrikeTriggered = AuraDef.Internal("first_strike_triggered", 0);

    public override GemColor Color => GemColor.Emerald;
    protected override IReadOnlyList<GemNode> NodeTable => AllNodes;

    public AuraDef? FirstStrike { get; private set; }

    protected override bool BindNode(Hero hero, GemNode node)
    {
        switch (node.Slot)
        {
            case FirstStrikeSlot:
                BindFirstStrike(hero, node);
                return true;
            case VanguardsResolveSlot:
                hero.Stats.ExpertiseRating += node.Value(GemValue.ExpertiseBonus);
                hero.Stats.Stamina += node.Value(GemValue.StaminaBonus);
                return true;
            case TacticiansAccumenSlot:
                hero.Stats.BonusExpertise += node.Value(GemValue.ExpertiseBonus);
                return true;
            case BlessingOfTheCommanderSlot:
                hero.Stats.CooldownReductionPct += node.Value(GemValue.CooldownReduction);
                return true;
            case SentinelsBastionSlot:
                BindSentinelsBastion(hero);
                return true;
            default:
                return true;
        }
    }

    public const int SentinelsBastionEffectId = 1968, SentinelsBastionIIEffectId = 1969;

    public const double SentinelsBastionConsumptionScaler = 0.5;

    public const double SentinelsBastionPeriodSeconds = 60.0;

    private bool _bastionBound;

    private void BindSentinelsBastion(Hero hero)
    {
        if (_bastionBound) return;
        _bastionBound = true;
        var abilities = AllNodes.Where(n => n.Slot == SentinelsBastionSlot).ToDictionary(n => n, n => new GemAbility(hero, n.Id, n.Name));
        var chain = new GridChain(hero, SentinelsBastionPeriodSeconds, (ctx, elapsed) =>
        {
            if (NodeInSlot(SentinelsBastionSlot) is not { } node) return;
            MaxHealthHeal.Absorb(ctx, hero, node.IsRankTwo ? SentinelsBastionIIEffectId : SentinelsBastionEffectId,
                node.Value(GemValue.ShieldPercent), node.Value(GemValue.ShieldDuration) - elapsed, SentinelsBastionConsumptionScaler, abilities[node]);
        }, "Sentinel's Bastion", runsAtWindowStart: true);
        hero.OnIncomingHit += (_, ctx) =>
        {
            if (!hero.FollowsLog) chain.Start(ctx);
        };
    }

    private void BindFirstStrike(Hero hero, GemNode node)
    {
        FirstStrike = hero.Register(node.Grants!);
        hero.OnDamageDealt += (in dmg) =>
        {
            if (FirstStrike is not { } strike || dmg.Target == null || dmg.Target.Auras.HasAura(FirstStrikeTriggered, dmg.Timestamp)) return;
            dmg.Target.Auras.Apply(FirstStrikeTriggered, dmg.Timestamp);
            hero.Auras.Apply(strike, dmg.Timestamp);
        };
    }

    protected override void BindLater(Hero hero, GemNode node, SimTime now)
    {
        if (node.Slot == FirstStrikeSlot) BindFirstStrike(hero, node);
        if (node.Slot == SentinelsBastionSlot) BindSentinelsBastion(hero);
    }

    protected override void NodesChanged(Hero hero, IReadOnlyList<GemNode> before, SimTime? now)
    {
        FirstStrike = NodeInSlot(FirstStrikeSlot)?.Grants is { } strike ? hero.Register(strike) : null;
        var commander = NodeInSlot(BlessingOfTheCommanderSlot);
        var old = before.FirstOrDefault(n => n.Slot == BlessingOfTheCommanderSlot);
        if (old != commander)
            hero.Stats.CooldownReductionPct += (commander?.Value(GemValue.CooldownReduction) ?? 0.0) - (old?.Value(GemValue.CooldownReduction) ?? 0.0);
    }

    protected override IEnumerable<StatModifier> StatEffects(GemNode node) => node.Slot switch
    {
        VanguardsResolveSlot => [StatModifier.Add(StatType.ExpertiseRating, node.Value(GemValue.ExpertiseBonus))],
        TacticiansAccumenSlot => [StatModifier.Add(StatType.Expertise, node.Value(GemValue.ExpertiseBonus))],
        _ => [],
    };
}
