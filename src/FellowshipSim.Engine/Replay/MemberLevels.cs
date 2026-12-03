using FellowshipSim.Core.Domain;

namespace FellowshipSim.Engine.Replay;

internal sealed class MemberLevels(int actorId, string hero, Role role, double maxHealth, bool simulated)
{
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

    public double[] UnmitigatedByClass { get; } = new double[3];
    public double[] BeforeAbsorbsByClass { get; } = new double[3];

    public double[] UnmitigatedOutside { get; } = new double[3];
    public double[] BeforeAbsorbsOutside { get; } = new double[3];

    public double FormulaOutside { get; set; }

    public int[] LandedOutside { get; } = new int[3];
    public int HitCount { get; set; }

    public List<(double At, double Amount)> Hits { get; } = [];

    public double[] Unabsorbed { get; } = new double[2];
    public double[] AbsorbedSpent { get; } = new double[3];
}
