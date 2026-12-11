namespace FellowshipSim.Core.Engine;

public readonly struct ScheduledEvent
{
    private readonly SimulationKernel.Node _node;
    private readonly int _generation;
    private readonly SimTime _time;

    internal ScheduledEvent(SimulationKernel.Node node)
    {
        _node = node;
        _generation = node.Generation;
        _time = node.Time;
    }

    private bool Current => _node.Generation == _generation;

    public SimTime Time => Current ? _node.Time : _time;

    public bool IsPending => Current && !_node.HasFired;

    public void Cancel()
    {
        if (Current) _node.Kernel.Cancel(_node);
    }

    internal SimulationKernel.Node? NodeIfCurrent => Current ? _node : null;
}

public class SimulationKernel
{
    private Entry[] _heap = new Entry[64];
    private int _count;
    private long _sequence;
    private Node? _free;
    private Node? _dequeued;

    internal sealed class Node(SimulationKernel kernel)
    {
        public readonly SimulationKernel Kernel = kernel;
        public SimTime Time;
        public Action<SimulationContext>? Action;
        public PendingHit? Hit;
        public string Label = "";
        public int HeapIndex = -1;
        public int Generation;
        public bool HasFired;
        public Node? NextFree;
    }

    private readonly struct Entry(long milliseconds, long sequence, Node node)
    {
        public readonly long Milliseconds = milliseconds;
        public readonly long Sequence = sequence;
        public readonly Node Node = node;

        public bool Before(in Entry other) =>
            Milliseconds < other.Milliseconds || (Milliseconds == other.Milliseconds && Sequence < other.Sequence);
    }

    public int Count => _count;

    public ScheduledEvent ScheduleAt(SimTime time, Action<SimulationContext> action, string label = "") =>
        Push(time, action, null, label);

    public ScheduledEvent ScheduleAt(SimTime time, PendingHit hit, string label = "") => Push(time, null, hit, label);

    public SimTime? PeekNextTime() => _count > 0 ? _heap[0].Node.Time : null;

    public bool TryDequeueDue(SimTime maxTime, out ScheduledEvent ev)
    {
        if (TryDequeueNode(maxTime) is { } node)
        {
            ev = new ScheduledEvent(node);
            return true;
        }
        ev = default;
        return false;
    }

    internal Node? TryDequeueNode(SimTime maxTime)
    {
        if (_dequeued != null)
        {
            Free(_dequeued);
            _dequeued = null;
        }
        if (_count == 0) return null;
        var node = _heap[0].Node;
        if (node.Time > maxTime) return null;
        Pop();
        node.HasFired = true;
        _dequeued = node;
        return node;
    }

    internal bool Reschedule(ref ScheduledEvent ev, SimTime time, Action<SimulationContext> action)
    {
        if (ev.NodeIfCurrent is not { } node) return false;
        int i = node.HeapIndex;
        if (i < 0 || node.Hit != null) return false;
        node.Time = time;
        node.Action = action;
        var entry = new Entry(time.Milliseconds, _sequence++, node);
        if (i > 0 && entry.Before(_heap[(i - 1) >> 1])) SiftUp(i, entry);
        else SiftDown(i, entry, _count);
        ev = new ScheduledEvent(node);
        return true;
    }

    public void Clear()
    {
        for (int i = 0; i < _count; i++)
        {
            var node = _heap[i].Node;
            node.HeapIndex = -1;
            Free(node);
        }
        Array.Clear(_heap, 0, _count);
        _count = 0;
        _sequence = 0;
        if (_dequeued != null)
        {
            Free(_dequeued);
            _dequeued = null;
        }
    }

    private ScheduledEvent Push(SimTime time, Action<SimulationContext>? action, PendingHit? hit, string label)
    {
        var node = _free ?? new Node(this);
        _free = node.NextFree;
        node.NextFree = null;
        node.Time = time;
        node.Action = action;
        node.Hit = hit;
        node.Label = label;
        if (_count == _heap.Length) Array.Resize(ref _heap, _heap.Length * 2);
        SiftUp(_count++, new Entry(time.Milliseconds, _sequence++, node));
        return new ScheduledEvent(node);
    }

    private void Free(Node node)
    {
        node.Generation++;
        node.Action = null;
        node.Hit = null;
        node.HasFired = false;
        node.NextFree = _free;
        _free = node;
    }

    internal void Cancel(Node node)
    {
        int i = node.HeapIndex;
        if (i < 0) return;
        node.HeapIndex = -1;
        int last = --_count;
        var entry = _heap[last];
        _heap[last] = default;
        if (i < last)
        {
            if (i > 0 && entry.Before(_heap[(i - 1) >> 1])) SiftUp(i, entry);
            else SiftDown(i, entry, last);
        }
        Free(node);
    }

    private Node Pop()
    {
        var top = _heap[0].Node;
        top.HeapIndex = -1;
        int last = --_count;
        var entry = _heap[last];
        _heap[last] = default;
        if (last > 0) SiftDown(0, entry, last);
        return top;
    }

    private void SiftUp(int i, Entry entry)
    {
        while (i > 0)
        {
            int parent = (i - 1) >> 1;
            if (!entry.Before(_heap[parent])) break;
            Place(i, _heap[parent]);
            i = parent;
        }
        Place(i, entry);
    }

    private void SiftDown(int i, Entry entry, int count)
    {
        while (true)
        {
            int child = 2 * i + 1;
            if (child >= count) break;
            if (child + 1 < count && _heap[child + 1].Before(_heap[child])) child++;
            if (!_heap[child].Before(entry)) break;
            Place(i, _heap[child]);
            i = child;
        }
        Place(i, entry);
    }

    private void Place(int i, Entry entry)
    {
        _heap[i] = entry;
        entry.Node.HeapIndex = i;
    }
}
