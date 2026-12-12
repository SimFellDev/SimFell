namespace FellowshipSim.Core.Import;

public readonly record struct GearStats(int Stamina, int Primary, int Crit, int Expertise, int Haste, int Spirit)
{
    public GearStats Raised(int amount, int stamina)
    {
        static int Up(int stat, int by) => stat == 0 ? 0 : stat + by;
        return new(Up(Stamina, stamina), Up(Primary, amount), Up(Crit, amount), Up(Expertise, amount), Up(Haste, amount), Up(Spirit, amount));
    }

    public static GearStats operator +(GearStats left, GearStats right) => new(left.Stamina + right.Stamina, left.Primary + right.Primary,
        left.Crit + right.Crit, left.Expertise + right.Expertise, left.Haste + right.Haste, left.Spirit + right.Spirit);
}
