using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using Editor.Canvas;
using Editor.Core.Editing;
using Editor.Core.Model;
using SkiaSharp;

namespace Jilo.MacPrototype;

// Jilo's own canvas in an Avalonia window. The tools, the hit tests and the drawing are those of desktop/Canvas; here are
// only the pointer, the trackpad and the camera, a small part of what EditorWindow does for WPF.
public sealed class CanvasView : Control
{
    // Avalonia draws on a thread of its own, and a session belongs to one thread. Whoever reads or changes it holds the gate.
    // Nothing of Avalonia that waits for the compositor may be called under it.
    internal readonly object Gate = new();

    private EditorSession session = EditorSession.Empty();
    private Camera camera = new(1, 0, 0);
    private ICanvasTool? tool;
    private string? hover, hoverLink;
    private SKPoint? pointer;
    private Point? panFrom;
    private Point lastPress;
    private bool handHeld;
    private IPointer? captured;
    private MouseButton capturedButton;
    private readonly Dictionary<StandardCursorType, Cursor> cursors = [];

    public FrameLog Frames { get; } = new();
    public event Action? CameraChanged;
    public event Action<string, Point?>? TextAsked;
    public event Action? Pressed;
    public event Action<string>? Failed;

    public CanvasView()
    {
        Focusable = true;
        ClipToBounds = true;  // the renderer clears its field, and the surface is shared with the panel
        AddHandler(PointerTouchPadGestureMagnifyEvent, Magnified);
    }

    public EditorSession Session => session;
    public Camera View => camera;
    public bool Gesture => tool is not null;

    public void Use(EditorSession next)
    {
        ResetHand();
        CancelGesture();
        lock (Gate)
        {
            (hover, hoverLink) = (null, null);
            session = next;
        }
        Fit();
    }

    // Any change of the document or the selection
    public void Change(Action<EditorSession> change)
    {
        CancelGesture();
        lock (Gate)
        {
            change(session);
        }
        InvalidateVisual();
    }

    public T Read<T>(Func<EditorSession, T> read) { lock (Gate) return read(session); }

    // ---------- The camera ----------

    public void Fit()
    {
        if (Bounds.Width <= 0) return;
        lock (Gate) camera = SceneLayout.Fit(session, Bounds.Width, Bounds.Height, new Insets(0, 0, 0, 0));
        Moved();
    }

    public void Look(Camera at) { lock (Gate) camera = at; Moved(); }

    public void ScrollBy(double dx, double dy) { lock (Gate) camera = camera with { X = camera.X + dx, Y = camera.Y + dy }; Moved(); }

    public void ZoomAt(double factor, Point at)
    {
        lock (Gate) camera = camera.ZoomedAt(Math.Clamp(camera.Scale * factor, ZoomGlide.Least, ZoomGlide.Most), at.X, at.Y);
        Moved();
    }

    private void Moved()
    {
        InvalidateVisual();
        CameraChanged?.Invoke();
    }

