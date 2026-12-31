using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using SkiaSharp;

namespace Jilo.MacPrototype;

// Stands over the whole window and draws nothing. Asked for, it takes the pixels of the real surface after everything
// under it is drawn there: what the graphics card made, not a second drawing in memory.
public sealed class SnapshotProbe : Control
{
    private TaskCompletionSource<SKBitmap>? asked;

    public SnapshotProbe() => IsHitTestVisible = false;

    public async Task<SKBitmap> Take()
    {
        asked = new(TaskCreationOptions.RunContinuationsAsynchronously);
        InvalidateVisual();
        try { return await asked.Task.WaitAsync(TimeSpan.FromSeconds(5)); }
        finally { asked = null; InvalidateVisual(); }
    }

    public override void Render(DrawingContext context)
    {
        if (asked is { } wanted) context.Custom(new Operation(wanted, new Rect(Bounds.Size)));
    }

    private sealed class Operation(TaskCompletionSource<SKBitmap> wanted, Rect bounds) : ICustomDrawOperation
    {
        public Rect Bounds => bounds;
        public bool HitTest(Point p) => false;
        public bool Equals(ICustomDrawOperation? other) => false;
        public void Dispose() { }
        public void Render(ImmediateDrawingContext context)
        {
            if (wanted.Task.IsCompleted) return;
            try
            {
                using var lease = ((ISkiaSharpApiLeaseFeature)context.TryGetFeature(typeof(ISkiaSharpApiLeaseFeature))!).Lease();
                using var image = lease.SkSurface!.Snapshot();
                using var memory = image.ToRasterImage(ensurePixelData: true) ?? throw new InvalidOperationException("The surface cannot be read.");
                wanted.TrySetResult(SKBitmap.FromImage(memory));
            }
            catch (Exception ex) { wanted.TrySetException(ex); }
        }
    }
}
