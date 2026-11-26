namespace FellowshipSim.Core.Customization.Gems;

/// <summary>The Diamond gem tree. Node values are from the game data (gem-ability records).</summary>
public class Diamond : Gem
{
    public const double HarmoniousSoulSeconds = 5.0;
    public const double HarmoniousSoulStatPerStack = 0.006;
    public const int HarmoniousSoulSmallEffectId = 1959;
    public const int HarmoniousSoulMediumEffectId = 1960;

    /// <summary>
    /// Effect 1959 "Harmounious Soul - Small" (the game's spelling), applied by node 338's ability 1930: Critical
    /// Strike, Haste, Expertise and Spirit per stack (modifiers CritChance, Haste, Expertise and Spirit, Additive
    /// <see cref="HarmoniousSoulStatPerStack"/>), for <see cref="HarmoniousSoulSeconds"/>. When its duration expires it loses one
    /// stack. Combat logs (4Ln6PQZCRzc7Wpta fight 78, Rzg1nQNHpm2fhYtB fight 23): each loss restarts the duration.
    /// </summary>
    public static readonly AuraDef HarmoniousSoulSmall = HarmoniousSoulAura("Harmounious Soul - Small", HarmoniousSoulSmallEffectId, 4);

    /// <summary>Effect 1960 "Harmounious Soul - Medium", applied by node 339's ability 1931: as 1959 with more stacks.</summary>
    public static readonly AuraDef HarmoniousSoulMedium = HarmoniousSoulAura("Harmounious Soul - Medium", HarmoniousSoulMediumEffectId, 12);

    private static AuraDef HarmoniousSoulAura(string name, int effectId, int maxStacks) =>
        AuraDef.Effect(name, effectId, HarmoniousSoulSeconds, maxStacks,
            StatModifier.Add(StatType.CritChance, HarmoniousSoulStatPerStack),
            StatModifier.Add(StatType.Haste, HarmoniousSoulStatPerStack),
            StatModifier.Add(StatType.Expertise, HarmoniousSoulStatPerStack),
            StatModifier.Add(StatType.Spirit, HarmoniousSoulStatPerStack)) with { ExpiryRemovesOneStack = true };

    /// <summary>Tranquil Resolve: seconds its aura lasts. Game data: <c>duration</c> 6 of effects 1927 and 1928.</summary>
    public const double TranquilResolveSeconds = 6.0;

    /// <summary>
    /// Tranquil Resolve: seconds before it can occur again. Gem ability 302 and 303: "This effect cannot occur more than once
    /// every 20 seconds". UNVERIFIED: the 20 s runs from the aura's application, and any landed Magic hit triggers it.
    /// </summary>
    public const double TranquilResolveCooldownSeconds = 20.0;

    /// <summary>
    /// The marker of Tranquil Resolve's 20 s lockout, on the hero from the trigger.
    /// </summary>
    public static readonly AuraDef TranquilResolveCooldown = AuraDef.Internal("Tranquil Resolve cooldown", TranquilResolveCooldownSeconds);

    /// <summary>
    /// Effects 1927 and 1928: MagicalIncomingDamageMultiplier MultiplyCompound 0.92 and 0.76 (1 − the node's DamageReduction), for
    /// <see cref="TranquilResolveSeconds"/>. Game data: effect 1927 and 1928 modifiers, UNVERIFIED by a log.
    /// </summary>
    private static AuraDef TranquilResolveAura(string name, int effectId, double reduction) =>
        AuraDef.Effect(name, effectId, TranquilResolveSeconds, 1, StatModifier.More(StatType.MagicalIncomingDamageMultiplier, 1.0 - reduction));

    /// <summary>
    /// Stoic's Teachings' Armor at gem power <paramref name="power"/> (the active node of slot 2; 0 below 150). Game data: effects
    /// 1923 and 1924, Armor Additive 40 and 120. A combatantinfo's <c>armor</c> includes it (combat logs, the 56 whole-fight
    /// files: of 103 players with the node 77 have exactly the gear's Armor once it is taken off and none has less;
    /// <c>StoicsTeachingsLogTests</c>).
    /// </summary>
    public static double StoicsTeachingsArmorAt(double power) =>
        ((Diamond)Create(GemColor.Diamond)).ActiveNodesAt(power).FirstOrDefault(n => n.Slot == 2)?.Value("ArmorBonus") ?? 0.0;

    public static readonly GemNode[] AllNodes =
    [
        new(338, 1, "Harmonious Soul", 80, V(("StatBonus", HarmoniousSoulStatPerStack), ("Duration", HarmoniousSoulSeconds), ("MaxStacks", 4), ("StackLoss", 1))),
        new(298, 2, "Stoic's Teachings", 150, V(("ArmorBonus", 40), ("PrimaryStatBonus", 4))),
        new(302, 3, "Tranquil Resolve", 220, V(("DamageReduction", 0.08), ("Duration", TranquilResolveSeconds), ("Cooldown", TranquilResolveCooldownSeconds)),
            TranquilResolveAura("Tranquil Resolve", 1927, 0.08)),
        new(292, 4, "Ancient's Wisdom", 300, V(("PrimaryStatBonus", 1.02))),
        new(290, 5, "Blessing of the Artisan", 450, V(("CooldownReduction", 0.08))),
        new(339, 6, "Harmonious Soul - II", 600, V(("StatBonus", HarmoniousSoulStatPerStack), ("Duration", HarmoniousSoulSeconds), ("MaxStacks", 12), ("StackLoss", 1))),
        new(299, 7, "Stoic's Teachings - II", 800, V(("ArmorBonus", 120), ("PrimaryStatBonus", 12))),
        new(303, 8, "Tranquil Resolve - II", 1000, V(("DamageReduction", 0.24), ("Duration", TranquilResolveSeconds), ("Cooldown", TranquilResolveCooldownSeconds)),
            TranquilResolveAura("Tranquil Resolve - II", 1928, 0.24)),
        new(293, 9, "Ancient's Wisdom - II", 1250, V(("PrimaryStatBonus", 1.06))),
        new(291, 10, "Blessing of the Artisan - II", 1500, V(("CooldownReduction", 0.24))),
    ];

