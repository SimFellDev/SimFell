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

/// <summary>
/// How combat logs report each hero's resources, so a replay can compare them with the engine before every cast. A
/// resource not listed here is not compared: add a hero's resources when adding the hero.
/// </summary>
public static class LogResources
{
    /// <summary>
    /// <paramref name="LogResourceType"/> is the log's resource type number, <paramref name="Scale"/> converts log values to
    /// engine units and <paramref name="Tolerance"/> is how far the engine may differ before the replay reports it. With
    /// <paramref name="StartsFromLog"/> the replay starts the resource at the log's first reading (it carries over from
    /// earlier pulls of the dungeon). With <paramref name="ShareOfMaximum"/> the log's amount is a share of the log's
    /// maximum, and the engine amount is that share of the engine's maximum (for a maximum that changes during the fight,
    /// e.g. Tariq's Fury). With <paramref name="AtHitsTaken"/> (a resource of <paramref name="ShareOfMaximum"/>) the replay
    /// also takes the log's share before each hit taken (<see cref="LogHitTaken.ResourceShare"/>).
    /// </summary>
    public sealed record LogResource(ResourceDef Resource, int LogResourceType, double Scale = 1.0, double Tolerance = 0.0, bool StartsFromLog = false,
        bool ShareOfMaximum = false, bool AtHitsTaken = false)
    {
        /// <summary>The engine amount a log reading stands for.</summary>
        public double EngineAmount(LogResourceValue value) =>
            ShareOfMaximum ? (value.Max > 0 ? value.Amount / value.Max * Resource.Max : 0.0) : value.Amount * Scale;
    }

    public static readonly LogResource[] All =
    [
        // Every hero: Spirit Points as resource type 4, in hundredths; they carry over between pulls.
        new(Hero.SpiritPoints, 4, Scale: 0.01, Tolerance: 2.0, StartsFromLog: true),
        // Rime: Anima as resource type 2 and Winter Orbs as type 5, both in hundredths. Anima is compared within a
        // tolerance because the log rounds it.
        new(Rime.Anima, 2, Scale: 0.01, Tolerance: 0.99),
        new(Rime.WinterOrbsResource, 5, Scale: 0.01),
        // Ardeos: Cinders as resource type 2, in hundredths.
        new(Ardeos.Cinders, 2, Scale: 0.01, Tolerance: 1.0),
        // Mara: Energy as resource type 2 and Combo Points as type 3, both in hundredths; both carry over between pulls.
        // Energy is compared within a tolerance. Combat logs (23 Mara fights of data/fights): most checks below the maximum
        // are inside it.
        new(Mara.Energy, 2, Scale: 0.01, Tolerance: 3.0, StartsFromLog: true),
        new(Mara.ComboPoints, 3, Scale: 0.01, StartsFromLog: true),
        // Tariq: Fury as resource type 2, a share of a maximum that follows Strength. Compared within a tolerance (Bloodline and Ride
        // the Lightning tick between readings).
        new(Tariq.Fury, 2, Tolerance: 2.0, StartsFromLog: true, ShareOfMaximum: true),
        // Elarion: Focus as resource type 2, in hundredths; it carries over between pulls. Focus regenerates between the
        // engine's ticks, so it is compared within a tolerance.
        new(Elarion.Focus, 2, Scale: 0.01, Tolerance: 3.0, StartsFromLog: true),
        // Xavian: Mana as resource type 1, in hundredths. Mana starts at the log's first value and regenerates between the
        // engine's ticks, so it is compared within 3.
        new(Xavian.Mana, 1, Scale: 0.01, Tolerance: 3.0, StartsFromLog: true),
        // Sylvie: Mana as resource type 1, in hundredths (144000 at 1440: xkGbdm8aNDwTcgjF fight 17, p8VJDcBdxa7ghqG3 fight
        // 124). It regenerates between the engine's ticks, so it is compared within 3.
        new(Sylvie.Mana, 1, Scale: 0.01, Tolerance: 3.0, StartsFromLog: true),
        // Helena: Toughness as resource type 3, a share of a maximum that follows Strength and the secondary stats (amount
        // and maximum in hundredths); it carries over between pulls. The replay takes the log's share before each cast, and
        // before each hit taken: the tier of a hit's reduction is the higher of the hit's reading and the reading before it
        // (HelenaToughnessTierLogTests).
        new(Helena.Toughness, 3, Tolerance: 1.0, StartsFromLog: true, ShareOfMaximum: true, AtHitsTaken: true),
        // Vigour: Mana as resource type 1 and Radiant Runes as type 2, each in hundredths (1cAfr4DvZKzMqV76 fight 10: 144000 of
        // 144000 and 300 of 600 at the first cast). Mana regenerates between the engine's ticks, so it is compared within 3;
        // runes come in parts of a rune, compared within 0.1.
        new(Core.Heroes.Vigour.Vigour.Mana, 1, Scale: 0.01, Tolerance: 3.0, StartsFromLog: true),
        new(Core.Heroes.Vigour.Vigour.RadiantRunes, 2, Scale: 0.01, Tolerance: 0.1, StartsFromLog: true),
        // Aeona: Mana as resource type 1 and Chrona as type 2, both in hundredths (PFtrX9RZJxmv1QfT fight 2: 144000 and 10000 at
        // most). Mana regenerates between the engine's ticks, so it is compared within 3.
        new(Aeona.Mana, 1, Scale: 0.01, Tolerance: 3.0, StartsFromLog: true),
        new(Aeona.Chrona, 2, Scale: 0.01, Tolerance: 1.0, StartsFromLog: true),
    ];
}
