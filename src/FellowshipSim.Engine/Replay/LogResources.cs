using FellowshipSim.Core.Heroes.Aeona;
using FellowshipSim.Core.Heroes.Ardeos;
using FellowshipSim.Core.Heroes.Elarion;
using FellowshipSim.Core.Heroes.Helena;
using FellowshipSim.Core.Heroes.Mara;
using FellowshipSim.Core.Heroes.Rime;
using FellowshipSim.Core.Heroes.Tariq;
using FellowshipSim.Core.Heroes.Sylvie;
using FellowshipSim.Core.Heroes.Xavian;

namespace FellowshipSim.Engine.Replay;

public static class LogResources
{
    public sealed record LogResource(ResourceDef Resource, int LogResourceType, double Scale = 1.0, double Tolerance = 0.0, bool StartsFromLog = false,
        bool ShareOfMaximum = false, bool AtHitsTaken = false)
    {
        public double EngineAmount(LogResourceValue value) =>
            ShareOfMaximum ? (value.Max > 0 ? value.Amount / value.Max * Resource.Max : 0.0) : value.Amount * Scale;
    }

    public static readonly LogResource[] All =
    [
        new(Hero.SpiritPoints, 4, Scale: 0.01, Tolerance: 2.0, StartsFromLog: true),
        new(Rime.Anima, 2, Scale: 0.01, Tolerance: 0.99),
        new(Rime.WinterOrbsResource, 5, Scale: 0.01),
        new(Ardeos.Cinders, 2, Scale: 0.01, Tolerance: 1.0),
        new(Mara.Energy, 2, Scale: 0.01, Tolerance: 3.0, StartsFromLog: true),
        new(Mara.ComboPoints, 3, Scale: 0.01, StartsFromLog: true),
        new(Tariq.Fury, 2, Tolerance: 2.0, StartsFromLog: true, ShareOfMaximum: true),
        new(Elarion.Focus, 2, Scale: 0.01, Tolerance: 3.0, StartsFromLog: true),
        new(Xavian.Mana, 1, Scale: 0.01, Tolerance: 3.0, StartsFromLog: true),
        new(Sylvie.Mana, 1, Scale: 0.01, Tolerance: 3.0, StartsFromLog: true),
        new(Helena.Toughness, 3, Tolerance: 1.0, StartsFromLog: true, ShareOfMaximum: true, AtHitsTaken: true),
        new(Core.Heroes.Vigour.Vigour.Mana, 1, Scale: 0.01, Tolerance: 3.0, StartsFromLog: true),
        new(Core.Heroes.Vigour.Vigour.RadiantRunes, 2, Scale: 0.01, Tolerance: 0.1, StartsFromLog: true),
        new(Aeona.Mana, 1, Scale: 0.01, Tolerance: 3.0, StartsFromLog: true),
        new(Aeona.Chrona, 2, Scale: 0.01, Tolerance: 1.0, StartsFromLog: true),
    ];
}
