namespace FellowshipSim.Core.Customization.Gems;

public class Ruby : Gem
{
    public const double UnyieldingVitalitySeconds = 2.0;

    public const int UnyieldingVitalityEffectId = 1932;

    public const int UnyieldingVitalityIIEffectId = 1933;

    private static StatModifier[] Conqueror(double multiplier) =>
    [
        StatModifier.More(StatType.DamageScale, multiplier),
        StatModifier.More(StatType.HealScale, multiplier),
        StatModifier.More(StatType.OutgoingAbsorptionMultiplier, multiplier),
    ];

    public static readonly GemNode[] AllNodes =
    [
        new(296, 1, "Might of the Minotaur", 80, NodeValues(new(GemValue.PrimaryStatIncrease, 0.02), new(GemValue.HealthThreshold, 0.8)),
            AuraDef.Effect("Might of the Minotaur", 1921, modifiers: StatModifier.More(StatType.PrimaryAttributeMultiplier, 1.02))),
        new(278, 2, "Champion's Heart", 150, NodeValues(new(GemValue.StaminaBonus, 6), new(GemValue.PrimaryStatBonus, 2))),
        new(310, 3, "Unyielding Vitality", 220, NodeValues(new(GemValue.HealPercent, 0.007), new(GemValue.Seconds, 2))),
        new(300, 4, "Titan's Blood", 300, NodeValues(new GemNodeValue(GemValue.StaminaIncrease, 0.03))),
        new(330, 5, "Blessing of the Conqueror", 450, NodeValues(new GemNodeValue(GemValue.DamageIncrease, 0.05)),
            AuraDef.Effect("Essence of the Conqueror", 1951, modifiers: Conqueror(1.05))),
        new(297, 6, "Might of the Minotaur - II", 600, NodeValues(new(GemValue.PrimaryStatIncrease, 0.06), new(GemValue.HealthThreshold, 0.8)),
            AuraDef.Effect("Might of the Minotaur - II", 1922, modifiers: StatModifier.More(StatType.PrimaryAttributeMultiplier, 1.06))),
        new(279, 7, "Champion's Heart - II", 800, NodeValues(new(GemValue.StaminaBonus, 18), new(GemValue.PrimaryStatBonus, 6))),
        new(311, 8, "Unyielding Vitality - II", 1000, NodeValues(new(GemValue.HealPercent, 0.021), new(GemValue.Seconds, 2))),
        new(301, 9, "Titan's Blood - II", 1250, NodeValues(new GemNodeValue(GemValue.StaminaIncrease, 0.09))),
        new(331, 10, "Blessing of the Conqueror - II", 1500, NodeValues(new GemNodeValue(GemValue.DamageIncrease, 0.15)),
            AuraDef.Effect("Essence of the Conqueror - II", 1952, modifiers: Conqueror(1.15))),
    ];

    public static readonly IReadOnlyList<AuraDef> SituationalNodeAuras =
        AllNodes.Where(n => n.Slot is 1 or 5).Select(n => n.Grants!).ToArray();

    public override GemColor Color => GemColor.Ruby;
    protected override IReadOnlyList<GemNode> NodeTable => AllNodes;

    protected override bool BindNode(Hero hero, GemNode node)
    {
        switch (node.Slot)
        {
            case 1:
                hero.SituationalAuras.Add(node.Grants!);
                BindMight(hero);
                return true;
            case 3:
                BindUnyielding(hero);
                return true;
            case 5:
                hero.SituationalAuras.Add(node.Grants!);
                hero.BossAuras.Add(node.Grants!);
                return true;
            case 2:
                hero.Stats.PrimaryStat += node.Value(GemValue.PrimaryStatBonus);
                hero.Stats.Stamina += node.Value(GemValue.StaminaBonus);
                return true;
            case 4:
                hero.Stats.StaminaMultiplier *= 1.0 + node.Value(GemValue.StaminaIncrease);
                return true;
            default:
                return true;
        }
    }

    private bool _mightBound, _unyieldingBound;

    private void BindMight(Hero hero)
    {
        if (_mightBound) return;
        _mightBound = true;
        hero.OnHealthChanged += (before, ctx) =>
        {
            if (hero.FollowsLog) return;
            if (NodeInSlot(1) is not { Grants: { } aura } node || !hero.SituationalAuras.Contains(aura)) return;
            var health = ctx.HeroMember.Health;
            if (health.Max <= 0) return;
            var threshold = node.Value(GemValue.HealthThreshold);
            bool was = before / health.Max > threshold, now = health.Current / health.Max > threshold;
            if (was == now) return;
            if (now) hero.Auras.Apply(aura, ctx.CurrentTime);
            else hero.Auras.Remove(aura, ctx.CurrentTime);
        };
    }

    private void BindUnyielding(Hero hero)
    {
        if (_unyieldingBound) return;
        _unyieldingBound = true;
        var chain = new GridChain(hero, UnyieldingVitalitySeconds, (ctx, _) =>
        {
            if (NodeInSlot(3) is { } node) MaxHealthHeal.Instant(ctx, hero, node.Value(GemValue.HealPercent), notReflectable: true);
        }, "Unyielding Vitality", runsAtWindowStart: false);
        hero.OnHealthChanged += (_, ctx) =>
        {
            if (hero.FollowsLog) return;
            chain.Start(ctx);
        };
    }

    protected override void BindLater(Hero hero, GemNode node, SimTime now)
    {
        if (node.Slot == 1) BindMight(hero);
        if (node.Slot == 3) BindUnyielding(hero);
    }

    protected override void NodesChanged(Hero hero, IReadOnlyList<GemNode> before, SimTime? now)
    {
        foreach (var slot in new[] { 1, 5 })
        {
            var old = before.FirstOrDefault(n => n.Slot == slot)?.Grants;
            var next = NodeInSlot(slot)?.Grants;
            if (old == next) continue;
            if (old != null)
            {
                hero.SituationalAuras.Remove(old);
                if (slot == 5) hero.BossAuras.Remove(old);
            }
            if (next != null)
            {
                hero.SituationalAuras.Add(next);
                if (slot == 5) hero.BossAuras.Add(next);
            }
            if (now is not { } time || old != null || next == null) continue;
            if (slot == 1 && (hero.FollowsLog || hero.SimContext?.HeroMember.Health is not { } health || health.Max <= 0
                    || health.Current / health.Max > NodeInSlot(1)!.Value(GemValue.HealthThreshold)))
                hero.Auras.Apply(hero.Register(next), time);
        }
    }

    protected override IEnumerable<StatModifier> StatEffects(GemNode node) => node.Slot switch
    {
        2 => [StatModifier.Add(StatType.PrimaryAttribute, node.Value(GemValue.PrimaryStatBonus)), .. ChampionsHeartStamina(node)],
        4 => [StatModifier.More(StatType.Stamina, 1.0 + node.Value(GemValue.StaminaIncrease))],
        _ => [],
    };

    private IEnumerable<StatModifier> ChampionsHeartStamina(GemNode node)
    {
        if (BoundHero is not { } hero) yield break;
        var without = hero.Stats.Stamina - (BaseNodeInSlot(2)?.Value(GemValue.StaminaBonus) ?? 0.0);
        if (without > 0) yield return StatModifier.More(StatType.Stamina, (without + node.Value(GemValue.StaminaBonus)) / without);
    }
}