    // ---------- The trackpad ----------

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        e.Handled = true;
        var raw = e.PlatformDeltaInfo;
        bool precise = raw.Unit == Avalonia.Input.Raw.PointerWheelPlatformDeltaUnit.Pixels;
        Frames.Input(precise ? e.IsInertial ? "inertia" : "scroll" : "wheel");
        if (e.KeyModifiers.HasFlag(KeyModifiers.Meta)) ZoomAt(Math.Exp((precise ? raw.Value.Y * .01 : e.Delta.Y * .15)), e.GetPosition(this));
        else if (precise) ScrollBy(raw.Value.X, raw.Value.Y);  // the points of the system, inertia included
        else ZoomAt(Math.Exp(e.Delta.Y * .15), e.GetPosition(this));  // a mouse with a wheel, as in Windows
        if (tool is not null) DragTo(e.GetPosition(this), e.KeyModifiers);
    }

    private void Magnified(object? sender, PointerDeltaEventArgs e)
    {
        e.Handled = true;
        Frames.Input("pinch");
        MagnifyAt(e.Delta.X, e.GetPosition(this), e.KeyModifiers);
    }

    internal void MagnifyAt(double delta, Point at, KeyModifiers keys)
    {
        ZoomAt(1 + delta, at);
        if (tool is not null) DragTo(at, keys);
    }

    // ---------- The pointer ----------

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (captured is not null) return;
        var point = e.GetCurrentPoint(this);
        var button = point.Properties.PointerUpdateKind switch
        {
            PointerUpdateKind.LeftButtonPressed => MouseButton.Left,
            PointerUpdateKind.MiddleButtonPressed => MouseButton.Middle,
            _ => MouseButton.None
        };
        if (button == MouseButton.None) return;
        Pressed?.Invoke();  // the words being typed are kept first
        Focus();
        e.Handled = true;
        if (button == MouseButton.Middle) panFrom = point.Position;
        else Press(point.Position, e.KeyModifiers, e.ClickCount == 2);
        if (tool is not null || panFrom is not null)
        {
            (captured, capturedButton) = (e.Pointer, button);
            e.Pointer.Capture(this);
        }
    }

    // What the left button does. The harness calls the same.
    public bool Press(Point at, KeyModifiers keys, bool twice)
    {
        PressResult press;
        lastPress = at;
        lock (Gate)
        {
            End(commit: false);
            press = CanvasInput.Press(session, camera, handHeld ? ToolChoice.Hand : ToolChoice.Move, at.X, at.Y, twice, keys.HasFlag(KeyModifiers.Shift),
                keys.HasFlag(KeyModifiers.Alt), keys.HasFlag(KeyModifiers.Meta));  // Cmd is Ctrl of Windows
            tool = press.Tool;
        }
        if (press.Pan) panFrom = at;
        if (press.FocusScreen) Fit();
        InvalidateVisual();
        if (press.Text is { } text) TextAsked?.Invoke(text, at);
        return true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (captured is not null && captured != e.Pointer) return;
        var at = e.GetPosition(this);
        if (panFrom is { } from)
        {
            Frames.Input("hand");
            panFrom = at;
            ScrollBy(at.X - from.X, at.Y - from.Y);
            return;
        }
        if (tool is not null) { Frames.Input("drag"); DragTo(at, e.KeyModifiers); return; }
        Hover(at);
    }

    public void DragTo(Point at, KeyModifiers keys)
    {
        bool changed = false;
        lock (Gate)
        {
            if (tool is null) return;
            pointer = new((float)at.X, (float)at.Y);
            changed |= tool.ControlChanged(camera, keys.HasFlag(KeyModifiers.Meta));
            changed |= tool.Update(camera, at.X, at.Y, keys.HasFlag(KeyModifiers.Shift), keys.HasFlag(KeyModifiers.Alt));
        }
        if (changed) InvalidateVisual();
    }

    private void Hover(Point at)
    {
        bool changed;
        HoverResult under;
        lock (Gate)
        {
            under = CanvasInput.Hover(session, camera, at.X, at.Y);
            changed = under.Layer != hover || under.Link != hoverLink || session.Selected.Count > 0;
            (hover, hoverLink, pointer) = (under.Layer, under.Link, new((float)at.X, (float)at.Y));
        }
        ShowCursor(under.Grip switch
        {
            _ when handHeld => StandardCursorType.Hand,
            Grip.Left or Grip.Right => StandardCursorType.SizeWestEast,
            Grip.Top or Grip.Bottom => StandardCursorType.SizeNorthSouth,
            Grip.Left | Grip.Top or Grip.Right | Grip.Bottom => StandardCursorType.TopLeftCorner,
            Grip.Right | Grip.Top or Grip.Left | Grip.Bottom => StandardCursorType.TopRightCorner,
            _ => StandardCursorType.Arrow
        });
        if (changed) InvalidateVisual();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (captured != e.Pointer) return;
        var kind = e.GetCurrentPoint(this).Properties.PointerUpdateKind;
        if (capturedButton == MouseButton.Left && kind != PointerUpdateKind.LeftButtonReleased ||
            capturedButton == MouseButton.Middle && kind != PointerUpdateKind.MiddleButtonReleased) return;
        e.Handled = true;
        ClearCapture();
        if (panFrom is null && tool is not null) { DragTo(e.GetPosition(this), e.KeyModifiers); Release(); }
        panFrom = null;
    }

    public void Release()
    {
        (string Key, bool AtClick)? typed;
        lock (Gate) typed = End(commit: true);
        InvalidateVisual();
        if (typed is { } text) TextAsked?.Invoke(text.Key, text.AtClick ? lastPress : null);
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        if (captured != e.Pointer) return;
        captured = null;
        panFrom = null;
        ResetHand();
        lock (Gate) End(commit: tool?.CommitOnLostCapture == true);
        InvalidateVisual();
    }

    private void ClearCapture()
    {
        var held = captured;
        captured = null;
        if (held?.Captured == this) held.Capture(null);
    }

    internal void CancelGesture()
    {
        if (tool is null && panFrom is null && captured is null) return;
        panFrom = null;
        lock (Gate) End(commit: false);
        ClearCapture();
        InvalidateVisual();
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        lock (Gate) (hover, hoverLink, pointer) = (null, null, null);
        InvalidateVisual();
    }

    // Under the gate
    private (string Key, bool AtClick)? End(bool commit)
    {
        if (tool is not { } ended) return null;
        tool = null;
        try
        {
            if (!commit || !ended.IsCurrent) return null;
            ended.Release();
            return ended.Typed;
        }
        catch (Exception ex) when (ex is InvalidOperationException or InvalidDataException)
        {
            Failed?.Invoke(ex.Message);
            return null;
        }
        finally { ended.Dispose(); }
    }

    // ---------- The keys of the canvas ----------

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        int step = e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? 10 : 1;
        bool plain = (e.KeyModifiers & ~KeyModifiers.Shift) == KeyModifiers.None;
        e.Handled = true;
        switch (e.Key)
        {
            case Key.Escape:
                if (tool is not null || panFrom is not null) CancelGesture();
                else Change(s => s.Select(null));
                ResetHand();
                break;
            case Key.Space when plain: handHeld = true; ShowCursor(StandardCursorType.Hand); break;
            case Key.Left when plain: Nudge(-step, 0); break;
            case Key.Right when plain: Nudge(step, 0); break;
            case Key.Up when plain: Nudge(0, -step); break;
            case Key.Down when plain: Nudge(0, step); break;
            case Key.D0 when e.KeyModifiers == KeyModifiers.Meta: Fit(); break;
            default: e.Handled = false; break;
        }
    }

    private void Nudge(int dx, int dy) { if (Read(s => s.CanEdit)) Change(s => s.Nudge(dx, dy)); }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        if (e.Key == Key.Space && handHeld) { e.Handled = true; ClearHandKey(); }
    }

    public void ResetHand()
    {
        if (panFrom is not null) CancelGesture();
        ClearHandKey();
    }

    private void ClearHandKey()
    {
        handHeld = false;
        Cursor = Cursor.Default;
    }

    protected override void OnLostFocus(FocusChangedEventArgs e)
    {
        base.OnLostFocus(e);
        ResetHand();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        CancelGesture();
        ResetHand();
        foreach (var cursor in cursors.Values) cursor.Dispose();
        cursors.Clear();
        base.OnDetachedFromVisualTree(e);
    }

    private void ShowCursor(StandardCursorType kind)
    {
        if (kind == StandardCursorType.Arrow) { Cursor = Cursor.Default; return; }
        if (!cursors.TryGetValue(kind, out var cursor)) cursors.Add(kind, cursor = new Cursor(kind));
        Cursor = cursor;
    }

    // ---------- Drawing ----------

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        if (e.PreviousSize.Width <= 0) Fit(); else InvalidateVisual();
    }

    public override void Render(DrawingContext context) => context.Custom(new Operation(this, new Rect(Bounds.Size)));

    // The state of the view is read when the frame is drawn, not when it is asked for: a finished gesture has let its pictures go
    private sealed class Operation(CanvasView view, Rect bounds) : ICustomDrawOperation
    {
        public Rect Bounds => bounds;
        public bool HitTest(Point p) => bounds.Contains(p);
        public bool Equals(ICustomDrawOperation? other) => false;
        public void Dispose() { }

        public void Render(ImmediateDrawingContext context)
        {
            if (context.TryGetFeature(typeof(ISkiaSharpApiLeaseFeature)) is not ISkiaSharpApiLeaseFeature feature)
                throw new InvalidOperationException("Avalonia does not draw with Skia here.");
            long started = Stopwatch.GetTimestamp();
            using var lease = feature.Lease();
            var canvas = lease.SkCanvas;
            view.Frames.Describe(lease, canvas);
            long ready = Stopwatch.GetTimestamp();
            long held;
            long drawn;
            lock (view.Gate)
            {
                held = Stopwatch.GetTimestamp();
                int kept = canvas.Save();
                canvas.ClipRect(new SKRect(0, 0, (float)bounds.Width, (float)bounds.Height));
                MacSurface.Draw(canvas, local => CanvasRenderer.Draw(local, view.session, view.camera, view.tool, view.hover, dots: true, view.hoverLink, view.pointer));
                canvas.RestoreToCount(kept);
                drawn = Stopwatch.GetTimestamp();
            }
            view.Frames.Drawn(started, ready, held, drawn, lease);
        }
    }

}
