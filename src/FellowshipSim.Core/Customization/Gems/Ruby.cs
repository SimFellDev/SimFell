namespace FellowshipSim.Core.Customization.Gems;

public class Ruby : Gem
{
    public const int MightOfTheMinotaurSlot = 1;
    public const int ChampionsHeartSlot = 2;
    public const int UnyieldingVitalitySlot = 3;
    public const int TitansBloodSlot = 4;
    public const int BlessingOfTheConquerorSlot = 5;

    public const double UnyieldingVitalitySeconds = 2.0;

    public const int MightOfTheMinotaurEffectId = 1921;

    public const int MightOfTheMinotaurIIEffectId = 1922;

    public const int EssenceOfTheConquerorEffectId = 1951;

    public const int EssenceOfTheConquerorIIEffectId = 1952;

    public const int UnyieldingVitalityEffectId = 1932;

    public const int UnyieldingVitalityIIEffectId = 1933;

    private static AuraDef Conqueror(string name, int effectId, double increase) => AuraDef.Effect(name, effectId, modifiers:
    [
        StatModifier.More(StatType.DamageScale, 1.0 + increase),
        StatModifier.More(StatType.HealScale, 1.0 + increase),
        StatModifier.More(StatType.OutgoingAbsorptionMultiplier, 1.0 + increase),
    ]);

    private static AuraDef MightOfTheMinotaur(string name, int effectId, double increase) =>
        AuraDef.Effect(name, effectId, modifiers: StatModifier.More(StatType.PrimaryAttributeMultiplier, 1.0 + increase));

    public static readonly GemNode[] AllNodes =
    [
        new(296, MightOfTheMinotaurSlot, "Might of the Minotaur", 80, NodeValues(new(GemValue.PrimaryStatIncrease, 0.02), new(GemValue.HealthThreshold, 0.8)),
            values => MightOfTheMinotaur("Might of the Minotaur", MightOfTheMinotaurEffectId, values[GemValue.PrimaryStatIncrease])),
        new(278, ChampionsHeartSlot, "Champion's Heart", 150, NodeValues(new(GemValue.StaminaBonus, 6), new(GemValue.PrimaryStatBonus, 2))),
        new(310, UnyieldingVitalitySlot, "Unyielding Vitality", 220, NodeValues(new(GemValue.HealPercent, 0.007), new(GemValue.Seconds, UnyieldingVitalitySeconds))),
        new(300, TitansBloodSlot, "Titan's Blood", 300, NodeValues(new GemNodeValue(GemValue.StaminaIncrease, 0.03))),
        new(330, BlessingOfTheConquerorSlot, "Blessing of the Conqueror", 450, NodeValues(new GemNodeValue(GemValue.DamageIncrease, 0.05)),
            values => Conqueror("Essence of the Conqueror", EssenceOfTheConquerorEffectId, values[GemValue.DamageIncrease])),
        new(297, MightOfTheMinotaurSlot + SlotsPerRank, "Might of the Minotaur - II", 600, NodeValues(new(GemValue.PrimaryStatIncrease, 0.06), new(GemValue.HealthThreshold, 0.8)),
            values => MightOfTheMinotaur("Might of the Minotaur - II", MightOfTheMinotaurIIEffectId, values[GemValue.PrimaryStatIncrease])),
        new(279, ChampionsHeartSlot + SlotsPerRank, "Champion's Heart - II", 800, NodeValues(new(GemValue.StaminaBonus, 18), new(GemValue.PrimaryStatBonus, 6))),
        new(311, UnyieldingVitalitySlot + SlotsPerRank, "Unyielding Vitality - II", 1000, NodeValues(new(GemValue.HealPercent, 0.021), new(GemValue.Seconds, UnyieldingVitalitySeconds))),
        new(301, TitansBloodSlot + SlotsPerRank, "Titan's Blood - II", 1250, NodeValues(new GemNodeValue(GemValue.StaminaIncrease, 0.09))),
        new(331, BlessingOfTheConquerorSlot + SlotsPerRank, "Blessing of the Conqueror - II", 1500, NodeValues(new GemNodeValue(GemValue.DamageIncrease, 0.15)),
            values => Conqueror("Essence of the Conqueror - II", EssenceOfTheConquerorIIEffectId, values[GemValue.DamageIncrease])),
    ];

    public static readonly IReadOnlyList<AuraDef> SituationalNodeAuras =
        AllNodes.Where(n => n.Slot is MightOfTheMinotaurSlot or BlessingOfTheConquerorSlot).Select(n => n.Grants!).ToArray();

    public override GemColor Color => GemColor.Ruby;
    protected override IReadOnlyList<GemNode> CompiledNodes => AllNodes;

