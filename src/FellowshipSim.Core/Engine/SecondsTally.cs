namespace FellowshipSim.Core.Engine;

internal sealed class SecondsTally
{
    private double[] _sum = [];

    private int[] _fights = [];

    public IReadOnlyList<double> Sum => _sum;

    public IReadOnlyList<int> Fights => _fights;

    public double Add(double[] perSecond, int seconds)
    {
        var amount = 0.0;
        for (var i = 0; i < seconds; i++) amount += perSecond[i];
        Grow(seconds);
        for (var i = 0; i < seconds; i++)
        {
            _sum[i] += perSecond[i];
            _fights[i]++;
        }
        return amount;
    }

    public void Merge(IReadOnlyList<double> sum, IReadOnlyList<int> fights)
    {
        Grow(sum.Count);
        for (var i = 0; i < sum.Count; i++)
        {
            _sum[i] += sum[i];
            _fights[i] += fights[i];
        }
    }

    public double[] Mean()
    {
        var mean = new double[_sum.Length];
        for (var i = 0; i < mean.Length; i++) mean[i] = _fights[i] > 0 ? _sum[i] / _fights[i] : 0;
        return mean;
    }

    private void Grow(int seconds)
    {
        if (_sum.Length >= seconds) return;
        Array.Resize(ref _sum, seconds);
        Array.Resize(ref _fights, seconds);
    }
}
