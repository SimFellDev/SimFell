using FellowshipSim.Engine.BulkSim;

namespace FellowshipSim.Cli;

public sealed class BulkSimProgressLine(TextWriter writer) : IProgress<BulkSimProgress>
{
    private int _width;

    public void Report(BulkSimProgress value)
    {
        string text = value.Text;
        writer.Write('\r' + text.PadRight(_width));
        writer.Flush();
        _width = Math.Max(_width, text.Length);
    }

    public void Clear()
    {
        if (_width == 0) return;
        writer.Write('\r' + new string(' ', _width) + '\r');
        writer.Flush();
        _width = 0;
    }
}
