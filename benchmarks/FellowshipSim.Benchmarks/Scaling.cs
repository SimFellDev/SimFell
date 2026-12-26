using System.Diagnostics;
using System.Runtime.InteropServices;
using FellowshipSim.Core.Engine;
using FellowshipSim.Engine.Replay;

namespace FellowshipSim.Benchmarks;

public static class Scaling
{
    private const string RunMode = "scale-run";
    private const int WorkloadArgument = 1;
    private const int IterationsArgument = 2;
    private const int ProcessorMaskArgument = 3;
    private const string DefaultIterations = "100000";
    private const string ProcessorCountVariable = "DOTNET_PROCESSOR_COUNT";
    private const string GcHeapCountVariable = "DOTNET_GCHeapCount";
    private const string GcHeapAffinitizeMaskVariable = "DOTNET_GCHeapAffinitizeMask";
    private const string HexadecimalFormat = "x";
    private const int PollIntervalMilliseconds = 1000;
    private const double BytesPerGigabyte = 1e9;
    private const int OldestGeneration = 2;
    private const int MaxListedProcessors = 2;
    private const int LogicalProcessorOffset = 14;
    private const int CoreIndexOffset = 15;
    private const int EfficiencyClassOffset = 18;
    private static readonly int[] DefaultCoreCounts = [1, 2, 4, 8];

    public static void Run(string[] args)
    {
        var workload = args.ElementAtOrDefault(WorkloadArgument) ?? Fight.SingleTargetWorkload;
        var iterations = int.Parse(args.ElementAtOrDefault(IterationsArgument) ?? DefaultIterations);
        var order = ProcessorOrder();
        var counts = args.ElementAtOrDefault(ProcessorMaskArgument) is { } list
            ? list.Split(',').Select(int.Parse).ToList()
            : DefaultCoreCounts.Where(n => n <= order.Count).ToList();

        Console.WriteLine($"{workload}, {iterations:N0} iterations. Logical processors, first chosen first: {string.Join(",", order)}");
        Console.WriteLine("cores  logical processors        wall s    CPU s   iter/s  efficiency  allocated GB   gen0  gen1  gen2  GC pause  peak GB");
        double? single = null;
        foreach (var cores in counts)
        {
            var chosen = order.Take(cores).ToList();
            var mask = chosen.Aggregate(0L, (m, p) => m | (1L << p));
            var start = new ProcessStartInfo(Environment.ProcessPath!)
            {
                RedirectStandardOutput = true,
                UseShellExecute = false,
            };
            foreach (var argument in new[] { RunMode, workload, iterations.ToString(), mask.ToString() }) start.ArgumentList.Add(argument);
            start.Environment[ProcessorCountVariable] = cores.ToString();
            start.Environment[GcHeapCountVariable] = cores.ToString(HexadecimalFormat);
            start.Environment[GcHeapAffinitizeMaskVariable] = mask.ToString(HexadecimalFormat);
            using var child = Process.Start(start)!;
            var output = child.StandardOutput.ReadToEndAsync();
            var clock = Stopwatch.StartNew();
            var peak = 0L;
            while (!child.WaitForExit(PollIntervalMilliseconds))
            {
                child.Refresh();
                try { peak = Math.Max(peak, child.WorkingSet64); }
                catch (InvalidOperationException) { break; }
                if (peak <= WorkingSetLimitBytes) continue;
                child.Kill(entireProcessTree: true);
                child.WaitForExit();
                Console.WriteLine($"{cores,5}  {Ranges(chosen),-22} aborted: working set passed {WorkingSetLimitBytes / BytesPerGigabyte:F0} GB after {clock.Elapsed.TotalSeconds:F0} s");
                break;
            }
            if (peak > WorkingSetLimitBytes) continue;
            var measurement = Measurement.Parse(output.Result.Trim().Split('\n').Last().Trim());
            var rate = iterations / measurement.WallSeconds;
            single ??= cores == 1 ? rate : null;
            var efficiency = single is { } one ? $"{rate / (one * cores),9:P0}" : "        -";
            Console.WriteLine($"{cores,5}  {Ranges(chosen),-22} {measurement.WallSeconds,9:F1} {measurement.CpuSeconds,8:F1} {rate,8:N0}  {efficiency}  {measurement.AllocatedBytes / BytesPerGigabyte,12:F1} {measurement.Gen0,6} {measurement.Gen1,5} {measurement.Gen2,5} {measurement.PausePercent,8:P1} {measurement.PeakWorkingSetBytes / BytesPerGigabyte,8:F2}");
        }
    }

    private const long WorkingSetLimitBytes = 8_000_000_000;

