using System.Diagnostics;
using System.Globalization;
using System.Text;
using Avalonia.Metal;
using Avalonia.Skia;
using SkiaSharp;

namespace Jilo.MacPrototype;

public readonly record struct Spread(int Count, double Mean, double P95, double P99, double Worst)
{
    public static Spread Of(IReadOnlyCollection<double> values)
    {
        if (values.Count == 0) return default;
        var sorted = values.Order().ToArray();
        return new(sorted.Length, sorted.Average(), sorted[(int)Math.Ceiling(sorted.Length * .95) - 1],
            sorted[(int)Math.Ceiling(sorted.Length * .99) - 1], sorted[^1]);
    }
    public override string ToString() => Count == 0 ? "—" : FormattableString.Invariant($"{Mean:F2} / {P95:F2} / {P99:F2} / {Worst:F2}");
}

// When frames were drawn, how long the canvas took and what asked for them. Written by the drawing thread and the window's.
public sealed class FrameLog
{
    // At: when canvas rendering starts. Setup: lease and diagnostics. Wait: for the gate.
    // Draw: recording the canvas commands. GpuWait: a synchronous flush, when explicitly enabled.
    public readonly record struct Frame(double At, double Setup, double Wait, double Draw, double GpuWait);

    internal const int SampleLimit = 32768;
    internal const int SurfaceLimit = 1024;
    private readonly object own = new();
    private readonly Queue<Frame> frames = [];
    private readonly Queue<(double At, string Kind)> inputs = [];
    private readonly HashSet<int> surfaces = [];
    private string described = "";
    private int surfaceChanges;
    private int? lastSurface;
    private int discardedFrames, discardedInputs;
    private volatile bool synchronous;

    public bool Synchronous { get => synchronous; set => synchronous = value; }
    public string Description { get { lock (own) return described; } }
    public (int Different, int Changes) Surfaces { get { lock (own) return (surfaces.Count, surfaceChanges); } }
    public static double Now => Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency;

    public void Input(string kind)
    {
        lock (own) Add(inputs, (Now, kind), ref discardedInputs);
    }

    private static void Add<T>(Queue<T> queue, T sample, ref int discarded)
    {
        if (queue.Count == SampleLimit) { queue.Dequeue(); discarded++; }
        queue.Enqueue(sample);
    }

    internal void Describe(ISkiaSharpApiLease lease, SKCanvas canvas)
    {
        string? description = null;
        if (Description.Length == 0)
        {
            var context = lease.GrContext;
            string graphics = context is null ? "CPU, no GRContext" : $"GRContext backend {context.Backend}";
            string device = "";
            if (context is not null)
                using (var platform = lease.TryLeasePlatformGraphicsApi())
                    device = platform?.Context is IMetalDevice metal ? $"; {metal.GetType().Name}, MTLDevice \"{ObjC.Name(Handle(metal))}\"" : $"; {platform?.Context.GetType().Name}";
            description = $"{graphics}{device}; Skia {SkiaSharpVersion.Native}; matrix scale {canvas.TotalMatrix.ScaleX}, clip {canvas.DeviceClipBounds}";
        }
        lock (own)
        {
            if (description is not null && described.Length == 0) described = description;
            // The managed object: a handle of a freed surface may come back
            int handle = System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(lease.SkSurface);
            if (surfaces.Count < SurfaceLimit) surfaces.Add(handle);
            if (lastSurface is { } previous && handle != previous) surfaceChanges++;
            lastSurface = handle;
        }
    }

    // Avalonia keeps the handle to itself; a check may look
    private static nint Handle(IMetalDevice metal) => metal.GetType().GetProperty("Device")?.GetValue(metal) is nint handle ? handle : 0;

    internal void Drawn(long start, long ready, long held, long drawn, ISkiaSharpApiLease lease)
    {
        double gpuWait = 0;
        if (Synchronous && lease.GrContext is { } context)
        {
            long flush = Stopwatch.GetTimestamp();
            context.Flush(submit: true, synchronous: true);
            gpuWait = Stopwatch.GetElapsedTime(flush).TotalMilliseconds;
        }
        var frame = new Frame(start * 1000.0 / Stopwatch.Frequency, Stopwatch.GetElapsedTime(start, ready).TotalMilliseconds,
            Stopwatch.GetElapsedTime(ready, held).TotalMilliseconds, Stopwatch.GetElapsedTime(held, drawn).TotalMilliseconds, gpuWait);
        lock (own) Add(frames, frame, ref discardedFrames);
    }

