using FellowshipSim.Core.Engine;

namespace FellowshipSim.Engine;

public sealed class SimChunkProgress(SimSettings settings)
{
    private readonly Lock _lock = new();
    private readonly Dictionary<int, TargetErrorMoments> _waiting = [];
    private TargetErrorMoments _merged;
    private int _mergedChunks;
    private int _completed;

    public int ResultChunks { get; private set; } = SimChunks.Count(settings);

    public int Add(int chunk, TargetErrorMoments fights)
    {
        lock (_lock)
        {
            _completed += (int)fights.Fights.Count;
            _waiting[chunk] = fights;
            while (_mergedChunks < ResultChunks && _waiting.Remove(_mergedChunks, out var next))
            {
                _merged = _merged.Merge(next);
                _mergedChunks++;
                if (_merged.Reached(settings.TargetError)) ResultChunks = _mergedChunks;
            }
            return ResultChunks;
        }
    }

    public SimProgress Progress
    {
        get
        {
            lock (_lock) return SimChunks.Progress(settings, _completed, _mergedChunks > 0 ? _merged.MarginPercent : null);
        }
    }
}
