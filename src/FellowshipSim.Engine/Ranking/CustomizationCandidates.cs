using FellowshipSim.Core;
using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Customization.RelicPassives;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

public sealed class CustomizationCandidates
{
    public const int MostBonusesMoved = 4;

    private readonly record struct Swap(Modifier? Removed, Modifier Added);

    private readonly record struct EstimatedSwap(Swap Swap, double Estimate);

    private readonly record struct SwapFit(EnchantSlot? Removed, bool LastRemoved, EnchantSlot Added, bool FirstAdded);

    private readonly CharacterBuild _build;
    private readonly CustomizationOptions _options;
    private readonly GearCapacity _capacity;
    private readonly IReadOnlyDictionary<Modifier, int> _worn;
    private readonly IReadOnlyDictionary<Modifier, int> _most;
    private readonly IReadOnlyDictionary<Modifier, double> _values;
    private readonly Dictionary<SwapFit, bool> _fits = [];

    private CustomizationCandidates(CharacterBuild build, CustomizationOptions options, IReadOnlyDictionary<Modifier, double> values)
    {
        _build = build;
        _options = options;
        _values = values;
        _capacity = GearCapacity.Of(build);
        _worn = new BuildModifiers(build).All();
        _most = BuildModifiers.Options(build.Hero);
    }

    public static bool HasUnsourcedGemPower(CharacterBuild build) => !build.HasGemSources && build.GemPower.Count > 0;

    public static IReadOnlyList<BuildChange> Of(CharacterBuild build, CustomizationOptions options, IReadOnlyDictionary<Modifier, double> values)
    {
        var candidates = new CustomizationCandidates(build, options, values);
        return [.. candidates.ModifierChanges(), .. candidates.GemChanges(), .. candidates.ProtectiveEnchantChanges()];
    }

    private bool Changes(CustomizationKind kind) =>
        _options.Kinds.Contains(kind) && (kind is not (CustomizationKind.Gems or CustomizationKind.GemPower) || !HasUnsourcedGemPower(_build));

    private bool Changes(Modifier modifier) => Changes(CustomizationKinds.Of(modifier.Kind));

    private IEnumerable<BuildChange> ModifierChanges()
    {
        var moves = Changes(CustomizationKind.GemPower) ? GemPowerMoves() : [];
        var single = moves.Where(m => m is [{ Count: -1 } removed, { Count: 1 } added]).Select(m => new Swap(m[0].Modifier, m[1].Modifier)).ToHashSet();
        var removed = _worn.Keys.Where(Changes).Select(m => (Modifier?)m).Append(null).ToList();
        var added = _most.Where(o => Changes(o.Key) && _worn.GetValueOrDefault(o.Key) < o.Value).Select(o => o.Key).ToList();
        var estimated = removed.SelectMany(r => added.Where(a => a != r).Select(a => new Swap(r, a)))
            .Select(s => new EstimatedSwap(s, _values.GetValueOrDefault(s.Added) - (s.Removed is { } modifier ? _values.GetValueOrDefault(modifier) : 0)))
            .OrderByDescending(s => s.Estimate).Select(s => s.Swap).Where(s => !single.Contains(s));
        var highest = estimated.Where(Fits).Take(_options.MostEstimates).ToList();
        var bestOfOtherKinds = estimated.GroupBy(s => s.Added.Kind).Where(k => highest.All(s => s.Added.Kind != k.Key))
            .Select(k => k.Where(Fits).Select(s => (Swap?)s).FirstOrDefault()).OfType<Swap>();
        return highest.Concat(bestOfOtherKinds)
            .Select(IReadOnlyList<ModifierChange> (s) => s.Removed is { } modifier ? [new(modifier, -1), new(s.Added, 1)] : [new(s.Added, 1)])
            .Concat(moves).Select(m => new BuildChange(Modifiers: m));
    }

    private bool Fits(Swap swap)
    {
        var fit = new SwapFit(swap.Removed is { } removed ? EnchantSlots.Of(removed.Kind) : null, swap.Removed is { } last && _worn[last] == 1,
            EnchantSlots.Of(swap.Added.Kind), !_worn.ContainsKey(swap.Added));
        if (_fits.TryGetValue(fit, out var known)) return known;
        return _fits[fit] = GearFit.Fits(
            slot => _worn.Where(m => EnchantSlots.Of(m.Key.Kind) == slot).Sum(m => m.Value) - (slot == fit.Removed ? 1 : 0) + (slot == fit.Added ? 1 : 0),
            _capacity,
            slot => _worn.Keys.Count(m => EnchantSlots.Of(m.Kind) == slot) - (slot == fit.Removed && fit.LastRemoved ? 1 : 0) + (slot == fit.Added && fit.FirstAdded ? 1 : 0));
    }

