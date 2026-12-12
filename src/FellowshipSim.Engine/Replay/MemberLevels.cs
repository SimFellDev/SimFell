using FellowshipSim.Core.Domain;

namespace FellowshipSim.Engine.Replay;

internal sealed class MemberLevels(int actorId, string hero, Role role, double maxHealth, bool simulated)
{
    public const int ClassCount = 3;

    public const int UnmitigatedPart = 0, AmountPart = 1, AbsorbedPart = 2;

    private const int UnabsorbedParts = 2, AbsorbedSpentParts = 3;

    public int ActorId { get; } = actorId;
    public string Hero { get; } = hero;
    public Role Role { get; } = role;
    public double MaxHealth { get; } = maxHealth;

    public bool Simulated { get; } = simulated;

    public double Unmitigated { get; set; }
    public double BeforeAbsorbs { get; set; }
    public double HealthLost { get; set; }
    public int Deaths { get; set; }

    public double OwnHeals { get; set; }
    public double OwnAbsorbs { get; set; }

    public double PartyHeals { get; set; }
    public double PartyAbsorbs { get; set; }

    public double SimulatedHeals { get; set; }
    public double SimulatedAbsorbs { get; set; }

    public double OtherHeals => (Simulated ? 0 : OwnHeals) + PartyHeals;
    public double OtherAbsorbs => (Simulated ? 0 : OwnAbsorbs) + PartyAbsorbs;

    public double Answered => BeforeAbsorbs - OtherHeals - OtherAbsorbs;

    public double[] UnmitigatedByClass { get; } = new double[ClassCount];
    public double[] BeforeAbsorbsByClass { get; } = new double[ClassCount];

    public double[] UnmitigatedOutside { get; } = new double[ClassCount];
    public double[] BeforeAbsorbsOutside { get; } = new double[ClassCount];

    public double FormulaOutside { get; set; }

    public int[] LandedOutside { get; } = new int[ClassCount];
    public int HitCount { get; set; }

    public List<TimedHit> Hits { get; } = [];

    public double[] Unabsorbed { get; } = new double[UnabsorbedParts];
    public double[] AbsorbedSpent { get; } = new double[AbsorbedSpentParts];
}
