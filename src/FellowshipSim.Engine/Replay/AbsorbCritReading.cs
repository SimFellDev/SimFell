using FellowshipSim.Core.Engine;

namespace FellowshipSim.Engine.Replay;

/// <summary>
/// The deduction crit of each absorb in a logged hit, read from the log. A hit's pass lowers each absorb's pool by its part ×
/// its consumption scaler × its crit factor, 1 or <see cref="DamageTakenFormula.AbsorbDeductionCritScaler"/> (binary
/// 0x1450E4E65 and 0x1450D90F0, data/research/tank-healer/absorb-driver/answer.md), and an absorb at its end loses its whole
/// pool, its part × the same terms. The player's pool before the hit less its pool after it (<see cref="LogHitTaken.AbsorbBefore"/>,
/// <see cref="LogHitTaken.AbsorbLeft"/>) is therefore Σ part × scaler × factor over the hit's absorbs. Each assignment of the
/// two factors to the absorbs whose sum is within <see cref="Tolerance"/> of that fall is a reading; an absorb whose factor
/// is the same in every reading has that crit.
/// </summary>
public static class AbsorbCritReading
{
    /// <summary>The most absorbs in one hit the reading tries (2^n assignments).</summary>
    public const int MostAbsorbs = 8;

    /// <summary>
    /// The fall's tolerance: <see cref="ToleranceBase"/> + 1 for each absorb. The log's parts are whole numbers (the writer
    /// truncates each part, <c>cvttss2si</c> 0x145295CD1) and so are its pools.
    /// </summary>
    public static double Tolerance(int absorbs) => ToleranceBase + absorbs;

    public const double ToleranceBase = 2.0;

    /// <summary>
    /// The crit of each absorb of <paramref name="parts"/> (log ID and the hit's part) the fall from <paramref name="before"/>
    /// to <paramref name="after"/> settles, by log ID; null when an absorb has no scaler (<paramref name="scalerOf"/>), there are
    /// more than <see cref="MostAbsorbs"/>, or no assignment fits.
    /// </summary>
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
