namespace FellowshipSim.Engine.Ranking;

internal sealed class RankFights
{
    private readonly Dictionary<int, RankChunk> _unread = [];
    private DpsMoments _dps;
    private DpsMoments _survival;
    private double _crossDeviations;
    private double _unmitigatedDamage;
    private double _damageTaken;
    private double _seconds;
    private int _readChunks;

    public int Count => (int)_dps.Count;

    public int Chunks => _readChunks + _unread.Count;

    public double Dtps => _seconds > 0 ? _damageTaken / _seconds : 0;

    public double EhrpsFloor => new TargetErrorMoments(new DpsMoments(), _unmitigatedDamage, _seconds).MarginFloor;

    public void Add(int chunk, RankChunk fights) => _unread[chunk] = fights;

    public void Read()
    {
        while (_unread.Remove(_readChunks, out var chunk))
        {
            Merge(chunk);
            _readChunks++;
        }
    }

    public FightSample SampleOf(FightScale scale)
    {
        var squares = scale.Dps * scale.Dps * _dps.SquaredDeviations + scale.Survival * scale.Survival * _survival.SquaredDeviations
            + 2 * scale.Dps * scale.Survival * _crossDeviations;
        return new FightSample(scale.Constant + scale.Dps * _dps.Mean + scale.Survival * _survival.Mean, Math.Max(0, squares) / (Count - 1), Count);
    }

    private void Merge(RankChunk chunk)
    {
        var (dps, survival, crossDeviations) = (new DpsMoments(), new DpsMoments(), 0.0);
        for (var i = 0; i < chunk.Dps.Length; i++)
        {
            var (fightsDps, fightsSurvival) = (new DpsMoments(1, chunk.Dps[i], 0), new DpsMoments(1, chunk.Survival?[i] ?? 0, 0));
            crossDeviations += CrossDeviationsBetween(dps, survival, fightsDps, fightsSurvival);
            (dps, survival) = (dps.Merge(fightsDps), survival.Merge(fightsSurvival));
        }
        _crossDeviations += crossDeviations + CrossDeviationsBetween(_dps, _survival, dps, survival);
        (_dps, _survival) = (_dps.Merge(dps), _survival.Merge(survival));
        _unmitigatedDamage += chunk.UnmitigatedDamage;
        _damageTaken += chunk.DamageTaken;
        _seconds += chunk.Seconds;
    }

    private static double CrossDeviationsBetween(DpsMoments dps, DpsMoments survival, DpsMoments moreDps, DpsMoments moreSurvival)
    {
        var fights = (double)dps.Count + moreDps.Count;
        return fights > 0 ? (moreDps.Mean - dps.Mean) * (moreSurvival.Mean - survival.Mean) * dps.Count * moreDps.Count / fights : 0;
    }
}
