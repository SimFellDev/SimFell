namespace FellowshipSim.Core.Customization.Gems;

public class Amethyst : Gem
{
    /// <summary>
    /// Reaper's Reprieve: seconds between its heals. Game data: <c>period</c> 1.5 of effects 1930 and 1931 (<c>EffectType.Hot</c>,
    /// duration 18). Each heal is a share of max health, rows <c>GemBonus.HoTOnTouchedTargetDeath.Small</c> and <c>.Medium.HealPercentagePerTick</c>
    /// 0.01 and 0.03 (the node's HealPercent times the period over its Duration). UNVERIFIED: a period that Haste does not shorten,
    /// a new effect that replaces the running one, and the death of any enemy of the hero's as "an enemy that you dealt damage to".
    /// </summary>
    public const double ReapersReprieveSeconds = 1.5;

    /// <summary>
    /// Reaper's Reprieve's heal over time: game data effect 1930 (rank I), <c>EffectType.Hot</c>. A replay restores the log's heals
    /// of it (log ID 1001930).
    /// </summary>
    public const int ReapersReprieveEffectId = 1930;

    /// <summary>Reaper's Reprieve - II's heal over time: game data effect 1931, <c>EffectType.Hot</c>.</summary>
    public const int ReapersReprieveIIEffectId = 1931;

    public static readonly GemNode[] AllNodes =
    [
        new(531, 1, "Sealed Fate", 80, V(("HealthThreshold", 0.5), ("CritChanceBonus", 0.05))),
        new(284, 2, "Berserker's Zeal", 150, V(("StaminaBonus", 4), ("CritBonus", 8))),
        new(306, 3, "Reaper's Reprieve", 220, V(("HealPercent", 0.12), ("Duration", 18))),
        new(332, 4, "Killer Instinct", 300, V(("CritChanceBonus", 0.02))),
        new(334, 5, "Blessing of the Deathdealer", 450, V(("CritPowerBonus", 0.02))),
        new(532, 6, "Sealed Fate - II", 600, V(("HealthThreshold", 0.5), ("CritChanceBonus", 0.15))),
        new(285, 7, "Berserker's Zeal - II", 800, V(("StaminaBonus", 12), ("CritBonus", 24))),
        new(307, 8, "Reaper's Reprieve - II", 1000, V(("HealPercent", 0.36), ("Duration", 18))),
        new(333, 9, "Killer Instinct - II", 1250, V(("CritChanceBonus", 0.06))),
        new(335, 10, "Blessing of the Deathdealer - II", 1500, V(("CritPowerBonus", 0.06))),
    ];

    public override GemColor Color => GemColor.Amethyst;
    protected override IReadOnlyList<GemNode> NodeTable => AllNodes;

    protected override bool BindNode(Hero hero, GemNode node)
    {
        switch (node.Slot)
        {
            case 1: // Sealed Fate: extra crit chance against characters above a health threshold.
                BindSealedFate(hero, node);
                return true;
            case 2: // Berserker's Zeal: flat Stamina and Crit rating.
                hero.Stats.CritRating += node.Value("CritBonus");
                hero.Stats.Stamina += node.Value("StaminaBonus");
                return true;
            case 4: // Killer Instinct: crit chance.
                hero.Stats.BonusCritChance += node.Value("CritChanceBonus");
                return true;
            case 5: // Blessing of the Deathdealer: critical strikes do more damage.
                hero.PassiveAuras.Add(AuraDef.Internal(node.Name, 0, 1,
                    StatModifier.More(StatType.CritMultiplier, 1.0 + node.Value("CritPowerBonus"))));
                return true;
            case 3: // Reaper's Reprieve: each defeated enemy starts a heal over time of max health.
                BindReapersReprieve(hero);
                return true;
            default:
                return true;
        }
    }

    private bool _reprieveBound, _healthInPlay;
    private SimTime? _reprieveStart;
    private double _reprieveTick, _reprieveSeconds;
    private readonly List<ScheduledEvent> _reprieveTicks = new();

    /// <summary>
    /// A defeated enemy starts the heal over time at that moment (a new one replaces the one running). The ticks of a hero at full
    /// health restore nothing, and every event on the queue is a decision point of the hero's action list, so the ticks go on the
    /// queue from the hero's first health change on, each at its time from the start.
    /// </summary>
    private void BindReapersReprieve(Hero hero)
    {
        if (_reprieveBound) return;
        _reprieveBound = true;
        hero.FightBegun += _ =>
        {
            _reprieveStart = null;
            _healthInPlay = false;
            _reprieveTicks.Clear();
        };
        hero.OnEnemyDefeated += (ctx, _) =>
        {
            if (NodeInSlot(3) is not { } node) return;
            foreach (var tick in _reprieveTicks) tick.Cancel();
            _reprieveTicks.Clear();
            _reprieveStart = ctx.CurrentTime;
            _reprieveSeconds = node.Value("Duration");
            _reprieveTick = node.Value("HealPercent") * ReapersReprieveSeconds / _reprieveSeconds;
            if (_healthInPlay) ScheduleReprieveTicks(hero, ctx);
        };
        hero.OnHealthChanged += (before, ctx) =>
        {
            // A replay takes the heals from the log (Hero.FollowsLog): its health puts them in play at a revive alone (a change
            // from 0), as a replay did before it replayed the hits.
            if (_healthInPlay || (hero.FollowsLog && before > 0)) return;
            _healthInPlay = true;
            if (_reprieveStart != null) ScheduleReprieveTicks(hero, ctx);
        };
    }

    private void ScheduleReprieveTicks(Hero hero, SimulationContext ctx)
    {
        double share = _reprieveTick;
        int ticks = (int)Math.Floor((_reprieveSeconds + 1e-6) / ReapersReprieveSeconds);
        for (int k = 1; k <= ticks; k++)
        {
            var at = _reprieveStart!.Value + SimTime.FromSeconds(k * ReapersReprieveSeconds);
            if (at < ctx.CurrentTime) continue;
            _reprieveTicks.Add(ctx.ScheduleAt(at, c => MaxHealthHeal.Instant(c, hero, share), "Reaper's Reprieve"));
        }
    }

    // Sealed Fate of the active rank (none: no bonus).
    private double _sealedFateThreshold, _sealedFateBonus;

    private void BindSealedFate(Hero hero, GemNode node)
    {
        SetSealedFate(node);
        hero.TargetCritChanceBonuses.Add((target, _) => target.HealthFraction > _sealedFateThreshold ? _sealedFateBonus : 0.0);
    }

    private void SetSealedFate(GemNode? node)
    {
        _sealedFateThreshold = node?.Value("HealthThreshold") ?? 1.0;
        _sealedFateBonus = node?.Value("CritChanceBonus") ?? 0.0;
    }

    protected override void BindLater(Hero hero, GemNode node, SimTime now)
    {
        if (node.Slot == 1) BindSealedFate(hero, node);
        if (node.Slot == 3) BindReapersReprieve(hero);
    }

    protected override void NodesChanged(Hero hero, IReadOnlyList<GemNode> before, SimTime? now) => SetSealedFate(NodeInSlot(1));

    protected override IEnumerable<StatModifier> StatEffects(GemNode node) => node.Slot switch
    {
        2 => [StatModifier.Add(StatType.CritRating, node.Value("CritBonus"))],
        4 => [StatModifier.Add(StatType.CritChance, node.Value("CritChanceBonus"))],
        5 => [StatModifier.More(StatType.CritMultiplier, 1.0 + node.Value("CritPowerBonus"))],
        _ => [],
    };
}
