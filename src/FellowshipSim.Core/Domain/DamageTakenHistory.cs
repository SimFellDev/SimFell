namespace FellowshipSim.Core.Domain;

public sealed class DamageTakenHistory
{
    private const int InitialCapacity = 16;

    private long[] _times = [];
    private double[] _totals = [];
    private int _count;

    public int Count => _count;

    internal void Add(SimTime time, double amount)
    {
        if (amount <= 0) return;
        if (_count == _times.Length)
        {
            var size = Math.Max(InitialCapacity, _count * 2);
            Array.Resize(ref _times, size);
            Array.Resize(ref _totals, size);
        }
        _times[_count] = time.Milliseconds;
        _totals[_count] = (_count > 0 ? _totals[_count - 1] : 0.0) + amount;
        _count++;
    }

    public double Taken(SimTime now, SimTime window)
    {
        var first = FirstIn(now, window);
        if (first >= _count) return 0.0;
        return _totals[_count - 1] - (first > 0 ? _totals[first - 1] : 0.0);
    }

    public SimTime Leaves(SimTime now, SimTime window)
    {
        var first = FirstIn(now, window);
        return first < _count ? SimTime.FromMilliseconds(_times[first] + window.Milliseconds) : SimTime.Infinite;
    }

    private int FirstIn(SimTime now, SimTime window)
    {
        var after = now.Milliseconds - window.Milliseconds;
        var low = 0;
        var high = _count;
        while (low < high)
        {
            var middle = (low + high) >>> 1;
            if (_times[middle] > after) high = middle;
            else low = middle + 1;
        }
        return low;
    }
}
