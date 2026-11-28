using FellowshipSim.Core.Domain;

namespace FellowshipSim.Engine.Replay;

/// <summary>
/// One party member's enemy hits of a whole-fight file by level (<see cref="PartyLevels"/>), each a sum over the hits
/// <see cref="PatternReader"/> counts.
/// <list type="bullet">
/// <item><see cref="Unmitigated"/>: level 1, each hit at the amount it counts at (<see cref="LoggedHit.Counted"/>).</item>
/// <item><see cref="BeforeAbsorbs"/>: level 2, after the member's mitigation and before every absorb and heal
/// (<see cref="LoggedHit.BeforeAbsorbs"/>).</item>
/// <item><see cref="Answered"/>: level 3, level 2 less the heals and absorbs on the member of every player but the simulated
/// one (<see cref="OtherHeals"/>, <see cref="OtherAbsorbs"/>): the damage the simulated hero's role answers.</item>
/// <item><see cref="HealthLost"/>: level 4 (<see cref="LoggedHit.HealthLost"/>), and <see cref="Deaths"/>.</item>
/// </list>
/// The class sums are of level 1 and level 2, over every hit and over the hits outside the excluded auras.
/// </summary>
internal sealed class MemberLevels(int actorId, string hero, Role role, double maxHealth, bool simulated)
{
    public int ActorId { get; } = actorId;
    public string Hero { get; } = hero;
    public Role Role { get; } = role;
    public double MaxHealth { get; } = maxHealth;

    /// <summary>True for the player the sim simulates.</summary>
    public bool Simulated { get; } = simulated;

    public double Unmitigated { get; set; }
    public double BeforeAbsorbs { get; set; }
    public double HealthLost { get; set; }
    public int Deaths { get; set; }

    /// <summary>Heals (<c>amount</c>) and absorbs on the member by the member itself.</summary>
    public double OwnHeals { get; set; }
    public double OwnAbsorbs { get; set; }

    /// <summary>Heals and absorbs on the member by every player but the member and the simulated one.</summary>
    public double PartyHeals { get; set; }
    public double PartyAbsorbs { get; set; }

    /// <summary>Heals and absorbs on the member by the simulated player (on itself, its own).</summary>
    public double SimulatedHeals { get; set; }
    public double SimulatedAbsorbs { get; set; }

    /// <summary>Heals and absorbs of every player but the simulated one.</summary>
    public double OtherHeals => (Simulated ? 0 : OwnHeals) + PartyHeals;
    public double OtherAbsorbs => (Simulated ? 0 : OwnAbsorbs) + PartyAbsorbs;

    /// <summary>Level 3.</summary>
    public double Answered => BeforeAbsorbs - OtherHeals - OtherAbsorbs;

    /// <summary>Level 1 and level 2 by <see cref="DamageTakenClass"/>, every hit.</summary>
    public double[] UnmitigatedByClass { get; } = new double[3];
    public double[] BeforeAbsorbsByClass { get; } = new double[3];

    /// <summary>Level 1 and level 2 by class, the hits outside the excluded auras.</summary>
    public double[] UnmitigatedOutside { get; } = new double[3];
    public double[] BeforeAbsorbsOutside { get; } = new double[3];

    /// <summary>
    /// The damage-taken formula's amount of the landed hits outside the excluded auras: the <c>unmitigatedAmount</c> ×
    /// <see cref="Core.Engine.DamageTakenFormula.ArmorMultiplier"/> of the member's <c>combatantinfo</c> Armor for a hit whose
    /// preset has the Armor flag.
    /// </summary>
    public double FormulaOutside { get; set; }

    /// <summary>The landed hits outside the excluded auras by class, and every hit.</summary>
    public int[] LandedOutside { get; } = new int[3];
    public int HitCount { get; set; }

    /// <summary>Each hit's time in seconds from the fight's start and its level 2 amount.</summary>
    public List<(double At, double Amount)> Hits { get; } = [];

    /// <summary>
    /// The landed hits' <c>unmitigatedAmount</c>, <c>amount</c> and <c>absorbed</c> sums: with no absorb, and with an absorb
    /// and no pool left after the hit.
    /// </summary>
    public double[] Unabsorbed { get; } = new double[2];
    public double[] AbsorbedSpent { get; } = new double[3];
}
