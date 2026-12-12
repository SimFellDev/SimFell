using FellowshipSim.Core.Engine;

namespace FellowshipSim.Engine.Replay;

public static class AbsorbCritReading
{
    public const int MostAbsorbs = 8;

    public static double Tolerance(int absorbs) => ToleranceBase + absorbs;

    public const double ToleranceBase = 2.0;

    public static Dictionary<int, bool>? Read(IReadOnlyList<AbsorbPart> parts, double before, double after, Func<int, double?> scalerOf)
    {
        var count = parts.Count;
        if (count == 0 || count > MostAbsorbs) return null;
        var full = new double[count];
        for (var i = 0; i < count; i++)
        {
            if (scalerOf(parts[i].Id) is not { } scaler) return null;
            full[i] = parts[i].Part * scaler;
        }
        var fall = before - after;
        var tolerance = Tolerance(count);
        var agreeCrit = -1;
        var agreeNone = -1;
        var any = false;
        for (var mask = 0; mask < 1 << count; mask++)
        {
            var sum = 0.0;
            for (var i = 0; i < count; i++) sum += (mask & (1 << i)) != 0 ? full[i] * DamageTakenFormula.AbsorbDeductionCritScaler : full[i];
            if (Math.Abs(sum - fall) > tolerance) continue;
            agreeCrit &= mask;
            agreeNone &= ~mask;
            any = true;
        }
        if (!any) return null;
        var crits = new Dictionary<int, bool>();
        for (var i = 0; i < count; i++)
        {
            if ((agreeCrit & (1 << i)) != 0) crits[parts[i].Id] = true;
            else if ((agreeNone & (1 << i)) != 0) crits[parts[i].Id] = false;
        }
        return crits;
    }
}
