namespace FellowshipSim.Core.Customization.Gems;

public class Diamond : Gem
{
    public const int HarmoniousSoulSlot = 1;
    public const int StoicsTeachingsSlot = 2;
    public const int TranquilResolveSlot = 3;
    public const int AncientsWisdomSlot = 4;
    public const int BlessingOfTheArtisanSlot = 5;

    public const double HarmoniousSoulSeconds = 5.0;
    public const double HarmoniousSoulStatPerStack = 0.006;
    public const int HarmoniousSoulSmallEffectId = 1959;
    public const int HarmoniousSoulMediumEffectId = 1960;
    public const int AncientsWisdomEffectId = 1917;
    public const int AncientsWisdomIIEffectId = 1918;

    public static readonly AuraDef HarmoniousSoulSmall = HarmoniousSoulAura("Harmounious Soul - Small", HarmoniousSoulSmallEffectId, 4);

    public static readonly AuraDef HarmoniousSoulMedium = HarmoniousSoulAura("Harmounious Soul - Medium", HarmoniousSoulMediumEffectId, 12);

    private static AuraDef HarmoniousSoulAura(string name, int effectId, int maxStacks) =>
        AuraDef.Effect(name, effectId, HarmoniousSoulSeconds, maxStacks,
            StatModifier.Add(StatType.CritChance, HarmoniousSoulStatPerStack),
            StatModifier.Add(StatType.Haste, HarmoniousSoulStatPerStack),
            StatModifier.Add(StatType.Expertise, HarmoniousSoulStatPerStack),
            StatModifier.Add(StatType.Spirit, HarmoniousSoulStatPerStack)) with { ExpiryRemovesOneStack = true };

    public const double TranquilResolveSeconds = 6.0;

    public const double TranquilResolveCooldownSeconds = 20.0;

    public static readonly AuraDef TranquilResolveCooldown = AuraDef.Internal("Tranquil Resolve cooldown", TranquilResolveCooldownSeconds);

    private static AuraDef TranquilResolveAura(string name, int effectId, double reduction) =>
        AuraDef.Effect(name, effectId, TranquilResolveSeconds, 1, StatModifier.More(StatType.MagicalIncomingDamageMultiplier, 1.0 - reduction));

    public static double StoicsTeachingsArmorAt(double power) =>
        ((Diamond)Create(GemColor.Diamond)).ActiveNodesAt(power).FirstOrDefault(n => n.Slot == StoicsTeachingsSlot)?.Value(GemValue.ArmorBonus) ?? 0.0;

    public static readonly GemNode[] AllNodes =
    [
        new(338, HarmoniousSoulSlot, "Harmonious Soul", 80, NodeValues(new(GemValue.StatBonus, HarmoniousSoulStatPerStack), new(GemValue.Duration, HarmoniousSoulSeconds), new(GemValue.MaxStacks, 4), new(GemValue.StackLoss, 1))),
        new(298, StoicsTeachingsSlot, "Stoic's Teachings", 150, NodeValues(new(GemValue.ArmorBonus, 40), new(GemValue.PrimaryStatBonus, 4))),
        new(302, TranquilResolveSlot, "Tranquil Resolve", 220, NodeValues(new(GemValue.DamageReduction, 0.08), new(GemValue.Duration, TranquilResolveSeconds), new(GemValue.Cooldown, TranquilResolveCooldownSeconds)),
            TranquilResolveAura("Tranquil Resolve", 1927, 0.08)),
        new(292, AncientsWisdomSlot, "Ancient's Wisdom", 300, NodeValues(new GemNodeValue(GemValue.PrimaryStatBonus, 1.02))),
        new(290, BlessingOfTheArtisanSlot, "Blessing of the Artisan", 450, NodeValues(new GemNodeValue(GemValue.CooldownReduction, 0.08))),
        new(339, HarmoniousSoulSlot + SlotsPerRank, "Harmonious Soul - II", 600, NodeValues(new(GemValue.StatBonus, HarmoniousSoulStatPerStack), new(GemValue.Duration, HarmoniousSoulSeconds), new(GemValue.MaxStacks, 12), new(GemValue.StackLoss, 1))),
        new(299, StoicsTeachingsSlot + SlotsPerRank, "Stoic's Teachings - II", 800, NodeValues(new(GemValue.ArmorBonus, 120), new(GemValue.PrimaryStatBonus, 12))),
        new(303, TranquilResolveSlot + SlotsPerRank, "Tranquil Resolve - II", 1000, NodeValues(new(GemValue.DamageReduction, 0.24), new(GemValue.Duration, TranquilResolveSeconds), new(GemValue.Cooldown, TranquilResolveCooldownSeconds)),
            TranquilResolveAura("Tranquil Resolve - II", 1928, 0.24)),
        new(293, AncientsWisdomSlot + SlotsPerRank, "Ancient's Wisdom - II", 1250, NodeValues(new GemNodeValue(GemValue.PrimaryStatBonus, 1.06))),
        new(291, BlessingOfTheArtisanSlot + SlotsPerRank, "Blessing of the Artisan - II", 1500, NodeValues(new GemNodeValue(GemValue.CooldownReduction, 0.24))),
    ];

