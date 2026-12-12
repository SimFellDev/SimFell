namespace FellowshipSim.Core.APL.Expressions;

internal struct AuraSearch
{
    private AuraContainer? _auras;
    private int _membership;
    private Aura? _found;

    public Aura? Find(AuraContainer auras, AuraName name, SimTime now)
    {
        auras.CleanExpired(now);
        if (!ReferenceEquals(auras, _auras) || auras.Membership != _membership)
        {
            _found = auras.FindActive(name, now);
            _auras = auras;
            _membership = auras.Membership;
        }
        return _found;
    }
}