    public override GemColor Color => GemColor.Diamond;
    protected override IReadOnlyList<GemNode> NodeTable => AllNodes;

    /// <summary>The Harmonious Soul buff of the unlocked rank, if modeled (Diamond Strike reads its stacks).</summary>
    public AuraDef? HarmoniousSoul { get; private set; }

    protected override bool BindNode(Hero hero, GemNode node)
    {
        switch (node.Slot)
        {
            case 1: // Harmonious Soul: "Each time an enemy you are in combat with is defeated, you gain Critical Strike,
                    // Haste, Expertise and Spirit for a duration, stacking up to a maximum. When the duration of
                    // Harmonious Soul expires, you lose a stack."
                BindHarmoniousSoul(hero, node);
                return true;
            case 2: // Stoic's Teachings: flat Main Stat and Armor.
                // The Armor is in the build's Armor already (a log's combatantinfo armor has it, see StoicsTeachingsArmorAt), and Helena's
                // damage reads Stats.Armor: a live power change moves it through StatEffects.
                hero.Stats.PrimaryStat += node.Value("PrimaryStatBonus");
                return true;
            case 3: // Tranquil Resolve: a landed Magic hit gives its aura, at most once every 20 seconds.
                BindTranquilResolve(hero);
                return true;
            case 4: // Ancient's Wisdom: Main Stat.
                // Not a node's Grants: a live power change moves its Main Stat through StatEffects, and a swapped grant would count twice.
                hero.PassiveAuras.Add(hero.Register(AuraDef.Effect(node.Name, node.IsRankTwo ? 1918 : 1917, modifiers: StatModifier.More(StatType.PrimaryAttributeMultiplier, node.Value("PrimaryStatBonus")))));
                return true;
            default: // Blessing of the Artisan (Relic cooldowns) does not affect damage.
                return true;
        }
    }

    private bool _tranquilBound;

    /// <summary>
    /// "When you take Magic Damage you gain Tranquil Resolve". The aura of the active rank goes on after a Magic hit that landed
    /// (the hit itself is unreduced) and the lockout starts with it.
    /// </summary>
    private void BindTranquilResolve(Hero hero)
    {
        if (_tranquilBound) return;
        _tranquilBound = true;
        hero.OnDamageTaken += (taken, hit, ctx) =>
        {
            if (NodeInSlot(3)?.Grants is not { } aura || hit.School != DamageSchool.Magic
                || taken.Outcome is IncomingHitOutcome.Miss or IncomingHitOutcome.Dodge or IncomingHitOutcome.Parry) return;
            // A replay takes the aura from the log's events (Hero.FollowsLog).
            if (hero.FollowsLog) return;
            var now = ctx.CurrentTime;
            if (hero.Auras.HasAura(TranquilResolveCooldown, now)) return;
            hero.Auras.Apply(TranquilResolveCooldown, now);
            hero.Auras.Apply(aura, now);
        };
    }

    private static AuraDef SoulOf(GemNode node) => node.IsRankTwo ? HarmoniousSoulMedium : HarmoniousSoulSmall;

    private void BindHarmoniousSoul(Hero hero, GemNode node)
    {
        HarmoniousSoul = hero.Register(SoulOf(node));
        hero.OnEnemyDefeated += (ctx, _) =>
        {
            if (HarmoniousSoul is { } soul) hero.Auras.Apply(soul, ctx.CurrentTime);
        };
    }

    protected override void BindLater(Hero hero, GemNode node, SimTime now)
    {
        if (node.Slot == 1) BindHarmoniousSoul(hero, node);
        if (node.Slot == 3) BindTranquilResolve(hero);
    }

    /// <summary>The rank II Harmonious Soul takes over the stacks of the rank I one (the log's 1960 gains its stacks at once).</summary>
    protected override void NodesChanged(Hero hero, IReadOnlyList<GemNode> before, SimTime? now)
    {
        var old = HarmoniousSoul;
        HarmoniousSoul = NodeInSlot(1) is { } node ? hero.Register(SoulOf(node)) : null;
        if (now is not { } time || old == null || old == HarmoniousSoul || hero.Auras.Get(old, time) is not { } active) return;
        int stacks = active.Stacks;
        hero.Auras.Remove(old, time);
        if (HarmoniousSoul is { } soul) hero.Auras.Apply(soul, time, setStacks: Math.Min(stacks, soul.MaxStacks));
    }

    protected override IEnumerable<StatModifier> StatEffects(GemNode node) => node.Slot switch
    {
        2 => [StatModifier.Add(StatType.PrimaryAttribute, node.Value("PrimaryStatBonus")), StatModifier.Add(StatType.Armor, node.Value("ArmorBonus"))],
        4 => [StatModifier.More(StatType.PrimaryAttributeMultiplier, node.Value("PrimaryStatBonus"))],
        _ => [],
    };
}
