using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Editor.Canvas;
using Editor.Core.Editing;
using Editor.Core.Model;
using SkiaSharp;

namespace Jilo.MacPrototype;

// Checks and measurements in the real window, on the real graphics card. What a hand feels on the trackpad is not among them.
internal static class Harness
{
    private static bool good;

    private static void Check(bool passed, string what)
    {
        good &= passed;
        Console.WriteLine($"{(passed ? "PASS" : "FAIL")} {what}");
    }

    // ---------- Working copies ----------

    public static void Make(string folder, string samples)
    {
        Directory.CreateDirectory(folder);
        foreach (string name in new[] { "Boardroom", "Restaurant" }) Write(name, Document.Read(File.ReadAllText(Path.Combine(samples, name + ".json"))));
        Write("Large-20x50", Program.Large(20, 50));   // 1,000 layers in the project, as in most work
        Write("Large-3x1000", Program.Large(3, 1000)); // 1,000 on each page: the heavy case of desktop/Bench
        void Write(string name, Document document)
        {
            string target = Path.Combine(folder, name + ".jilo");
            if (File.Exists(target)) { Console.WriteLine($"kept {target}"); return; }
            ProjectFile.Create(target, document).Dispose();
            Console.WriteLine($"made {target}");
        }
    }

    // ---------- The scenario ----------