    public static void RunChild(string[] args)
    {
        var workload = args[WorkloadArgument];
        var iterations = int.Parse(args[IterationsArgument]);
        if (OperatingSystem.IsWindows() || OperatingSystem.IsLinux())
        {
            Process.GetCurrentProcess().ProcessorAffinity = (nint)long.Parse(args[ProcessorMaskArgument]);
        }

        var cores = System.Numerics.BitOperations.PopCount(ulong.Parse(args[ProcessorMaskArgument]));
        var work = Fight.MonteCarloWorkload(workload) is (int targets, bool idle)
            ? MonteCarlo(iterations, targets, idle, cores)
            : workload == Fight.FreeDiceWorkload
                ? FreeDice(iterations)
                : throw new ArgumentException($"Unknown workload '{workload}' (mc, mc8, mc-idle, mc8-idle or freedice)");

        var process = Process.GetCurrentProcess();
        var cpu = process.TotalProcessorTime;
        var allocated = GC.GetTotalAllocatedBytes(precise: true);
        var pause = GC.GetTotalPauseDuration();
        var youngCollections = GC.CollectionCount(0);
        var middleCollections = GC.CollectionCount(1);
        var oldCollections = GC.CollectionCount(OldestGeneration);
        var clock = Stopwatch.StartNew();
        work();
        clock.Stop();
        process.Refresh();
        var measurement = new Measurement(
            clock.Elapsed.TotalSeconds,
            (process.TotalProcessorTime - cpu).TotalSeconds,
            GC.GetTotalAllocatedBytes(precise: true) - allocated,
            GC.CollectionCount(0) - youngCollections, GC.CollectionCount(1) - middleCollections, GC.CollectionCount(OldestGeneration) - oldCollections,
            (GC.GetTotalPauseDuration() - pause).TotalSeconds / clock.Elapsed.TotalSeconds,
            process.PeakWorkingSet64);
        Console.WriteLine(measurement.ToString());
    }

    private static Action MonteCarlo(int iterations, int targets, bool idle, int cores)
    {
        var simulator = new MonteCarloSimulator(Fight.NewHero, Fight.Actions(idle));
        return () => simulator.Run(Fight.Duration, iterations, targets, Fight.Seeds, degreeOfParallelism: cores);
    }

    private static Action FreeDice(int iterations)
    {
        var script = ReplayScript.Load(FreeDiceBenchmarks.ScriptPath
            ?? throw new InvalidOperationException($"{FreeDiceBenchmarks.ScriptVariable} names no replay script"));
        return () => FreeDiceReplay.Run(script, iterations, Fight.Seeds.Run);
    }

    private sealed record Measurement(double WallSeconds, double CpuSeconds, long AllocatedBytes, int Gen0, int Gen1, int Gen2, double PausePercent, long PeakWorkingSetBytes)
    {
        private const int WallSecondsField = 0;
        private const int CpuSecondsField = 1;
        private const int AllocatedBytesField = 2;
        private const int Gen0Field = 3;
        private const int Gen1Field = 4;
        private const int Gen2Field = 5;
        private const int PausePercentField = 6;
        private const int PeakWorkingSetBytesField = 7;

        public override string ToString() =>
            FormattableString.Invariant($"{WallSeconds:R} {CpuSeconds:R} {AllocatedBytes} {Gen0} {Gen1} {Gen2} {PausePercent:R} {PeakWorkingSetBytes}");

        public static Measurement Parse(string line)
        {
            var fields = line.Split(' ');
            var culture = System.Globalization.CultureInfo.InvariantCulture;
            return new(double.Parse(fields[WallSecondsField], culture), double.Parse(fields[CpuSecondsField], culture), long.Parse(fields[AllocatedBytesField], culture), int.Parse(fields[Gen0Field], culture), int.Parse(fields[Gen1Field], culture), int.Parse(fields[Gen2Field], culture), double.Parse(fields[PausePercentField], culture), long.Parse(fields[PeakWorkingSetBytesField], culture));
        }
    }

    private readonly record struct CpuSet(int Logical, int Core, int Efficiency);

    private readonly record struct ThreadedCpuSet(int Logical, int Thread, int Efficiency, int Core);

    private static List<int> ProcessorOrder()
    {
        if (!OperatingSystem.IsWindows()) return Enumerable.Range(0, Environment.ProcessorCount).ToList();
        GetSystemCpuSetInformation(IntPtr.Zero, 0, out var length, IntPtr.Zero, 0);
        var buffer = Marshal.AllocHGlobal(length);
        try
        {
            if (!GetSystemCpuSetInformation(buffer, length, out length, IntPtr.Zero, 0)) throw new InvalidOperationException("GetSystemCpuSetInformation failed");
            var sets = new List<CpuSet>();
            for (var offset = 0; offset < length;)
            {
                var size = Marshal.ReadInt32(buffer, offset);
                sets.Add(new CpuSet(Marshal.ReadByte(buffer, offset + LogicalProcessorOffset), Marshal.ReadByte(buffer, offset + CoreIndexOffset), Marshal.ReadByte(buffer, offset + EfficiencyClassOffset)));
                offset += size;
            }
            return sets
                .GroupBy(s => s.Core)
                .SelectMany(core => core.OrderBy(s => s.Logical).Select((s, i) => new ThreadedCpuSet(s.Logical, i, s.Efficiency, s.Core)))
                .OrderBy(s => s.Thread).ThenByDescending(s => s.Efficiency).ThenBy(s => s.Core)
                .Select(s => s.Logical)
                .ToList();
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }

    private static string Ranges(List<int> processors)
    {
        if (processors.Count == Environment.ProcessorCount && processors.Count > MaxListedProcessors) return $"all {processors.Count}";
        if (processors.Count <= MaxListedProcessors) return string.Join(",", processors);
        var step = processors[1] - processors[0];
        var even = step > 0 && processors.Zip(processors.Skip(1)).All(p => p.Second - p.First == step);
        return even ? $"{processors[0]}-{processors[^1]}" + (step > 1 ? $" step {step}" : "") : string.Join(",", processors);
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemCpuSetInformation(IntPtr information, int bufferLength, out int returnedLength, IntPtr process, uint flags);
}
