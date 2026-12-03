namespace FellowshipSim.Core.Heroes.Sylvie;

public sealed class SylvieGarden
{
    private readonly List<PricklyVineSpawn> _vines = new();
    private readonly List<(SimTime Mature, SimTime Ends)> _shrooms = new();

    public void AddVine(PricklyVineSpawn vine) => _vines.Add(vine);

    public int Vines(SimTime now)
    {
        _vines.RemoveAll(v => v.Ends <= now);
        return _vines.Count;
    }

    public int UncommandedVines(SimTime now)
    {
        Vines(now);
        int count = 0;
        foreach (var vine in _vines) if (Commandable(vine, now)) count++;
        return count;
    }

    public PricklyVineSpawn? FirstUncommandedVine(SimTime now)
    {
        Vines(now);
        PricklyVineSpawn? first = null;
        foreach (var vine in _vines)
            if (Commandable(vine, now) && (first == null || vine.WitherStarts < first.WitherStarts)) first = vine;
        return first;
    }

    private static bool Commandable(PricklyVineSpawn vine, SimTime now) => !vine.Commanded && vine.WitherStarts > now;

    public void AddBoomshrooms(SimTime now, int count, double growSeconds, double lifeSeconds)
    {
        for (int i = 0; i < count; i++) _shrooms.Add((now + SimTime.FromSeconds(growSeconds), now + SimTime.FromSeconds(lifeSeconds)));
    }

    public int MatureBoomshrooms(SimTime now)
    {
        _shrooms.RemoveAll(s => s.Ends <= now);
        int count = 0;
        foreach (var s in _shrooms) if (s.Mature <= now) count++;
        return count;
    }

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