    public static async Task<int> Scenario(MainWindow window, string file, string folder, int screen)
    {
        good = true;
        Directory.CreateDirectory(folder);
        var view = window.View;
        string before = Hash(file);
        var numbers = Identity(Document.Read(File.ReadAllText(file)));
        foreach (var one in window.Screens.All) Console.WriteLine($"screen {one.DisplayName}: {one.Bounds}, scaling {one.Scaling}, main {one.IsPrimary}");
        await Stand(window, screen, 1200, 780);
        Console.WriteLine(view.Frames.Description);
        await Look("start");
        await Background("at the start");

        // The hand
        var camera = view.View;
        view.ScrollBy(-37, 21);
        Check(view.View == camera with { X = camera.X - 37, Y = camera.Y + 21 }, "two fingers: the canvas goes by the points of the system");
        var cursor = new Point(333, 222);
        var under = view.View.ToWorld(cursor.X, cursor.Y);
        using var pointer = new Pointer(1, PointerType.Mouse, true);
        view.RaiseEvent(Pinch(cursor, .37));
        var after = view.View.ToWorld(cursor.X, cursor.Y);
        Check(Math.Abs(under.X - after.X) < 1e-6 && Math.Abs(under.Y - after.Y) < 1e-6 &&
            Math.Abs(view.View.Scale - camera.Scale * 1.37) < 1e-6, "one routed pinch zooms once, keeping the point under the cursor");
        await Background("moved and zoomed");

        if (view.Parent is Panel host)
        {
            int index = host.Children.IndexOf(view);
            host.Children.RemoveAt(index);
            host.Children.Insert(index, view);
            window.UpdateLayout();
            view.Focus();
            camera = view.View;
            under = camera.ToWorld(cursor.X, cursor.Y);
            view.RaiseEvent(Pinch(cursor, .1));
            after = view.View.ToWorld(cursor.X, cursor.Y);
            Check(Math.Abs(under.X - after.X) < 1e-6 && Math.Abs(under.Y - after.Y) < 1e-6 &&
                Math.Abs(view.View.Scale - camera.Scale * 1.1) < 1e-6, "one pinch still zooms once at the cursor after reconnecting the canvas");
        }
        // One page close by: let go between two pages, a drag is dropped, as in Windows
        view.Look(Close(view));

        // Select and move the first button by its middle, the last one drawn there wins as for a person
        var (key, at) = view.Read(s =>
        {
            var page = SceneLayout.Place(s).First(p => p.Screen.Key == s.ActiveScreen);
            foreach (var layer in page.Screen.Layers.Where(l => l.Kind == "button" && s.HasText(l.Key)))
                if (s.PickAt(page.Screen, layer.X + layer.Width / 2, layer.Y + layer.Height / 2) == layer.Key)
                    return (layer.Key, view.View.ToView(page.X + layer.X + layer.Width / 2, page.Y + layer.Y + layer.Height / 2));
            throw new InvalidOperationException("No button to take.");
        });
        var point = new Point(at.X, at.Y);
        // Towards the middle of the page, so that it stays on it
        var way = new Vector(Math.Sign(view.Bounds.Width / 2 - point.X) * 46, Math.Sign(view.Bounds.Height / 2 - point.Y) * 31);
        var rect = view.Read(s => s.RectOf(key));
        view.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Space });
        view.RaiseEvent(new FocusChangedEventArgs(InputElement.LostFocusEvent) { OldFocusedElement = view });
        view.Press(point, KeyModifiers.None, twice: false);
        Check(view.Gesture, "losing focus with Space held restores the move tool");
        view.DragTo(point + way, KeyModifiers.Meta);
        view.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape });
        Check(!view.Gesture && view.Read(s => s.RectOf(key)) == rect, "Escape discards an active move");

        camera = view.View;
        view.Press(point, KeyModifiers.None, twice: false);
        view.DragTo(point + way, KeyModifiers.Meta);
        view.RaiseEvent(Pinch(point + way / 2, .2, KeyModifiers.Meta));
        Check(view.Gesture && Math.Abs(view.View.Scale - camera.Scale * 1.2) < 1e-6, "pinching during a move leaves the move active and zooms once");
        view.CancelGesture();
        view.Look(camera);
        Check(view.Read(s => s.RectOf(key)) == rect, "cancelling a move after pinch restores its rectangle");

        view.Press(point, KeyModifiers.None, twice: false);
        view.Release();
        Check(view.Read(s => s.Selection) == key && view.Read(s => s.RectOf(key)) == rect, $"a click selects '{key}' and moves nothing");
        view.Press(point, KeyModifiers.None, twice: false);
        view.DragTo(point + way / 2, KeyModifiers.Meta);
        view.DragTo(point + way, KeyModifiers.Meta);
        await Look("drag");
        view.Release();
        var moved = view.Read(s => s.RectOf(key));
        Check(moved != rect && (moved.Width, moved.Height) == (rect.Width, rect.Height), $"a drag moves it from {rect.X},{rect.Y} to {moved.X},{moved.Y}");

        // The words
        point += way;
        string words = view.Read(s => s.TextOf(key));
        view.Press(point, KeyModifiers.None, twice: true);
        Check(window.Words.Box is { IsFocused: true }, "a double click opens the field, it has the keyboard");
        await Look("text-open");
        if (window.Words.Box is { } box)
        {
            box.SelectAll();
            box.RaiseEvent(new TextInputEventArgs { RoutedEvent = InputElement.TextInputEvent, Text = "Привет, Jilo" });
            Check(box.Text == "Привет, Jilo" && view.Read(s => s.TextOf(key)) == words, "mixed Cyrillic and Latin input stays in the field until confirmation");
            box.Undo();
            Check(box.Text == words, "undo inside the field restores its text");
            box.Redo();
            Check(box.Text == "Привет, Jilo", "redo inside the field restores the typed text");
        }
        await Look("text-typed");
        window.Words.Finish(keep: true);
        await Look("text-kept");
        Check(view.Read(s => s.TextOf(key)) == "Привет, Jilo", "the typed words are in the project");
        view.Change(s => s.Undo());
        Check(view.Read(s => s.TextOf(key)) == words && view.Read(s => s.RectOf(key)) == moved, "undo takes the words back in one step, the move stays");
        view.Change(s => s.Undo());
        Check(view.Read(s => s.RectOf(key)) == rect, "the second undo takes the move back");
        view.Change(s => { s.Redo(); s.Redo(); });

        // A copy, opened again
        string copy = Path.Combine(folder, $"copy-{Guid.NewGuid():N}.jilo");
        window.SaveCopy(copy);
        var written = view.Read(s => s.Document);
        window.OpenProject(copy);
        var read = view.Read(s => s.Document);
        Check(read.Serialize() == written.Serialize(), "the copy opened again is the same project");
        var again = Identity(read);
        Check(numbers.SequenceEqual(again), $"keys, numbers and links are as in the original: {numbers.Count} values, {written.Behavior?.Links.Count ?? 0} links");
        Check(view.Read(s => s.TextOf(key)) == "Привет, Jilo" && view.Read(s => s.RectOf(key)) == moved, "the edits are in the copy");
        Check(Hash(file) == before, "the opened file has not changed");

        // Another size of the window
        foreach (var (width, height) in new[] { (820, 560), (1400, 800), (1200, 780) })
        {
            await Stand(window, screen, width, height);
            await Background($"window {width} x {height}, the view as it was");
            view.Fit();
            await Background($"window {width} x {height}, all pages");
        }
        view.Fit();
        view.Change(s => s.Select(key));
        await Look("end");
        Console.WriteLine(good ? "SCENARIO PASS" : "SCENARIO FAIL");
        return good ? 0 : 1;

        // position is of the canvas; Avalonia counts the position of an event from the window
        PointerDeltaEventArgs Pinch(Point position, double delta, KeyModifiers keys = KeyModifiers.None)
            => new(InputElement.PointerTouchPadGestureMagnifyEvent, view, pointer, window, view.TranslatePoint(position, window)!.Value, 0, new(), keys, new Vector(delta, 0));

        async Task<SKBitmap> Look(string name)
        {
            var picture = await window.Probe.Take();
            using var data = picture.Encode(SKEncodedImageFormat.Png, 100);
            await File.WriteAllBytesAsync(Path.Combine(folder, $"{name}@{window.RenderScaling}x.png"), data.ToArray());
            return picture;
        }

        // The panel keeps its colour and the canvas is what the renderer alone would draw, to the right and the lower edge
        async Task Background(string when)
        {
            using var shown = await window.Probe.Take();
            float scale = (float)window.RenderScaling;
            int left = (int)(MainWindow.PanelWidth * scale), line = (int)scale, spoiled = 0;
            var color = new SKColor(MainWindow.PanelColor.R, MainWindow.PanelColor.G, MainWindow.PanelColor.B);
            for (int y = 0; y < shown.Height; y++) for (int x = 0; x < left - line; x++) if (Far(shown.GetPixel(x, y), color) > 1) spoiled++;
            Check(spoiled == 0, $"background, {when}: {spoiled} spoiled pixels of the panel");
            using var expected = Alone(view, shown.Width - left, shown.Height, scale);
            var places = view.Read(SceneLayout.Place);
            int off = 0, edge = 0, worst = 0;
            for (int y = 0; y < shown.Height; y++)
                for (int x = left; x < shown.Width; x++)
                {
                    int far = Far(shown.GetPixel(x, y), expected.GetPixel(x - left, y));
                    worst = Math.Max(worst, far);
                    if (far > 24) { off++; if (x >= shown.Width - 40 * scale && InField(x - left, y)) edge++; }
                }
            // Between the pages and their names there is the field alone
            bool InField(int x, int y)
            {
                var (worldX, worldY) = view.View.ToWorld(x / scale, y / scale);
                var size = view.Session.Size;
                double names = 40 / view.View.Scale;
                return !places.Any(p => worldX >= p.X - 12 / view.View.Scale && worldX <= p.X + size.Width + 12 / view.View.Scale && worldY >= p.Y - names && worldY <= p.Y + size.Height + 12 / view.View.Scale);
            }
            double share = 100.0 * off / ((shown.Width - left) * shown.Height);
            Check(edge == 0 && share < .5, FormattableString.Invariant($"canvas, {when}: {shown.Width}x{shown.Height} px at {scale}x against a drawing in memory: {share:F3} % of pixels differ by over 24 of 255, the worst by {worst}, {edge} of them in the field at the right edge"));
        }
    }

    // The first page nearly fills the canvas, as a person works
    private static Camera Close(CanvasView view)
    {
        var page = view.Read(s => SceneLayout.Place(s)[0]);
        var size = view.Read(s => s.Size);
        double near = Math.Min(view.Bounds.Width / size.Width, view.Bounds.Height / size.Height) * .9;
        return new Camera(near, view.Bounds.Width / 2 - (page.X + size.Width / 2.0) * near, view.Bounds.Height / 2 - (page.Y + size.Height / 2.0) * near);
    }

    // The same view drawn by the same renderer in memory, at the scale of the screen
    private static SKBitmap Alone(CanvasView view, int width, int height, float scale)
    {
        using var surface = SKSurface.Create(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul));
        surface.Canvas.Scale(scale);
        lock (view.Gate) CanvasRenderer.Draw(surface.Canvas, view.Session, view.View, hover: null, dots: true);
        using var image = surface.Snapshot();
        return SKBitmap.FromImage(image);
    }

    private static int Far(SKColor a, SKColor b) => Math.Max(Math.Abs(a.Red - b.Red), Math.Max(Math.Abs(a.Green - b.Green), Math.Abs(a.Blue - b.Blue)));

    private static string Hash(string file) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)));

    // Every key, number and end of a link with its place in the project
    private static List<string> Identity(Document document)
    {
        var names = new HashSet<string> { "key", "id", "ids", "objectId", "controlId", "source", "target", "event", "action", "startPage", "kind", "component", "integrations", "resources" };
        var found = new List<string>();
        Walk(JsonNode.Parse(document.Serialize()), "", inside: false);
        return found;
        void Walk(JsonNode? node, string place, bool inside)
        {
            if (node is JsonObject all) foreach (var (name, value) in all) Walk(value, $"{place}/{name}", inside || names.Contains(name));
            else if (node is JsonArray list) for (int i = 0; i < list.Count; i++) Walk(list[i], $"{place}[{i}]", inside);
            else if (inside) found.Add($"{place}={node?.ToJsonString()}");
        }
    }

    // On a screen of the wanted scale: 2 for Retina, 1 for a usual one, 0 wherever it is
    private static async Task Stand(MainWindow window, int scale, int width, int height)
    {
        if (scale > 0)
        {
            // Avalonia 12.2.2 gives Scaling 1 for every screen of a Mac, so the window itself is asked on each of them
            foreach (var screen in window.Screens.All)
            {
                window.Position = new PixelPoint(screen.WorkingArea.X + 20, screen.WorkingArea.Y + 20);
                await Task.Delay(400);
                if (Math.Abs(window.RenderScaling - scale) < .01) break;
            }
        }
        window.Topmost = true;  // a window under others gets no frames from the system
        await Task.Delay(300);
        (window.Width, window.Height) = (width, height);
        window.Activate();
        await Task.Delay(500);
        if (scale > 0 && Math.Abs(window.RenderScaling - scale) > .01) throw new InvalidOperationException($"The window has the scale {window.RenderScaling}, not {scale}.");
    }

    // ---------- Measurements ----------

    private static void Watch(MainWindow window)
    {
        // A window that went to another screen measures nothing: every such move is told
        window.ScalingChanged += (_, _) => Console.WriteLine($"INVALID: the window went to scale {window.RenderScaling} at {window.Position}");
        window.PositionChanged += (_, e) => Console.WriteLine($"moved to {e.Point}, scale {window.RenderScaling}");
    }

    // Where long pauses between frames come from. No file: a rectangle of Avalonia's own moves in the same window, without the
    // canvas. Every pause over 30 ms is told with what was known of it.
    public static async Task<int> Stalls(MainWindow window, string? file, int screen, double seconds, double? refreshHz = null)
    {
        await Stand(window, screen, 1440, 840);
        Watch(window);
        var view = window.View;
        Avalonia.Media.TranslateTransform? moves = null;
        var close = default(Camera);
        if (file is null)
        {
            moves = new();
            window.Content = new Border { Width = 200, Height = 200, Background = Avalonia.Media.Brushes.SteelBlue, RenderTransform = moves };
        }
        else { window.OpenProject(file); close = Close(view); view.Look(close); }
        await Task.Delay(1000);
        var ticks = new List<(double At, double Pause, int Collections, bool Active)>();
        var done = new TaskCompletionSource();
        double start = FrameLog.Now;
        view.Frames.Take();
        void Next(TimeSpan _)
        {
            double now = FrameLog.Now;
            ticks.Add((now, GC.GetTotalPauseDuration().TotalMilliseconds, GC.CollectionCount(0), window.IsActive));
            if (now - start > seconds * 1000 || ticks.Count == FrameLog.SampleLimit) { done.SetResult(); return; }
            double x = 160 * Math.Sin((now - start) * .004);
            if (moves is not null) moves.X = x; else view.Look(close with { X = close.X + x });
            window.RequestAnimationFrame(Next);
        }
        window.RequestAnimationFrame(Next);
        await done.Task;
        var frames = view.Frames.Take(out int discarded);
        var gaps = ticks.Zip(ticks.Skip(1), (a, b) => b.At - a.At).ToArray();
        double period = FramePeriod(gaps, refreshHz);
        if (discarded > 0 || ticks.Count == FrameLog.SampleLimit)
            Console.WriteLine($"Measurement reached the sample limit; {discarded} earlier canvas frames were discarded.");
        Console.WriteLine(FormattableString.Invariant($"{(file is null ? "Avalonia alone" : Path.GetFileName(file))}, scale {window.RenderScaling}: {ticks.Count} animation callbacks; intervals (mean/p95/p99/max) {Spread.Of(gaps)} ms; period ({PeriodSource(refreshHz)}) {period:F2} ms; over two periods: {gaps.Count(g => g > 2 * period)}; over 30 ms: {gaps.Count(g => g > 30)}; over 100 ms: {gaps.Count(g => g > 100)}"));
        int frameIndex = 0;
        for (int i = 1; i < ticks.Count; i++)
            if (gaps[i - 1] > 30)
            {
                var (a, b) = (ticks[i - 1], ticks[i]);
                while (frameIndex < frames.Count && frames[frameIndex].At < a.At) frameIndex++;
                var drawn = frames.Skip(frameIndex).TakeWhile(f => f.At < b.At);
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  at {a.At - start:F0} ms: {b.At - a.At:F0} ms; pause of GC {b.Pause - a.Pause:F1}, collections {b.Collections - a.Collections}; canvas {string.Join(", ", drawn.Select(f => $"{f.Draw:F1} at +{f.At - a.At:F0}"))}; window active {a.Active}"));
            }
        return 0;
    }

    public static async Task<int> Bench(MainWindow window, IReadOnlyList<string> files, int screen, double seconds, string? only, double? refreshHz = null)
    {
        await Stand(window, screen, 1440, 840);
        Watch(window);
        var view = window.View;
        Console.WriteLine($"{window.View.Frames.Description}\nwindow {window.Bounds.Width:F0} x {window.Bounds.Height:F0}, scale {window.RenderScaling}, .NET {Environment.Version}; timings in ms: mean / p95 / p99 / max; frame period source: {PeriodSource(refreshHz)}");
        Console.WriteLine("| project | action | frames | interval | period (ms) | over two periods | over 100 ms | setup | gate wait | canvas commands | synchronous GPU flush | UI step |\n|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|");
        foreach (string file in files)
        {
            window.OpenProject(file);
            view.Fit();
            await Task.Delay(400);
            var fit = view.View;
            var middle = new Point(view.Bounds.Width / 2, view.Bounds.Height / 2);
            var page = view.Read(s => SceneLayout.Place(s)[0]);
            var close = Close(view);
            string name = Path.GetFileNameWithoutExtension(file);
            await Row(name, "pan, one page", close, i => view.Look(close with { X = close.X + 160 * Math.Sin(i * .05), Y = close.Y + 90 * Math.Sin(i * .037) }));
            await Row(name, "zoom, one page", close, i => { view.Look(close); view.ZoomAt(Math.Exp(.7 * Math.Sin(i * .03)), middle); });
            await Row(name, "pan, all pages", fit, i => view.Look(fit with { X = fit.X + 160 * Math.Sin(i * .05), Y = fit.Y + 90 * Math.Sin(i * .037) }));
            // One layer dragged by the hand's own tool
            view.Look(close);
            var spot = view.Read(s =>
            {
                foreach (var layer in page.Screen.Layers.Reverse())
                    if (s.PickAt(page.Screen, layer.X + layer.Width / 2, layer.Y + layer.Height / 2) == layer.Key)
                        return close.ToView(page.X + layer.X + layer.Width / 2, page.Y + layer.Y + layer.Height / 2);
                throw new InvalidOperationException("No layer to drag.");
            });
            var at = new Point(spot.X, spot.Y);
            view.Press(at, KeyModifiers.None, twice: false);
            await Row(name, "drag a layer", close, i =>
            {
                view.DragTo(at + new Vector(120 * Math.Sin(i * .05) + 5, 60 * Math.Sin(i * .037) + 5), KeyModifiers.None);
                view.InvalidateVisual();  // held by a snap the layer stands still and asks for no frame: that is not a late one
            });
            view.CancelGesture();

            async Task Row(string project, string action, Camera from, Action<int> step)
            {
                if (only is not null && !action.StartsWith(only, StringComparison.Ordinal)) return;
                if (!view.Gesture) view.Look(from);
                view.Frames.Synchronous = false;
                var (free, steps) = await Run(step);
                view.Frames.Synchronous = true;
                IReadOnlyList<FrameLog.Frame> waited;
                try { (waited, _) = await Run(step); }
                finally { view.Frames.Synchronous = false; }
                var gaps = free.Zip(free.Skip(1), (a, b) => b.At - a.At).ToArray();
                double period = FramePeriod(gaps, refreshHz);
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"| {project} | {action} | {free.Count} | {Spread.Of(gaps)} | {period:F2} | {gaps.Count(g => g > 2 * period)} | {gaps.Count(g => g > 100)} | {Spread.Of([.. free.Select(f => f.Setup)])} | {Spread.Of([.. free.Select(f => f.Wait)])} | {Spread.Of([.. free.Select(f => f.Draw)])} | {Spread.Of([.. waited.Where(f => f.GpuWait > 0).Select(f => f.GpuWait)])} | {Spread.Of(steps)} |"));
            }

            // A step for every frame Avalonia gives, as the trackpad does
            async Task<(IReadOnlyList<FrameLog.Frame>, List<double>)> Run(Action<int> step)
            {
                var done = new TaskCompletionSource();
                var steps = new List<double>();
                view.Frames.Take();
                double start = FrameLog.Now;
                int i = 0;
                void Next(TimeSpan _)
                {
                    if (i == 10) view.Frames.Take();  // the first frames warm the caches up
                    double from = FrameLog.Now;
                    if (from - start > seconds * 1000 || steps.Count == FrameLog.SampleLimit) { done.SetResult(); return; }
                    step(i++);
                    if (i > 10) steps.Add(FrameLog.Now - from);
                    window.RequestAnimationFrame(Next);
                }
                window.RequestAnimationFrame(Next);
                await done.Task;
                var frames = view.Frames.Take(out int discarded);
                if (discarded > 0 || steps.Count == FrameLog.SampleLimit)
                    Console.WriteLine($"Measurement reached the sample limit; {discarded} earlier canvas frames were discarded.");
                return (frames, steps);
            }
        }
        var (different, changes) = view.Frames.Surfaces;
        Console.WriteLine($"SKSurface: {changes} changes between frames, {(different == FrameLog.SurfaceLimit ? "at least " : "")}{different} distinct surface identities");
        return 0;
    }

    private static double FramePeriod(double[] gaps, double? refreshHz)
        => refreshHz is > 0 ? 1000 / refreshHz.Value : gaps.Length > 0 ? gaps.Order().ElementAt(gaps.Length / 2) : 0;

    private static string PeriodSource(double? refreshHz)
        => refreshHz is > 0 ? FormattableString.Invariant($"supplied display rate {refreshHz} Hz") : "observed median interval";
}
