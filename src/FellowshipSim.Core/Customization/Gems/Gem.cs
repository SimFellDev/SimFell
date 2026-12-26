using FellowshipSim.Core.Dungeons.Affixes;
using FellowshipSim.Core.Overrides;

namespace FellowshipSim.Core.Customization.Gems;

public enum GemColor
{
    Ruby,
    Amethyst,
    Topaz,
    Emerald,
    Sapphire,
    Diamond
}

public sealed record GemNode(int Id, int Node, string Name, double RequiredPower, IReadOnlyDictionary<GemValue, double> Values,
    Func<IReadOnlyDictionary<GemValue, double>, AuraDef>? GrantOf = null)
{
    public AuraDef? Grants { get; } = GrantOf?.Invoke(Values) is { } aura
        ? Values.TryGetValue(GemValue.Duration, out var seconds) ? aura.Lasting(seconds) : aura
        : null;

    public int Slot => (Node - 1) % Gem.SlotsPerRank + 1;
    public bool IsRankTwo => Node > Gem.SlotsPerRank;
    public double Value(GemValue key) => Values.TryGetValue(key, out var value) ? value : throw new KeyNotFoundException($"Gem node {Name} has no value {key}");

    internal GemNode WithValues(IReadOnlyDictionary<GemValue, double> values) => new(Id, Node, Name, RequiredPower, values, GrantOf);
}

public abstract class Gem
{
    public const int ActiveGemNodes = 5;

    public const int SlotsPerRank = 5;

    public const double MultiplyAdditiveInverseSum = 2.0;

    public const double OvercapPower = 1500;
    public const double OvercapBonusPerPower = 0.00005;

    public abstract GemColor Color { get; }
    public double Power { get; set; }

    public static Gem Create(GemColor color) => color switch
    {
        GemColor.Emerald => new Emerald(),
        GemColor.Ruby => new Ruby(),
        GemColor.Amethyst => new Amethyst(),
        GemColor.Topaz => new Topaz(),
        GemColor.Sapphire => new Sapphire(),
        _ => new Diamond(),
    };

    public double BasePower { get; private set; }

    protected abstract IReadOnlyList<GemNode> CompiledNodes { get; }

    private IReadOnlyList<GemNode> NodeTable { get => field ?? CompiledNodes; set; }

    public IReadOnlyList<GemNode> Tree => NodeTable;

    public int LevelAt(double power) => NodeTable.Count(node => Math.Floor(power) >= node.RequiredPower);

    public IReadOnlyList<GemNode> Nodes { get; private set; } = Array.Empty<GemNode>();

    public List<GemNode> UnmodeledNodes { get; } = [];

    private Hero? _hero;
    private IReadOnlyList<GemNode> _baseNodes = Array.Empty<GemNode>();

    protected Hero? BoundHero => _hero;

    protected GemNode? BaseNodeInSlot(int slot) => _baseNodes.FirstOrDefault(n => n.Slot == slot);
    private readonly HashSet<int> _boundSlots = new();
    private AuraDef? _liveStats;

    public void Bind(Hero hero)
    {
        _hero = hero;
        NodeTable = hero.Tunings.Of<GemTuning>().NodesOf(CompiledNodes);
        BasePower = Power;
        Nodes = _baseNodes = ActiveNodesAt(Power);
        if (!ReferenceEquals(hero.Tunings, Tunings.Default)) NoteNodes(hero);
        foreach (var node in Nodes)
        {
            _boundSlots.Add(node.Slot);
            if (!BindNode(hero, node)) UnmodeledNodes.Add(node);
            else if (node.Grants != null) hero.Register(node.Grants);
        }
    }

    private void NoteNodes(Hero hero)
    {
        if (Power <= 0) return;
        var most = Math.Floor(Power + AnomalousOrbs.MostResiduePower(hero));
        foreach (var node in Nodes.Concat(NodeTable.Where(node => node.RequiredPower > Power && node.RequiredPower <= most))) hero.Tunings.NoteGemNode(node);
    }