    private IReadOnlyList<IReadOnlyList<ModifierChange>> GemPowerMoves()
    {
        var multiplier = new[] { _build.Relic1ItemId, _build.Relic2ItemId }.Select(Catalog.RelicPassiveOfItem).OfType<RelicPassive>()
            .Aggregate(1.0, (product, relic) => product * relic.GemPowerMultiplier);
        var moves = new List<IReadOnlyList<ModifierChange>>();
        foreach (var color in Enum.GetValues<GemColor>())
        {
            var gem = Gem.Create(color);
            var count = Enumerable.Range(1, MostBonusesMoved).FirstOrDefault(n => LevelWith(gem, n) > LevelWith(gem, 0));
            if (count == 0) continue;
            var others = _build.GearGemBonuses.Where(b => b.Key != color && b.Value > 0).OrderBy(b => b.Key).ToList();
            foreach (var (other, bonuses) in others)
            {
                if (bonuses >= count) moves.Add([ChangeOf(other, -count), ChangeOf(color, count)]);
            }
            if (Spare(others, count) is { Count: > 1 } spare) moves.Add([.. spare, ChangeOf(color, count)]);
        }
        return moves;

        int LevelWith(Gem gem, int change) => gem.LevelAt((_build.GemPower.GetValueOrDefault(gem.Color) + change * GemItem.GearBonusPower) * multiplier);

        IReadOnlyList<ModifierChange> Spare(IReadOnlyList<KeyValuePair<GemColor, int>> others, int count)
        {
            var taken = new Dictionary<GemColor, int>();
            for (var i = 0; i < count; i++)
            {
                var left = others.Where(o => taken.GetValueOrDefault(o.Key) < o.Value).Select(o => o.Key).ToList();
                if (left.Count == 0) return [];
                var next = left.OrderBy(o => LevelsLost(o, taken.GetValueOrDefault(o) + 1) - LevelsLost(o, taken.GetValueOrDefault(o))).ThenBy(o => _values.GetValueOrDefault(new Modifier(ModifierKind.GemPower, (int)o))).ThenBy(o => o).First();
                taken[next] = taken.GetValueOrDefault(next) + 1;
            }
            return [.. taken.Select(t => ChangeOf(t.Key, -t.Value))];
        }

        int LevelsLost(GemColor color, int count)
        {
            var gem = Gem.Create(color);
            return LevelWith(gem, 0) - LevelWith(gem, -count);
        }
    }

    private static ModifierChange ChangeOf(GemColor color, int count) => new(new Modifier(ModifierKind.GemPower, (int)color), count);

    private IEnumerable<BuildChange> GemChanges()
    {
        if (!Changes(CustomizationKind.Gems)) yield break;
        var sockets = _build.SocketedGemIds;
        foreach (var (socket, id) in sockets.Index().DistinctBy(s => s.Item))
        {
            var gem = GemItem.Find(id) ?? throw new InvalidOperationException($"Gem {id} is not known");
            foreach (var other in GemItem.All.Where(g => g.Power == gem.Power && g.Color != gem.Color))
            {
                yield return new BuildChange(SocketedGemIds: [.. sockets.Select((worn, i) => i == socket ? other.Id : worn)]);
            }
        }
        if (sockets.Count < GemItem.Sockets && _options.GemTiers?.ElementAtOrDefault(sockets.Count) is { } tier)
        {
            foreach (var gem in GemItem.All.Where(g => g.Power == tier)) yield return new BuildChange(SocketedGemIds: [.. sockets, gem.Id]);
        }
    }

    private IEnumerable<BuildChange> ProtectiveEnchantChanges()
    {
        if (!Changes(CustomizationKind.ProtectiveEnchants)) yield break;
        var worn = CustomizationDifference.ProtectiveEnchantsOf(_build);
        var others = Catalog.AllAugmentations.OfType<Core.Customization.ProtectiveEnchants.ProtectiveEnchant>().Select(e => e.Id).Except(worn).Order().ToList();
        var most = EnchantSlots.Limit(EnchantSlot.Protective, _capacity);
        if (worn.Count > most) yield break;
        foreach (var other in others)
        {
            foreach (var enchant in worn) yield return new BuildChange(ProtectiveEnchantIds: [.. worn.Select(e => e == enchant ? other : e)]);
            if (worn.Count < most) yield return new BuildChange(ProtectiveEnchantIds: [.. worn, other]);
        }
    }
}
