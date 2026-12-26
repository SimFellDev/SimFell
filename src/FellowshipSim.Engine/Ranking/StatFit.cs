using System.Runtime.Intrinsics;
using FellowshipSim.Core.Engine;

namespace FellowshipSim.Engine.Ranking;

internal sealed class StatFit
{
    private const int UnknownIdentity = -1;

    private const double SharedConstantRidge = 1e-9;
    private const double SharedLinearRidge = 1e-4;
    private const double IdentityConstantRidge = 1e-3;

    private static readonly double[] Ridges = [0.1, 0.3, 1, 3, 10, 30, 100, 300];

    private readonly record struct Axis(int Index, double Mean, double Deviation);

    private readonly record struct Term(int Place, double Value);

    private sealed record Solution(double[] Factors, double HeldOutVariance, double NoiseShare, double Ridge);

    private readonly IReadOnlyList<Axis> _axes;
    private readonly Dictionary<CandidateIdentity, int> _identities;
    private readonly int _shared;
    private readonly double[] _factors;

    public StatFit(IReadOnlyList<FitRow> rows)
    {
        if (rows.Count == 0) throw new ArgumentException("A fit needs at least one row.", nameof(rows));
        _axes = [.. Enumerable.Range(0, StatAxes.Count).Select(a => AxisOf(rows, a)).Where(a => a.Deviation > 0)];
        _identities = rows.Select(r => r.Identity).Distinct().Index().ToDictionary(i => i.Item, i => i.Index);
        _shared = _identities.Count * TermsOfAnIdentity;

        var terms = rows.Select(r => TermsOf(r)).ToList();
        var matrix = MatrixOf(terms);
        var sums = new double[matrix.Count];
        foreach (var (row, own) in rows.Zip(terms))
        {
            foreach (var term in own) sums[term.Place] += term.Value * row.Value;
        }
        var best = Ridges.Select(ridge => Solve(rows, terms, matrix, sums, ridge)).MinBy(s => s.HeldOutVariance)!;
        _factors = best.Factors;
        Ridge = best.Ridge;
        var noise = NoiseOf(rows.Select(r => r.Margin));
        Error = Math.Sqrt(Math.Max(noise * best.NoiseShare, best.HeldOutVariance - noise));
    }

    public double Error { get; }

    public double Ridge { get; }

    private int TermsOfAnIdentity => _axes.Count + 1;

    public int IdentityOf(CandidateIdentity identity) => _identities.GetValueOrDefault(identity, UnknownIdentity);

    public double Of(Vector256<int> axes, int identity)
    {
        Span<double> values = stackalloc double[_axes.Count];
        ValuesOf(axes, values);
        var shared = _shared;
        var sum = _factors[shared++];
        foreach (var value in values) sum += value * _factors[shared++];
        for (var axis = 0; axis < values.Length; axis++)
        {
            for (var other = axis; other < values.Length; other++) sum += values[axis] * values[other] * _factors[shared++];
        }
        if (identity == UnknownIdentity) return sum;
        var place = identity * TermsOfAnIdentity;
        sum += _factors[place++];
        foreach (var value in values) sum += value * _factors[place++];
        return sum;
    }

    public static double NoiseOf(IEnumerable<double> margins) => margins.Average(m => m * m) / (DpsMoments.ConfidenceZScore * DpsMoments.ConfidenceZScore);

    private static Axis AxisOf(IReadOnlyList<FitRow> rows, int axis)
    {
        var mean = rows.Average(r => (double)r.Axes[axis]);
        return new Axis(axis, mean, Math.Sqrt(rows.Average(r => (r.Axes[axis] - mean) * (r.Axes[axis] - mean))));
    }

    private void ValuesOf(Vector256<int> axes, Span<double> values)
    {
        for (var axis = 0; axis < values.Length; axis++) values[axis] = (axes[_axes[axis].Index] - _axes[axis].Mean) / _axes[axis].Deviation;
    }

    private Term[] TermsOf(FitRow row)
    {
        var identity = IdentityOf(row.Identity);
        var axes = _axes.Count;
        var terms = new Term[TermsOfAnIdentity + 1 + axes + axes * (axes + 1) / 2];
        var next = 0;
        Span<double> values = stackalloc double[axes];
        ValuesOf(row.Axes, values);

        var place = identity * TermsOfAnIdentity;
        terms[next++] = new Term(place++, 1);
        foreach (var value in values) terms[next++] = new Term(place++, value);
        var shared = _shared;
        terms[next++] = new Term(shared++, 1);
        foreach (var value in values) terms[next++] = new Term(shared++, value);
        for (var axis = 0; axis < axes; axis++)
        {
            for (var other = axis; other < axes; other++) terms[next++] = new Term(shared++, values[axis] * values[other]);
        }
        return terms;
    }

    private List<double[]> MatrixOf(IReadOnlyList<Term[]> terms)
    {
        var size = terms[0][^1].Place + 1;
        var matrix = Enumerable.Range(0, size).Select(place => new double[place + 1 - FirstOf(place)]).ToList();
        foreach (var own in terms)
        {
            for (var at = 0; at < own.Length; at++)
            {
                var row = matrix[own[at].Place];
                var first = FirstOf(own[at].Place);
                for (var other = 0; other <= at; other++) row[own[other].Place - first] += own[at].Value * own[other].Value;
            }
        }
        return matrix;
    }

    private int FirstOf(int place) => place < _shared ? place - place % TermsOfAnIdentity : 0;

    private double RidgeOf(int place, double ridge)
    {
        if (place < _shared) return place % TermsOfAnIdentity == 0 ? IdentityConstantRidge : ridge;
        if (place == _shared) return SharedConstantRidge;
        return place - _shared <= _axes.Count ? SharedLinearRidge : ridge;
    }

    private Solution Solve(IReadOnlyList<FitRow> rows, IReadOnlyList<Term[]> terms, IReadOnlyList<double[]> matrix, double[] sums, double ridge)
    {
        var solved = new SkylineCholesky(matrix, [.. Enumerable.Range(0, matrix.Count).Select(place => RidgeOf(place, ridge))]);
        var factors = solved.Solve(sums);
        var squares = 0.0;
        var noiseShare = 0.0;
        var values = new double[matrix.Count];
        foreach (var (row, own) in rows.Zip(terms))
        {
            Array.Clear(values);
            foreach (var term in own) values[term.Place] = term.Value;
            var leverage = solved.Forward(values, own[0].Place).Sum(v => v * v);
            noiseShare += leverage / (1 - leverage);
            var difference = (row.Value - own.Sum(t => t.Value * factors[t.Place])) / (1 - leverage);
            squares += difference * difference;
        }
        return new Solution(factors, squares / rows.Count, noiseShare / rows.Count, ridge);
    }
}
