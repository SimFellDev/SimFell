namespace FellowshipSim.Core.Customization.Gems;

/// <summary>The Ruby gem tree. Node values are from the game data (gem-ability records).</summary>
public class Ruby : Gem
{
    /// <summary>
    /// Unyielding Vitality: seconds between its heals. Game data: <c>period</c> 2 of effects 1932 and 1933, infinite effects of
    /// "You heal for 0.7% (2.1%) of your Maximum Health every 2 seconds while in combat". Each heal is
    /// <c>HealPercent</c> (rows <c>GemBonus.HealthRegenBonusInCombat.Small</c> and <c>.Medium.HealthRegenFactor</c>, 0.007 and 0.021)
    /// of max health. UNVERIFIED: the first tick at 2 s, the fight's whole length as "in combat", and no hasted period.
    /// </summary>
    public const double UnyieldingVitalitySeconds = 2.0;

    /// <summary>Unyielding Vitality's heal: game data effect 1932 (rank I).</summary>
    public const int UnyieldingVitalityEffectId = 1932;

    /// <summary>Unyielding Vitality - II's heal: game data effect 1933.</summary>
    public const int UnyieldingVitalityIIEffectId = 1933;

    /// <summary>
    /// Essence of the Conqueror's modifiers: DamageScale, HealScale and OutgoingAbsorptionMultiplier, each MultiplyCompound
    /// (effects 1951 and 1952, "Your Damage, Healing, and Absorbtion is increased by 5%" and 15%). Combat logs, the heals of
    /// Radiant Blast and Circle of Light over the engine's with DamageScale alone, 24 Vigour slices: 1.010 with no Essence
    /// (12,460 heals), 1.058 under 1951 (4,561) and 1.166 under 1952 (775).
    /// </summary>
    private static StatModifier[] Conqueror(double multiplier) =>
    [
        StatModifier.More(StatType.DamageScale, multiplier),
        StatModifier.More(StatType.HealScale, multiplier),
        StatModifier.More(StatType.OutgoingAbsorptionMultiplier, multiplier),
    ];

    public static readonly GemNode[] AllNodes =
    [
        new(296, 1, "Might of the Minotaur", 80, V(("PrimaryStatIncrease", 0.02), ("HealthThreshold", 0.8)),
            AuraDef.Effect("Might of the Minotaur", 1921, modifiers: StatModifier.More(StatType.PrimaryAttributeMultiplier, 1.02))),
        new(278, 2, "Champion's Heart", 150, V(("StaminaBonus", 6), ("PrimaryStatBonus", 2))),
        new(310, 3, "Unyielding Vitality", 220, V(("HealPercent", 0.007), ("Seconds", 2))),
        new(300, 4, "Titan's Blood", 300, V(("StaminaIncrease", 0.03))),
        new(330, 5, "Blessing of the Conqueror", 450, V(("DamageIncrease", 0.05)),
            AuraDef.Effect("Essence of the Conqueror", 1951, modifiers: Conqueror(1.05))),
        new(297, 6, "Might of the Minotaur - II", 600, V(("PrimaryStatIncrease", 0.06), ("HealthThreshold", 0.8)),
            AuraDef.Effect("Might of the Minotaur - II", 1922, modifiers: StatModifier.More(StatType.PrimaryAttributeMultiplier, 1.06))),
        new(279, 7, "Champion's Heart - II", 800, V(("StaminaBonus", 18), ("PrimaryStatBonus", 6))),
        new(311, 8, "Unyielding Vitality - II", 1000, V(("HealPercent", 0.021), ("Seconds", 2))),
        new(301, 9, "Titan's Blood - II", 1250, V(("StaminaIncrease", 0.09))),
        new(331, 10, "Blessing of the Conqueror - II", 1500, V(("DamageIncrease", 0.15)),
            AuraDef.Effect("Essence of the Conqueror - II", 1952, modifiers: Conqueror(1.15))),
    ];

