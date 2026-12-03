namespace FellowshipSim.Core.Import;

public readonly record struct GearStats(int Stamina, int Primary, int Crit, int Expertise, int Haste, int Spirit)
{
    public GearStats Raised(int amount, int stamina)
    {
        static int Up(int stat, int by) => stat == 0 ? 0 : stat + by;
        return new(Up(Stamina, stamina), Up(Primary, amount), Up(Crit, amount), Up(Expertise, amount), Up(Haste, amount), Up(Spirit, amount));
    }

    public static GearStats operator +(GearStats a, GearStats b) => new(a.Stamina + b.Stamina, a.Primary + b.Primary,
        a.Crit + b.Crit, a.Expertise + b.Expertise, a.Haste + b.Haste, a.Spirit + b.Spirit);
}
