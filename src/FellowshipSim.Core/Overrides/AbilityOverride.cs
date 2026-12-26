namespace FellowshipSim.Core.Overrides;

public sealed class AbilityOverride
{
    private readonly Dictionary<AbilityField, double> _amounts;
    private readonly Dictionary<AbilityField, double> _defaults = [];

    internal AbilityOverride(Ability ability, Dictionary<AbilityField, double> amounts)
    {
        Ability = ability;
        _amounts = amounts;
    }

    public Ability Ability { get; }

    public IReadOnlyDictionary<AbilityField, double> Amounts => _amounts;

    public IReadOnlyDictionary<AbilityField, double> Defaults => _defaults;

    internal double Replace(AbilityField field, double value)
    {
        _defaults[field] = value;
        return _amounts.GetValueOrDefault(field, value);
    }
}
