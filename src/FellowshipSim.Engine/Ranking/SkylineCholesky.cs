namespace FellowshipSim.Engine.Ranking;

internal sealed class SkylineCholesky
{
    private readonly double[][] _rows;
    private readonly int[] _firsts;

    public SkylineCholesky(IReadOnlyList<double[]> matrixRows, IReadOnlyList<double> ridge)
    {
        _rows = [.. matrixRows.Select(row => (double[])row.Clone())];
        _firsts = [.. _rows.Select((row, at) => at + 1 - row.Length)];
        for (var at = 0; at < _rows.Length; at++)
        {
            var (row, first) = (_rows[at], _firsts[at]);
            row[^1] += ridge[at];
            for (var column = first; column < at; column++)
            {
                row[column - first] = (row[column - first] - Product(at, column)) / _rows[column][^1];
            }
            row[^1] = Math.Sqrt(row[^1] - Product(at, at));
        }
    }

    public double[] Solve(IReadOnlyList<double> values)
    {
        var solved = Forward(values);
        for (var at = solved.Length - 1; at >= 0; at--)
        {
            var (row, first) = (_rows[at], _firsts[at]);
            solved[at] /= row[^1];
            for (var column = first; column < at; column++) solved[column] -= row[column - first] * solved[at];
        }
        return solved;
    }

    public double[] Forward(IReadOnlyList<double> values, int start = 0)
    {
        var solved = new double[_rows.Length];
        for (var at = start; at < solved.Length; at++)
        {
            var (row, first) = (_rows[at], _firsts[at]);
            var rest = values[at];
            for (var column = Math.Max(start, first); column < at; column++) rest -= row[column - first] * solved[column];
            solved[at] = rest / row[^1];
        }
        return solved;
    }

    private double Product(int at, int column)
    {
        var (row, other) = (_rows[at], _rows[column]);
        var sum = 0.0;
        for (var place = Math.Max(_firsts[at], _firsts[column]); place < column; place++) sum += row[place - _firsts[at]] * other[place - _firsts[column]];
        return sum;
    }
}
