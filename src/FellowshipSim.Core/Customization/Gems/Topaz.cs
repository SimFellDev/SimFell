namespace FellowshipSim.Core.Customization.Gems;

public class Topaz : Gem
{
    public const int AdrenalineRushSlot = 1;
    public const int ThiefsAlacritySlot = 2;
    public const int RoguesResurgenceSlot = 3;
    public const int FelineGraceSlot = 4;
    public const int BlessingOfTheVirtuosoSlot = 5;

    public const double AdrenalineRushSeconds = 10.0;

    public const double RoguesResurgenceCooldownSeconds = 20.0;

    public const int AdrenalineRushEffectId = 1939;

    public const int AdrenalineRushIIEffectId = 1940;

    public const int EssenceOfTheVirtuosoEffectId = 1937;

    public const int EssenceOfTheVirtuosoIIEffectId = 1938;

    public const int RoguesResurgenceEffectId = 1966;

    public const int RoguesResurgenceIIEffectId = 1967;

    public static readonly GemNode[] AllNodes =
    [
        new(318, AdrenalineRushSlot, "Adrenaline Rush", 80, NodeValues(new(GemValue.HasteBonus, 0.03), new(GemValue.Duration, AdrenalineRushSeconds), new(GemValue.HealthThreshold, 0.3)),
            values => AuraDef.Effect("Adrenaline Rush", AdrenalineRushEffectId, values[GemValue.Duration], modifiers: StatModifier.Add(StatType.Haste, values[GemValue.HasteBonus]))),
        new(280, ThiefsAlacritySlot, "Thief's Alacrity", 150, NodeValues(new(GemValue.StaminaBonus, 4), new(GemValue.HasteBonus, 8))),
        new(344, RoguesResurgenceSlot, "Rogue's Resurgence", 220, NodeValues(new(GemValue.HealthThreshold, 0.5), new(GemValue.HealPercent, 0.08), new(GemValue.Cooldown, RoguesResurgenceCooldownSeconds))),
        new(320, FelineGraceSlot, "Feline Grace", 300, NodeValues(new GemNodeValue(GemValue.HasteBonus, 0.02))),
        new(316, BlessingOfTheVirtuosoSlot, "Blessing of the Virtuoso", 450, NodeValues(new GemNodeValue(GemValue.HasteBonus, 0.02)),
            values => AuraDef.Effect("Essence of the Virtuoso", EssenceOfTheVirtuosoEffectId, modifiers: StatModifier.Add(StatType.Haste, values[GemValue.HasteBonus]))),
        new(319, AdrenalineRushSlot + SlotsPerRank, "Adrenaline Rush - II", 600, NodeValues(new(GemValue.HasteBonus, 0.09), new(GemValue.Duration, AdrenalineRushSeconds), new(GemValue.HealthThreshold, 0.3)),
            values => AuraDef.Effect("Adrenaline Rush - II", AdrenalineRushIIEffectId, values[GemValue.Duration], modifiers: StatModifier.Add(StatType.Haste, values[GemValue.HasteBonus]))),
        new(281, ThiefsAlacritySlot + SlotsPerRank, "Thief's Alacrity - II", 800, NodeValues(new(GemValue.StaminaBonus, 12), new(GemValue.HasteBonus, 24))),
        new(345, RoguesResurgenceSlot + SlotsPerRank, "Rogue's Resurgence - II", 1000, NodeValues(new(GemValue.HealthThreshold, 0.5), new(GemValue.HealPercent, 0.24), new(GemValue.Cooldown, RoguesResurgenceCooldownSeconds))),
        new(321, FelineGraceSlot + SlotsPerRank, "Feline Grace - II", 1250, NodeValues(new GemNodeValue(GemValue.HasteBonus, 0.06))),
        new(317, BlessingOfTheVirtuosoSlot + SlotsPerRank, "Blessing of the Virtuoso - II", 1500, NodeValues(new GemNodeValue(GemValue.HasteBonus, 0.06)),
            values => AuraDef.Effect("Essence of the Virtuoso - II", EssenceOfTheVirtuosoIIEffectId, modifiers: StatModifier.Add(StatType.Haste, values[GemValue.HasteBonus]))),
    ];

    public override GemColor Color => GemColor.Topaz;
    protected override IReadOnlyList<GemNode> CompiledNodes => AllNodes;

    protected override bool BindNode(Hero hero, GemNode node)
    {
        switch (node.Slot)
        {
            case AdrenalineRushSlot:
                BindAdrenalineRush(hero, node);
                return true;
            case FelineGraceSlot:
                hero.Stats.BonusHaste += node.Value(GemValue.HasteBonus);
                return true;
            case ThiefsAlacritySlot:
                hero.Stats.HasteRating += node.Value(GemValue.HasteBonus);
                hero.Stats.Stamina += node.Value(GemValue.StaminaBonus);
                return true;
            case BlessingOfTheVirtuosoSlot:
                hero.PassiveAuras.Add(node.Grants!);
                BindVirtuoso(hero, node);
                return true;
            case RoguesResurgenceSlot:
                BindRogues(hero);
                return true;
            default:
                return true;
        }
    }

    public static readonly AuraDef RoguesResurgenceCooldown = AuraDef.Internal("Rogue's Resurgence cooldown", RoguesResurgenceCooldownSeconds);

    private bool _roguesBound;

    private void BindRogues(Hero hero)
    {
        if (_roguesBound) return;
        _roguesBound = true;
        hero.OnHealthChanged += (before, ctx) =>
        {
            if (hero.FollowsLog || NodeInSlot(RoguesResurgenceSlot) is not { } node) return;
            var health = ctx.HeroMember.Health;
            if (health.IsDead || health.Current >= before || health.Current / health.Max >= node.Value(GemValue.HealthThreshold)) return;
            var now = ctx.CurrentTime;
            if (hero.Auras.HasAura(RoguesResurgenceCooldown, now)) return;
            hero.Auras.Apply(RoguesResurgenceCooldown.Lasting(node.Value(GemValue.Cooldown)), now);
            MaxHealthHeal.Instant(ctx, hero, node.Value(GemValue.HealPercent));
        };
    }

    protected override void BindLater(Hero hero, GemNode node, SimTime now)
    {
        if (node.Slot == AdrenalineRushSlot) BindAdrenalineRush(hero, node);
        if (node.Slot == RoguesResurgenceSlot) BindRogues(hero);
        if (node.Slot == BlessingOfTheVirtuosoSlot) BindVirtuoso(hero, node);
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
        _rush = NodeInSlot(AdrenalineRushSlot)?.Grants;
        _rushThreshold = NodeInSlot(AdrenalineRushSlot)?.Value(GemValue.HealthThreshold) ?? 0.0;
        _essence = NodeInSlot(BlessingOfTheVirtuosoSlot)?.Grants;
    }

    protected override void NodesChanged(Hero hero, IReadOnlyList<GemNode> before, SimTime? now)
    {
        SetRanks();
        if (now is { } time && _essence != null && before.All(n => n.Slot != BlessingOfTheVirtuosoSlot) && !hero.Auras.HasAura(hero.SpiritOfHeroismAura, time))
            hero.Auras.Apply(_essence, time);
    }

    protected override IEnumerable<StatModifier> StatEffects(GemNode node) => node.Slot switch
    {
        ThiefsAlacritySlot => [StatModifier.Add(StatType.HasteRating, node.Value(GemValue.HasteBonus))],
        FelineGraceSlot => [StatModifier.Add(StatType.Haste, node.Value(GemValue.HasteBonus))],
        _ => [],
    };
}
