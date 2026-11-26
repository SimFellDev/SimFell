namespace FellowshipSim.Core.Domain;

/// <summary>
/// The health a party member lost to each enemy hit of the fight (<see cref="DamageTaken.Amount"/>), in time order: the
/// action lists' <c>incoming_damage_&lt;n&gt;s</c>. A hit is in the last n seconds from its time until n seconds after it.
/// The arrays grow by doubling, so a hit adds no allocation of its own, and a fight with no hit allocates nothing.
/// </summary>
public sealed class DamageTakenHistory
{
    private long[] _times = [];
    // The amount of every hit up to and including each one.
    private double[] _totals = [];
    private int _count;

    /// <summary>The hits recorded: each hit with an amount above 0.</summary>
    public int Count => _count;

    /// <summary>Adds a hit of <paramref name="amount"/> at <paramref name="time"/>; a hit of 0 or less is left out.</summary>
    internal void Add(SimTime time, double amount)
    {
        if (amount <= 0) return;
        if (_count == _times.Length)
        {
            int size = Math.Max(16, _count * 2);
            Array.Resize(ref _times, size);
            Array.Resize(ref _totals, size);
        }
        _times[_count] = time.Milliseconds;
        _totals[_count] = (_count > 0 ? _totals[_count - 1] : 0.0) + amount;
        _count++;
    }

    /// <summary>The health lost to hits in the <paramref name="window"/> before <paramref name="now"/>: each hit less than that long ago.</summary>
    public double Taken(SimTime now, SimTime window)
    {
        int first = FirstIn(now, window);
        if (first >= _count) return 0.0;
        return _totals[_count - 1] - (first > 0 ? _totals[first - 1] : 0.0);
    }

    /// <summary>
    /// The time the oldest hit in the <paramref name="window"/> before <paramref name="now"/> leaves it; <see cref="SimTime.Infinite"/>
    /// when no hit is in it.
    /// </summary>
    public SimTime Leaves(SimTime now, SimTime window)
    {
        int first = FirstIn(now, window);
        return first < _count ? SimTime.FromMilliseconds(_times[first] + window.Milliseconds) : SimTime.Infinite;
    }

    // The first hit with time + window after now.
    private int FirstIn(SimTime now, SimTime window)
    {
        long after = now.Milliseconds - window.Milliseconds;
        int low = 0, high = _count;
        while (low < high)
        {
            int middle = (low + high) >>> 1;
            if (_times[middle] > after) high = middle;
            else low = middle + 1;
        }
        return low;
    }
}
