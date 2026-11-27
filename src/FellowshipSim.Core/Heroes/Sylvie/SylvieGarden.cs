namespace FellowshipSim.Core.Heroes.Sylvie;

/// <summary>
/// Sylvie's Prickly Vines alive and her Boomshrooms. "Each time one of your plants expire, budding Boomshrooms start growing
/// in that location. After 3 seconds, the Boomshroom has reached full maturity" (ability 1073: GrowthDuration 3, LifeTime
/// 60).
/// </summary>
public sealed class SylvieGarden
{
    private readonly List<PricklyVineSpawn> _vines = new();
    private readonly List<(SimTime Mature, SimTime Ends)> _shrooms = new();

    /// <summary>A vine alive until its <see cref="PricklyVineSpawn.Ends"/>.</summary>
    public void AddVine(PricklyVineSpawn vine) => _vines.Add(vine);

    /// <summary>The vines until their destroy, the withering ones and the one Enfeebling Rootsap commands among them.</summary>
    public int Vines(SimTime now)
    {
        _vines.RemoveAll(v => v.Ends <= now);
        return _vines.Count;
    }

    /// <summary>The vines now neither withering nor commanded by an Enfeebling Rootsap.</summary>
    public int UncommandedVines(SimTime now)
    {
        Vines(now);
        int count = 0;
        foreach (var vine in _vines) if (Commandable(vine, now)) count++;
        return count;
    }

    /// <summary>The vine of <see cref="UncommandedVines"/> withering first (Enfeebling Rootsap's); null with none.</summary>
    public PricklyVineSpawn? FirstUncommandedVine(SimTime now)
    {
        Vines(now);
        PricklyVineSpawn? first = null;
        foreach (var vine in _vines)
            if (Commandable(vine, now) && (first == null || vine.WitherStarts < first.WitherStarts)) first = vine;
        return first;
    }

    private static bool Commandable(PricklyVineSpawn vine, SimTime now) => !vine.Commanded && vine.WitherStarts > now;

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
        _vines.Clear();
        _shrooms.Clear();
    }
}