    public IReadOnlyList<GemNode> ActiveNodesAt(double power)
    {
        var whole = (int)power;
        var active = new List<GemNode>();
        for (var i = NodeTable.Count - 1; i >= 0 && active.Count < ActiveGemNodes; i--)
        {
            if (whole >= NodeTable[i].RequiredPower) active.Add(NodeTable[i]);
        }
        return active.OrderBy(n => n.Slot).ToList();
    }

    public void ChangePower(double power, SimTime now)
    {
        var hero = _hero ?? throw new InvalidOperationException("The gem is not bound.");
        var before = Nodes;
        Power = power;
        var after = ActiveNodesAt(power);
        if (!after.SequenceEqual(before))
        {
            Nodes = after;
            foreach (var node in after)
            {
                if (node.Grants != null) hero.Register(node.Grants);
                if (_boundSlots.Add(node.Slot)) BindLater(hero, node, now);
            }
            for (var slot = 1; slot <= SlotsPerRank; slot++)
            {
                var old = before.FirstOrDefault(n => n.Slot == slot);
                var next = after.FirstOrDefault(n => n.Slot == slot);
                if (old != next) SwapGrant(hero, old, next, now);
            }
            NodesChanged(hero, before, now);
        }
        else
        {
            after = before;
        }

        var modifiers = new List<StatModifier>();
        foreach (var node in after.Except(_baseNodes)) modifiers.AddRange(StatEffects(node));
        foreach (var node in _baseNodes.Except(after)) modifiers.AddRange(StatEffects(node).Select(Inverse));
        var overcap = Math.Max(0.0, power - OvercapPower) - Math.Max(0.0, BasePower - OvercapPower);
        if (overcap != 0.0)
        {
            modifiers.Add(StatModifier.Increased(StatType.PrimaryAttributeMultiplier, 1.0 + OvercapBonusPerPower * overcap));
            modifiers.Add(StatModifier.Increased(StatType.Stamina, 1.0 + OvercapBonusPerPower * overcap));
        }
        if (_liveStats != null) hero.Auras.Remove(_liveStats, now);
        _liveStats = modifiers.Count == 0 ? null : AuraDef.Internal($"{Color} gem power", 0, 1, modifiers.ToArray());
        if (_liveStats != null) hero.Auras.Apply(_liveStats, now);
    }

    public void ResetLive()
    {
        if (_hero == null || (Nodes == _baseNodes && _liveStats == null && Power == BasePower)) return;
        var before = Nodes;
        Power = BasePower;
        Nodes = _baseNodes;
        _liveStats = null;
        if (before != _baseNodes) NodesChanged(_hero, before, null);
    }

    private static StatModifier Inverse(StatModifier modifier) => modifier.Operation switch
    {
        ModifierOp.Additive => modifier with { Value = -modifier.Value },
        ModifierOp.MultiplyAdditive => modifier with { Value = MultiplyAdditiveInverseSum - modifier.Value },
        _ => modifier with { Value = 1.0 / modifier.Value },
    };

    private static void SwapGrant(Hero hero, GemNode? old, GemNode? next, SimTime now)
    {
        if (old?.Grants is not { } oldAura || hero.Auras.Get(oldAura, now) is not { } active) return;
        var stacks = active.Stacks;
        hero.Auras.Remove(oldAura, now);
        if (next?.Grants is { } nextAura) hero.Auras.Apply(nextAura, now, setStacks: Math.Min(stacks, nextAura.MaxStacks));
    }

    protected abstract bool BindNode(Hero hero, GemNode node);

    protected virtual void BindLater(Hero hero, GemNode node, SimTime now) { }

    protected virtual IEnumerable<StatModifier> StatEffects(GemNode node) => [];

    protected virtual void NodesChanged(Hero hero, IReadOnlyList<GemNode> before, SimTime? now) { }

    public GemNode? NodeInSlot(int slot)
    {
        var nodes = Nodes;
        for (var i = 0; i < nodes.Count; i++)
        {
            if (nodes[i].Slot == slot) return nodes[i];
        }
        return null;
    }

    protected static Dictionary<GemValue, double> NodeValues(params GemNodeValue[] values) => values.ToDictionary(nodeValue => nodeValue.Value, nodeValue => nodeValue.Amount);
}
