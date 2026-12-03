using FellowshipSim.Core.Engine;

namespace FellowshipSim.Engine.Replay;

public static class AbsorbCritReading
{
    public const int MostAbsorbs = 8;

    public static double Tolerance(int absorbs) => ToleranceBase + absorbs;

    public const double ToleranceBase = 2.0;

    public static Dictionary<int, bool>? Read(IReadOnlyList<(int Id, double Part)> parts, double before, double after, Func<int, double?> scalerOf)
    {
        int n = parts.Count;
        if (n == 0 || n > MostAbsorbs) return null;
        var full = new double[n];
        for (int i = 0; i < n; i++)
        {
            if (scalerOf(parts[i].Id) is not { } scaler) return null;
            full[i] = parts[i].Part * scaler;
        }
        double fall = before - after, tolerance = Tolerance(n);
        int agreeCrit = -1, agreeNone = -1;
        bool any = false;
        for (int mask = 0; mask < 1 << n; mask++)
        {
            double sum = 0;
            for (int i = 0; i < n; i++) sum += (mask & (1 << i)) != 0 ? full[i] * DamageTakenFormula.AbsorbDeductionCritScaler : full[i];
            if (Math.Abs(sum - fall) > tolerance) continue;
            agreeCrit &= mask;
            agreeNone &= ~mask;
            any = true;
        }
        if (!any) return null;
        var crits = new Dictionary<int, bool>();
        for (int i = 0; i < n; i++)
        {
            if ((agreeCrit & (1 << i)) != 0) crits[parts[i].Id] = true;
            else if ((agreeNone & (1 << i)) != 0) crits[parts[i].Id] = false;
        }
        return crits;
    }
}
