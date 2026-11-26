namespace FellowshipSim.Core.Heroes.Sylvie;

/// <summary>
/// Sylvie's Prickly Vines alive and her Boomshrooms. "Each time one of your plants expire, budding Boomshrooms start growing
/// in that location. After 3 seconds, the Boomshroom has reached full maturity" (ability 1073: GrowthDuration 3, LifeTime
/// 60).
/// </summary>
public sealed class SylvieGarden
{
    private readonly List<SimTime> _vineEnds = new();
    private readonly List<(SimTime Mature, SimTime Ends)> _shrooms = new();

    /// <summary>A vine alive until <paramref name="ends"/>.</summary>
    public void AddVine(SimTime ends) => _vineEnds.Add(ends);

    /// <summary>The vines alive now.</summary>
    public int Vines(SimTime now)
    {
        _vineEnds.RemoveAll(e => e <= now);
        return _vineEnds.Count;
    }

    /// <summary>Removes one vine (Enfeebling Rootsap's): the one ending first. False with none alive.</summary>
    public bool RemoveVine(SimTime now)
    {
        if (Vines(now) == 0) return false;
        int first = 0;
        for (int i = 1; i < _vineEnds.Count; i++) if (_vineEnds[i] < _vineEnds[first]) first = i;
        _vineEnds.RemoveAt(first);
        return true;
    }

    /// <summary><paramref name="count"/> Boomshrooms budding now: mature after <paramref name="growSeconds"/>, gone after <paramref name="lifeSeconds"/>.</summary>
    public void AddBoomshrooms(SimTime now, int count, double growSeconds, double lifeSeconds)
    {
        for (int i = 0; i < count; i++) _shrooms.Add((now + SimTime.FromSeconds(growSeconds), now + SimTime.FromSeconds(lifeSeconds)));
    }

    /// <summary>The mature Boomshrooms now.</summary>
    public int MatureBoomshrooms(SimTime now)
    {
        _shrooms.RemoveAll(s => s.Ends <= now);
        int count = 0;
        foreach (var s in _shrooms) if (s.Mature <= now) count++;
        return count;
    }

    /// <summary>Takes every mature Boomshroom: their count.</summary>
    public int TakeMatureBoomshrooms(SimTime now)
    {
        int count = MatureBoomshrooms(now);
        _shrooms.RemoveAll(s => s.Mature <= now);
        return count;
    }

    public void Reset()
    {
        _vineEnds.Clear();
        _shrooms.Clear();
    }
}