    protected override bool BindNode(Hero hero, GemNode node)
    {
        switch (node.Slot)
        {
            case MightOfTheMinotaurSlot:
                if (IsUpAtFullHealth(node)) hero.SituationalAuras.Add(node.Grants!);
                BindMight(hero);
                return true;
            case UnyieldingVitalitySlot:
                BindUnyielding(hero);
                return true;
            case BlessingOfTheConquerorSlot:
                hero.SituationalAuras.Add(node.Grants!);
                hero.BossAuras.Add(node.Grants!);
                return true;
            case ChampionsHeartSlot:
                hero.Stats.PrimaryStat += node.Value(GemValue.PrimaryStatBonus);
                hero.Stats.Stamina += node.Value(GemValue.StaminaBonus);
                return true;
            case TitansBloodSlot:
                hero.Stats.StaminaIncrease += node.Value(GemValue.StaminaIncrease);
                return true;
            default:
                return true;
        }
    }

    private bool _mightBound;

    private GridChain? _unyielding;

    private static bool IsUpAtFullHealth(GemNode node) => node.Value(GemValue.HealthThreshold) < 1.0;

    private static AuraDef? SituationalGrant(GemNode? node) =>
        node is { Slot: MightOfTheMinotaurSlot } && !IsUpAtFullHealth(node) ? null : node?.Grants;

    private void BindMight(Hero hero)
    {
        if (_mightBound) return;
        _mightBound = true;
        hero.OnHealthChanged += (before, ctx) =>
        {
            if (hero.FollowsLog) return;
            if (NodeInSlot(MightOfTheMinotaurSlot) is not { Grants: { } aura } node || !hero.SituationalAuras.Contains(aura)) return;
            var health = ctx.HeroMember.Health;
            if (health.Max <= 0) return;
            var threshold = node.Value(GemValue.HealthThreshold);
            var was = before / health.Max > threshold;
            var now = health.Current / health.Max > threshold;
            if (was == now) return;
            if (now) hero.Auras.Apply(aura, ctx.CurrentTime);
            else hero.Auras.Remove(aura, ctx.CurrentTime);
        };
    }

    private void BindUnyielding(Hero hero)
    {
        if (_unyielding != null) return;
        var chain = new GridChain(hero, NodeInSlot(UnyieldingVitalitySlot)!.Value(GemValue.Seconds), (ctx, _) =>
        {
            if (NodeInSlot(UnyieldingVitalitySlot) is { } node) MaxHealthHeal.Instant(ctx, hero, node.Value(GemValue.HealPercent), notReflectable: true);
        }, "Unyielding Vitality", runsAtWindowStart: false);
        _unyielding = chain;
        hero.OnHealthChanged += (_, ctx) =>
        {
            if (hero.FollowsLog) return;
            chain.Start(ctx);
        };
    }

    protected override void BindLater(Hero hero, GemNode node, SimTime now)
    {
        if (node.Slot == MightOfTheMinotaurSlot) BindMight(hero);
        if (node.Slot == UnyieldingVitalitySlot) BindUnyielding(hero);
    }

    protected override void NodesChanged(Hero hero, IReadOnlyList<GemNode> before, SimTime? now)
    {
        if (_unyielding != null && NodeInSlot(UnyieldingVitalitySlot) is { } unyielding) _unyielding.Period = unyielding.Value(GemValue.Seconds);
        foreach (var slot in new[] { MightOfTheMinotaurSlot, BlessingOfTheConquerorSlot })
        {
            var oldNode = before.FirstOrDefault(n => n.Slot == slot);
            var nextNode = NodeInSlot(slot);
            var old = SituationalGrant(oldNode);
            var next = SituationalGrant(nextNode);
            if (old == next) continue;
            if (old != null)
            {
                hero.SituationalAuras.Remove(old);
                if (slot == BlessingOfTheConquerorSlot) hero.BossAuras.Remove(old);
            }
            if (next != null)
            {
                hero.SituationalAuras.Add(next);
                if (slot == BlessingOfTheConquerorSlot) hero.BossAuras.Add(next);
            }
            if (now is not { } time || slot != MightOfTheMinotaurSlot || nextNode is not { Grants: { } might }) continue;
            var threshold = nextNode.Value(GemValue.HealthThreshold);
            if (old != null && oldNode!.Value(GemValue.HealthThreshold) == threshold) continue;
            if (hero.FollowsLog || hero.SimContext?.HeroMember.Health is not { Max: > 0 } health || health.Current / health.Max > threshold)
                hero.Auras.Apply(hero.Register(might), time);
            else hero.Auras.Remove(might, time);
        }
    }

    protected override IEnumerable<StatModifier> StatEffects(GemNode node) => node.Slot switch
    {
        ChampionsHeartSlot => [StatModifier.Add(StatType.PrimaryAttribute, node.Value(GemValue.PrimaryStatBonus)), .. ChampionsHeartStamina(node)],
        TitansBloodSlot => [StatModifier.Increased(StatType.Stamina, 1.0 + node.Value(GemValue.StaminaIncrease))],
        _ => [],
    };

    private IEnumerable<StatModifier> ChampionsHeartStamina(GemNode node)
    {
        if (BoundHero is not { } hero) yield break;
        var without = hero.Stats.Stamina - (BaseNodeInSlot(ChampionsHeartSlot)?.Value(GemValue.StaminaBonus) ?? 0.0);
        if (without > 0) yield return StatModifier.More(StatType.Stamina, (without + node.Value(GemValue.StaminaBonus)) / without);
    }
}