    /// <summary>The auras of the situational nodes at both ranks: Might of the Minotaur and Blessing of the Conqueror.</summary>
    public static readonly IReadOnlyList<AuraDef> SituationalNodeAuras =
        AllNodes.Where(n => n.Slot is 1 or 5).Select(n => n.Grants!).ToArray();

    public override GemColor Color => GemColor.Ruby;
    protected override IReadOnlyList<GemNode> NodeTable => AllNodes;

    protected override bool BindNode(Hero hero, GemNode node)
    {
        switch (node.Slot)
        {
            case 1: // Might of the Minotaur: Main Stat while above a health threshold (situational: BindMight follows the hero's health).
                // Combat logs (Rime's combatantinfo in the 15 fights of docs/accuracy/rime-accuracy-v1.md): Intellect over (hero baseAttributes Intellect + gear Intellect +
                // Champion's Heart + Stoic's Teachings) is a lower ratio without Ruby (GWChJ8P7tn6fHgV3 #20, #22: Mote of
                // Creation, effect 3085), a higher one with node 296 (4Ln6PQZCRzc7Wpta #77, D1fBhVPkwYKXWbpr #1,
                // N18KtgP3rvpYGm24 #27, XNpG3AYWM8rq2zwx #19) and the highest with node 297 (NhBnFXmy3bJg9Cav #32, #33); the
                // aura's first logged event is its removal in every such fight, so it was up as the fight began.
                hero.SituationalAuras.Add(node.Grants!);
                BindMight(hero);
                return true;
            case 3: // Unyielding Vitality: heals a share of max health every 2 seconds.
                BindUnyielding(hero);
                return true;
            case 5: // Blessing of the Conqueror: damage while in combat with a boss (situational; a sim's fight may have none).
                hero.SituationalAuras.Add(node.Grants!);
                hero.BossAuras.Add(node.Grants!);
                return true;
            case 2: // Champion's Heart: flat Main Stat and Stamina.
                hero.Stats.PrimaryStat += node.Value("PrimaryStatBonus");
                hero.Stats.Stamina += node.Value("StaminaBonus");
                return true;
            case 4: // Titan's Blood: Stamina, and so max health (effects 1925 and 1926: Stamina Multiplicitive 1.03 and 1.09, infinite).
                hero.Stats.StaminaMultiplier *= 1.0 + node.Value("StaminaIncrease");
                return true;
            default:
                return true;
        }
    }

    private bool _mightBound, _unyieldingBound;

    /// <summary>
    /// Might of the Minotaur is up while the hero's health is above its threshold ("while you are above 80% health"). The hero's
    /// health crossing the threshold, up or down, applies or removes the aura of the active rank. A fight starts at full health with
    /// the aura on (<see cref="Hero.SituationalAuras"/>). A replay follows the log's events for it
    /// (<see cref="Hero.FollowsLog"/>), so a crossing of the replay's health changes nothing there.
    /// </summary>
    private void BindMight(Hero hero)
    {
        if (_mightBound) return;
        _mightBound = true;
        hero.OnHealthChanged += (before, ctx) =>
        {
            // A replay takes the aura from the log's events (Hero.FollowsLog).
            if (hero.FollowsLog) return;
            if (NodeInSlot(1) is not { Grants: { } aura } node || !hero.SituationalAuras.Contains(aura)) return;
            var health = ctx.HeroMember.Health;
            if (health.Max <= 0) return;
            double threshold = node.Value("HealthThreshold");
            bool was = before / health.Max > threshold, now = health.Current / health.Max > threshold;
            if (was == now) return;
            if (now) hero.Auras.Apply(aura, ctx.CurrentTime);
            else hero.Auras.Remove(aura, ctx.CurrentTime);
        };
    }

