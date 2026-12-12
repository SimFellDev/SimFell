namespace FellowshipSim.Core.Customization.Gems;

public class Topaz : Gem
{
    public const double AdrenalineRushSeconds = 10.0;

    public const int RoguesResurgenceEffectId = 1966;

    public const int RoguesResurgenceIIEffectId = 1967;

    public static readonly GemNode[] AllNodes =
    [
        new(318, 1, "Adrenaline Rush", 80, NodeValues(new(GemValue.HasteBonus, 0.03), new(GemValue.Duration, AdrenalineRushSeconds), new(GemValue.HealthThreshold, 0.3)),
            AuraDef.Effect("Adrenaline Rush", 1939, AdrenalineRushSeconds, modifiers: StatModifier.Add(StatType.Haste, 0.03))),
        new(280, 2, "Thief's Alacrity", 150, NodeValues(new(GemValue.StaminaBonus, 4), new(GemValue.HasteBonus, 8))),
        new(344, 3, "Rogue's Resurgence", 220, NodeValues(new(GemValue.HealthThreshold, 0.5), new(GemValue.HealPercent, 0.08), new(GemValue.Cooldown, 20))),
        new(320, 4, "Feline Grace", 300, NodeValues(new GemNodeValue(GemValue.HasteBonus, 0.02))),
        new(316, 5, "Blessing of the Virtuoso", 450, NodeValues(new GemNodeValue(GemValue.HasteBonus, 0.02)),
            AuraDef.Effect("Essence of the Virtuoso", 1937, modifiers: StatModifier.Add(StatType.Haste, 0.02))),
        new(319, 6, "Adrenaline Rush - II", 600, NodeValues(new(GemValue.HasteBonus, 0.09), new(GemValue.Duration, AdrenalineRushSeconds), new(GemValue.HealthThreshold, 0.3)),
            AuraDef.Effect("Adrenaline Rush - II", 1940, AdrenalineRushSeconds, modifiers: StatModifier.Add(StatType.Haste, 0.09))),
        new(281, 7, "Thief's Alacrity - II", 800, NodeValues(new(GemValue.StaminaBonus, 12), new(GemValue.HasteBonus, 24))),
        new(345, 8, "Rogue's Resurgence - II", 1000, NodeValues(new(GemValue.HealthThreshold, 0.5), new(GemValue.HealPercent, 0.24), new(GemValue.Cooldown, 20))),
        new(321, 9, "Feline Grace - II", 1250, NodeValues(new GemNodeValue(GemValue.HasteBonus, 0.06))),
        new(317, 10, "Blessing of the Virtuoso - II", 1500, NodeValues(new GemNodeValue(GemValue.HasteBonus, 0.06)),
            AuraDef.Effect("Essence of the Virtuoso - II", 1938, modifiers: StatModifier.Add(StatType.Haste, 0.06))),
    ];

    public override GemColor Color => GemColor.Topaz;
    protected override IReadOnlyList<GemNode> NodeTable => AllNodes;

    protected override bool BindNode(Hero hero, GemNode node)
    {
        switch (node.Slot)
        {
            case 1:
                BindAdrenalineRush(hero, node);
                return true;
            case 4:
                hero.Stats.BonusHaste += node.Value(GemValue.HasteBonus);
                return true;
            case 2:
                hero.Stats.HasteRating += node.Value(GemValue.HasteBonus);
                hero.Stats.Stamina += node.Value(GemValue.StaminaBonus);
                return true;
            case 5:
                hero.PassiveAuras.Add(node.Grants!);
                BindVirtuoso(hero, node);
                return true;
            case 3:
                BindRogues(hero);
                return true;
            default:
                return true;
        }
    }

    public static readonly AuraDef RoguesResurgenceCooldown = AuraDef.Internal("Rogue's Resurgence cooldown", 20.0);

    private bool _roguesBound;

    private void BindRogues(Hero hero)
    {
        if (_roguesBound) return;
        _roguesBound = true;
        hero.OnHealthChanged += (before, ctx) =>
        {
            if (hero.FollowsLog || NodeInSlot(3) is not { } node) return;
            var health = ctx.HeroMember.Health;
            if (health.IsDead || health.Current >= before || health.Current / health.Max >= node.Value(GemValue.HealthThreshold)) return;
            var now = ctx.CurrentTime;
            if (hero.Auras.HasAura(RoguesResurgenceCooldown, now)) return;
            hero.Auras.Apply(RoguesResurgenceCooldown, now);
            MaxHealthHeal.Instant(ctx, hero, node.Value(GemValue.HealPercent));
        };
    }

    protected override void BindLater(Hero hero, GemNode node, SimTime now)
    {
        if (node.Slot == 1) BindAdrenalineRush(hero, node);
        if (node.Slot == 3) BindRogues(hero);
        if (node.Slot == 5) BindVirtuoso(hero, node);
    }

    private AuraDef? _rush, _essence;
    private double _rushThreshold;

    private void BindAdrenalineRush(Hero hero, GemNode node)
    {
        SetRanks();
        hero.OnDamageDealt += (in dmg) =>
        {
            if (_rush == null || dmg.IsCrit || hero.DotDamageIds.Contains(dmg.AbilityId)) return;
            if (dmg.Target is { } target && target.MaxHealth > 0 && HealthBefore(target, dmg.Amount) <= _rushThreshold)
                hero.Auras.Apply(_rush, dmg.Timestamp);
        };
        hero.OnHealingDone += (done, _, member, ctx) =>
        {
            if (_rush == null || done.IsCrit || done.IsPeriodic || member.Health.Max <= 0) return;
            if ((member.Health.Current - done.Amount) / member.Health.Max <= _rushThreshold) hero.Auras.Apply(_rush, ctx.CurrentTime);
        };
    }

    private static double HealthBefore(EnemyTarget target, double amount) =>
        target.DiesAt == SimTime.Infinite ? Math.Min(1.0, (target.CurrentHealth + amount) / target.MaxHealth) : target.HealthFraction;

    private void BindVirtuoso(Hero hero, GemNode node)
    {
        SetRanks();
        hero.SpiritOfHeroismStarted += ctx =>
        {
            if (_essence != null) hero.Auras.Remove(_essence, ctx.CurrentTime);
        };
        hero.SpiritOfHeroismEnded += ctx =>
        {
            if (_essence != null) hero.Auras.Apply(_essence, ctx.CurrentTime);
        };
    }

    private void SetRanks()
    {
        _rush = NodeInSlot(1)?.Grants;
        _rushThreshold = NodeInSlot(1)?.Value(GemValue.HealthThreshold) ?? 0.0;
        _essence = NodeInSlot(5)?.Grants;
    }

    protected override void NodesChanged(Hero hero, IReadOnlyList<GemNode> before, SimTime? now)
    {
        SetRanks();
        if (now is { } time && _essence != null && before.All(n => n.Slot != 5) && !hero.Auras.HasAura(hero.SpiritOfHeroismAura, time))
            hero.Auras.Apply(_essence, time);
    }

    protected override IEnumerable<StatModifier> StatEffects(GemNode node) => node.Slot switch
    {
        2 => [StatModifier.Add(StatType.HasteRating, node.Value(GemValue.HasteBonus))],
        4 => [StatModifier.Add(StatType.Haste, node.Value(GemValue.HasteBonus))],
        _ => [],
    };
}
