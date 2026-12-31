using System.Diagnostics;
using System.Globalization;
using System.Text;
using Avalonia.Metal;
using Avalonia.Skia;
using SkiaSharp;

namespace Jilo.MacPrototype;

public readonly record struct Spread(int Count, double Mean, double P95, double Worst)
{
    public static Spread Of(IReadOnlyCollection<double> values)
    {
        if (values.Count == 0) return default;
        var sorted = values.Order().ToArray();
        return new(sorted.Length, sorted.Average(), sorted[(int)Math.Ceiling(sorted.Length * .95) - 1], sorted[^1]);
    }
    public override string ToString() => FormattableString.Invariant($"{Mean:F2} / {P95:F2} / {Worst:F2}");
}

// When frames were drawn, how long the canvas took and what asked for them. Written by the drawing thread and the window's.
public sealed class FrameLog
{
    // Wait: for the gate. Draw: CanvasRenderer.Draw, the commands for Skia. Whole: with Synchronous, also their work on the GPU
    public readonly record struct Frame(double At, double Wait, double Draw, double Whole);

    private readonly object own = new();
    private readonly List<Frame> frames = [];
    private readonly List<(double At, string Kind)> inputs = [];
    private readonly HashSet<int> surfaces = [];
    private string described = "";
    private int surfaceChanges;
    private int lastSurface;

    public bool Synchronous { get; set; }
    public string Description { get { lock (own) return described; } }
    public (int Different, int Changes) Surfaces { get { lock (own) return (surfaces.Count, surfaceChanges); } }
    public static double Now => Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency;

    public void Input(string kind) { lock (own) inputs.Add((Now, kind)); }

    internal void Describe(ISkiaSharpApiLease lease, SKCanvas canvas)
    {
        var context = lease.GrContext;
        string graphics = context is null ? "CPU, no GRContext" : $"GRContext backend {context.Backend}";
        string device = "";
        if (described.Length == 0 && context is not null)
            using (var platform = lease.TryLeasePlatformGraphicsApi())
                device = platform?.Context is IMetalDevice metal ? $"; {metal.GetType().Name}, MTLDevice \"{ObjC.Name(Handle(metal))}\"" : $"; {platform?.Context.GetType().Name}";
        var clip = canvas.DeviceClipBounds;
        lock (own)
        {
            if (described.Length == 0) described = $"{graphics}{device}; Skia {SkiaSharpVersion.Native}; matrix scale {canvas.TotalMatrix.ScaleX}, clip {clip}";
            // The managed object: a handle of a freed surface may come back
            int handle = System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(lease.SkSurface);
            surfaces.Add(handle);
            if (handle != lastSurface) surfaceChanges++;
            lastSurface = handle;
        }
    }

    // Avalonia keeps the handle to itself; a check may look
    private static nint Handle(IMetalDevice metal) => metal.GetType().GetProperty("Device")?.GetValue(metal) is nint handle ? handle : 0;

    internal void Drawn(long start, long held, ISkiaSharpApiLease lease)
    {
        double draw = Stopwatch.GetElapsedTime(held).TotalMilliseconds;
        if (Synchronous && lease.GrContext is { } context) context.Flush(submit: true, synchronous: true);
        double whole = Stopwatch.GetElapsedTime(held).TotalMilliseconds;
        lock (own) frames.Add(new(start * 1000.0 / Stopwatch.Frequency, Stopwatch.GetElapsedTime(start, held).TotalMilliseconds, draw, whole));
    }

    public IReadOnlyList<Frame> Take()
    {
        lock (own) { var taken = frames.ToArray(); frames.Clear(); return taken; }
    }

    public static Spread Intervals(IReadOnlyList<Frame> of) => Spread.Of([.. of.Zip(of.Skip(1), (a, b) => b.At - a.At)]);

    // Every gesture of the hand: inputs of one kind with no pause over 150 ms, and the frames drawn meanwhile
    public string Gestures()
    {
        var text = new StringBuilder("kind | ms | inputs | frames | interval mean/p95/worst, ms | late (over 1.5 of the median) | between inputs mean/p95/worst, ms | from an input to the next frame mean/p95/worst, ms | draw mean/p95/worst, ms\n");
        lock (own)
        {
            for (int i = 0; i < inputs.Count;)
            {
                int j = i;
                while (j + 1 < inputs.Count && inputs[j + 1].Kind == inputs[i].Kind && inputs[j + 1].At - inputs[j].At < 150) j++;
                double from = inputs[i].At, to = inputs[j].At;
                if (j - i >= 10)
                {
                    var drawn = frames.Where(f => f.At >= from && f.At <= to + 20).ToArray();
                    var gaps = drawn.Zip(drawn.Skip(1), (a, b) => b.At - a.At).ToArray();
                    double median = gaps.Length > 0 ? gaps.Order().ElementAt(gaps.Length / 2) : 0;
                    var asked = inputs[i..(j + 1)].Select(input => input.At).ToArray();
                    var pauses = asked.Zip(asked.Skip(1), (a, b) => b - a).ToArray();
                    // A pause of the hand asks for no frame. What is lost shows here: an input that waits long for its frame
                    var waits = asked.Select(a => frames.FirstOrDefault(f => f.At >= a).At - a).Where(wait => wait >= 0).ToArray();
                    text.AppendLine(string.Create(CultureInfo.InvariantCulture,
                        $"{inputs[i].Kind} | {to - from:F0} | {j - i + 1} | {drawn.Length} | {Spread.Of(gaps)} | {gaps.Count(g => g > 1.5 * median)} | {Spread.Of(pauses)} | {Spread.Of(waits)} | {Spread.Of([.. drawn.Select(f => f.Draw)])}"));
                }
                i = j + 1;
            }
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