    /// <summary>
    /// Unyielding Vitality's heals, of the active rank, every 2 seconds on the grid of the fight's start. The ticks of a hero at full
    /// health restore nothing, so the chain (<see cref="GridChain"/>) starts at the hero's first health change.
    /// </summary>
    private void BindUnyielding(Hero hero)
    {
        if (_unyieldingBound) return;
        _unyieldingBound = true;
        var chain = new GridChain(hero, UnyieldingVitalitySeconds, (ctx, _) =>
        {
            if (NodeInSlot(3) is { } node) MaxHealthHeal.Instant(ctx, hero, node.Value("HealPercent"));
        }, "Unyielding Vitality", runsAtWindowStart: false);
        hero.OnHealthChanged += (_, ctx) =>
        {
            // A replay takes the heals from the log (Hero.FollowsLog).
            if (hero.FollowsLog) return;
            chain.Start(ctx);
        };
    }

    protected override void BindLater(Hero hero, GemNode node, SimTime now)
    {
        if (node.Slot == 1) BindMight(hero);
        if (node.Slot == 3) BindUnyielding(hero);
    }

    /// <summary>
    /// The situational auras follow the active nodes of slots 1 and 5 (a rank, or a node reached or lost in a fight, or back to the bound ones).
    /// In a fight a node's aura that was up passes to the slot's new rank, and one that was off stays off (<see cref="Gem.ChangePower"/>). Here a slot
    /// that had no node and now has its first (rank 0 to rank 1) gets its aura if it is Might of the Minotaur (always: health is not modeled).
    /// Blessing of the Conqueror stays off: the engine has no boss in combat to ask (TODO: turn it on against a boss once it does). A replay's log
    /// gives the same auras their events.
    /// </summary>
    protected override void NodesChanged(Hero hero, IReadOnlyList<GemNode> before, SimTime? now)
    {
        foreach (int slot in new[] { 1, 5 })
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
            // Might of the Minotaur is up above its health threshold: a node reached in a fight gives its aura by the hero's health now
            // (a crossing of the threshold after it is BindMight's).
            // TODO: Blessing of the Conqueror (slot 5) is up while an enemy in combat is a boss. It stays off here until the engine can tell a boss
            // (the boss flag of an enemy): then turn it on at rank 0 to rank 1 when one is in combat.
            // A replay that follows the log's auras gives it as a fight at full health did.
            if (slot == 1 && (hero.FollowsLog || hero.SimContext?.HeroMember.Health is not { } health || health.Max <= 0
                    || health.Current / health.Max > NodeInSlot(1)!.Value("HealthThreshold")))
                hero.Auras.Apply(hero.Register(next), time);
        }
    }

    /// <summary>
    /// A live power change moves Champion's Heart's Main Stat and Stamina and Titan's Blood's Stamina multiplier. Stamina is a
    /// factor on the Stamina part of max health (<see cref="Domain.Health.Max"/>): Champion's Heart's (S + bonus) / S, with S the
    /// Stamina without the bound node's bonus, and Titan's Blood's 1 + its increase. Combat logs: d1LvbCpBWXRM8Hcm fight 14, the
    /// Xavian player with no Ruby, has maxHitPoints 51,508 before Anomalous Residue: Ruby (effect 2706) and 54,531 at 3 stacks
    /// (Ruby 1,440: Champion's Heart - II and Titan's Blood - II).
    /// </summary>
    protected override IEnumerable<StatModifier> StatEffects(GemNode node) => node.Slot switch
    {
        2 => [StatModifier.Add(StatType.PrimaryAttribute, node.Value("PrimaryStatBonus")), .. ChampionsHeartStamina(node)],
        4 => [StatModifier.More(StatType.Stamina, 1.0 + node.Value("StaminaIncrease"))],
        _ => [],
    };

    private IEnumerable<StatModifier> ChampionsHeartStamina(GemNode node)
    {
        if (BoundHero is not { } hero) yield break;
        double without = hero.Stats.Stamina - (BaseNodeInSlot(2)?.Value("StaminaBonus") ?? 0.0);
        if (without > 0) yield return StatModifier.More(StatType.Stamina, (without + node.Value("StaminaBonus")) / without);
    }
}