    public static readonly IReadOnlyList<AuraDef> TranquilResolveAuras = AllNodes.Where(n => n.Slot == TranquilResolveSlot).Select(n => n.Grants!).ToArray();

    public override GemColor Color => GemColor.Diamond;
    protected override IReadOnlyList<GemNode> NodeTable => AllNodes;

    public AuraDef? HarmoniousSoul { get; private set; }

    protected override bool BindNode(Hero hero, GemNode node)
    {
        switch (node.Slot)
        {
            case HarmoniousSoulSlot:
                BindHarmoniousSoul(hero, node);
                return true;
            case StoicsTeachingsSlot:
                hero.Stats.PrimaryStat += node.Value(GemValue.PrimaryStatBonus);
                return true;
            case TranquilResolveSlot:
                BindTranquilResolve(hero);
                return true;
            case AncientsWisdomSlot:
                hero.PassiveAuras.Add(hero.Register(AuraDef.Effect(node.Name, node.IsRankTwo ? AncientsWisdomIIEffectId : AncientsWisdomEffectId, modifiers: StatModifier.More(StatType.PrimaryAttributeMultiplier, node.Value(GemValue.PrimaryStatBonus)))));
                return true;
            default:
                return true;
        }
    }

    private bool _tranquilBound;

    private void BindTranquilResolve(Hero hero)
    {
        if (_tranquilBound) return;
        _tranquilBound = true;
        hero.OnDamageTaken += (taken, hit, ctx) =>
        {
            if (NodeInSlot(TranquilResolveSlot)?.Grants is not { } aura || hit.School != DamageSchool.Magic
                || taken.Outcome is IncomingHitOutcome.Miss or IncomingHitOutcome.Dodge or IncomingHitOutcome.Parry) return;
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
        if (node.Slot == HarmoniousSoulSlot) BindHarmoniousSoul(hero, node);
        if (node.Slot == TranquilResolveSlot) BindTranquilResolve(hero);
    }

    protected override void NodesChanged(Hero hero, IReadOnlyList<GemNode> before, SimTime? now)
    {
        var old = HarmoniousSoul;
        HarmoniousSoul = NodeInSlot(HarmoniousSoulSlot) is { } node ? hero.Register(SoulOf(node)) : null;
        if (now is not { } time || old == null || old == HarmoniousSoul || hero.Auras.Get(old, time) is not { } active) return;
        var stacks = active.Stacks;
        hero.Auras.Remove(old, time);
        if (HarmoniousSoul is { } soul) hero.Auras.Apply(soul, time, setStacks: Math.Min(stacks, soul.MaxStacks));
    }

    protected override IEnumerable<StatModifier> StatEffects(GemNode node) => node.Slot switch
    {
        StoicsTeachingsSlot => [StatModifier.Add(StatType.PrimaryAttribute, node.Value(GemValue.PrimaryStatBonus)), StatModifier.Add(StatType.Armor, node.Value(GemValue.ArmorBonus))],
        AncientsWisdomSlot => [StatModifier.More(StatType.PrimaryAttributeMultiplier, node.Value(GemValue.PrimaryStatBonus))],
        _ => [],
    };
}