    public IReadOnlyList<Frame> Take() => Take(out _);

    public IReadOnlyList<Frame> Take(out int discarded)
    {
        lock (own)
        {
            var taken = frames.ToArray();
            frames.Clear();
            discarded = discardedFrames;
            discardedFrames = 0;
            return taken;
        }
    }

    public static Spread Intervals(IReadOnlyList<Frame> of) => Spread.Of([.. of.Zip(of.Skip(1), (a, b) => b.At - a.At)]);

    // Every gesture of the hand: inputs of one kind with no pause over 150 ms, and the frames drawn meanwhile
    public string Gestures()
    {
        Frame[] rendered;
        (double At, string Kind)[] received;
        int lostFrames, lostInputs;
        lock (own)
        {
            rendered = frames.ToArray();
            received = inputs.ToArray();
            (lostFrames, lostInputs) = (discardedFrames, discardedInputs);
        }
        var text = new StringBuilder($"discarded earlier samples: {lostFrames} frames, {lostInputs} inputs\n");
        text.AppendLine("timings in ms: mean/p95/p99/max");
        text.AppendLine("kind | ms | inputs | frames | interval | over 2× median | over 100 ms | between inputs | input to next frame start | draw");
        int frameIndex = 0;
        for (int i = 0; i < received.Length;)
        {
            int j = i;
            while (j + 1 < received.Length && received[j + 1].Kind == received[i].Kind && received[j + 1].At - received[j].At < 150) j++;
            double from = received[i].At, to = received[j].At;
            if (j - i >= 10)
            {
                while (frameIndex < rendered.Length && rendered[frameIndex].At < from) frameIndex++;
                int last = frameIndex;
                while (last < rendered.Length && rendered[last].At <= to + 20) last++;
                var drawn = rendered[frameIndex..last];
                var gaps = drawn.Zip(drawn.Skip(1), (a, b) => b.At - a.At).ToArray();
                double median = gaps.Length > 0 ? gaps.Order().ElementAt(gaps.Length / 2) : 0;
                var asked = received[i..(j + 1)].Select(input => input.At).ToArray();
                var pauses = asked.Zip(asked.Skip(1), (a, b) => b - a).ToArray();
                var waits = new List<double>();
                foreach (double at in asked)
                {
                    while (frameIndex < rendered.Length && rendered[frameIndex].At < at) frameIndex++;
                    if (frameIndex < rendered.Length) waits.Add(rendered[frameIndex].At - at);
                }
                text.AppendLine(string.Create(CultureInfo.InvariantCulture,
                    $"{received[i].Kind} | {to - from:F0} | {j - i + 1} | {drawn.Length} | {Spread.Of(gaps)} | {gaps.Count(g => g > 2 * median)} | {gaps.Count(g => g > 100)} | {Spread.Of(pauses)} | {Spread.Of(waits)} | {Spread.Of([.. drawn.Select(f => f.Draw)])}"));
            }
            i = j + 1;
        }
        return text.ToString();
    }
}

internal static partial class ObjC
{
    [System.Runtime.InteropServices.LibraryImport("/usr/lib/libobjc.dylib", StringMarshalling = System.Runtime.InteropServices.StringMarshalling.Utf8)]
    private static partial nint sel_registerName(string name);
    [System.Runtime.InteropServices.LibraryImport("/usr/lib/libobjc.dylib", EntryPoint = "objc_msgSend")]
    private static partial nint Send(nint target, nint selector);

    // [[device name] UTF8String]
    public static string Name(nint target) => target == 0 ? "?" :
        System.Runtime.InteropServices.Marshal.PtrToStringUTF8(Send(Send(target, sel_registerName("name")), sel_registerName("UTF8String"))) ?? "?";
}
