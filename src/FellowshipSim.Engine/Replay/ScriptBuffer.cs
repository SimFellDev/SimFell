using System.Buffers;

namespace FellowshipSim.Engine.Replay;

internal sealed class ScriptBuffer(int firstChunk = ScriptBuffer.DefaultFirstChunk) : IBufferWriter<byte>
{
    public const int DefaultFirstChunk = 4096;

    private const int MaxChunk = 1 << 20;

    private readonly List<byte[]> _chunks = [];
    private readonly List<long> _starts = [];
    private readonly List<int> _lengths = [];

    public long Length { get; private set; }

    public void Advance(int count)
    {
        _lengths[^1] += count;
        Length += count;
    }

    public Memory<byte> GetMemory(int sizeHint = 0) => Room(sizeHint).AsMemory(_lengths[^1]);

    public Span<byte> GetSpan(int sizeHint = 0) => Room(sizeHint).AsSpan(_lengths[^1]);

    private byte[] Room(int sizeHint)
    {
        sizeHint = Math.Max(sizeHint, 1);
        if (_chunks.Count > 0 && _chunks[^1].Length - _lengths[^1] >= sizeHint) return _chunks[^1];
        var size = _chunks.Count == 0 ? firstChunk : Math.Min(_chunks[^1].Length * 2, MaxChunk);
        var chunk = new byte[Math.Max(size, sizeHint)];
        _chunks.Add(chunk);
        _starts.Add(Length);
        _lengths.Add(0);
        return chunk;
    }

    public void CopyTo(long start, Span<byte> destination)
    {
        var chunk = _starts.BinarySearch(start);
        if (chunk < 0) chunk = ~chunk - 1;
        while (destination.Length > 0)
        {
            var from = (int)(start - _starts[chunk]);
            var count = Math.Min(_lengths[chunk] - from, destination.Length);
            _chunks[chunk].AsSpan(from, count).CopyTo(destination);
            destination = destination[count..];
            start += count;
            chunk++;
        }
    }

    public void CopyTo(Span<byte> destination)
    {
        for (var i = 0; i < _chunks.Count; i++)
        {
            _chunks[i].AsSpan(0, _lengths[i]).CopyTo(destination);
            destination = destination[_lengths[i]..];
        }
    }
}
