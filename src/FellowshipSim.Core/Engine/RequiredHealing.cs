namespace FellowshipSim.Core.Engine;

internal sealed class RequiredHealing
{
    private readonly UnhealedDamagePool _unhealed = new();
    private double _amount, _othersAbsorbed, _deduction;

    public void Begin()
    {
        _amount = _othersAbsorbed = _deduction = 0.0;
        _unhealed.Clear();
    }

    public void Take(double amount, double othersAbsorbed = 0.0)
    {
        _amount += amount;
        _othersAbsorbed += othersAbsorbed;
        _unhealed.Lose(amount);
    }

    public double Heal(double amount, bool own, bool full)
    {
        var deduction = _unhealed.Heal(amount, own, full);
        _deduction += deduction;
        return deduction;
    }

    public void Clear() => _unhealed.Clear();

    public double PerSecond(double lengthSeconds) => (_amount + _othersAbsorbed - _deduction) / lengthSeconds;
}
