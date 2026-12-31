using Editor.Canvas;
using Editor.Core.Editing;
using Editor.Core.Model;
using SkiaSharp;

namespace Jilo.MacPrototype;

// The canvas on a part of a shared surface must look exactly as on a surface of its own, and touch nothing beside it.
internal static class FieldCheck
{
    private static readonly SKColor Beside = new(10, 200, 30);

    public static bool Run()
    {
        bool good = true;
        // Left and top in pixels of the surface, as Avalonia gives them; the last one is a repaint of a part of the canvas
        foreach (var (scale, left, top) in new[] { (1f, 0, 0), (1f, 240, 0), (2f, 480, 0), (2f, 480, 56), (1.5f, 361, 33) })
        {
            int width = 700, height = 500;
            using var alone = Draw(width, height, 0, 0, width, height, scale, null);
            using var shared = Draw(left + width + 40, top + height + 20, left, top, width, height, scale, null);
            good &= Report($"scale {scale}, canvas at {left},{top}", alone, shared, left, top, width, height);
            var part = SKRectI.Create(left + 211, top + 97, 180, 140);
            using var repainted = Draw(left + width + 40, top + height + 20, left, top, width, height, scale, part);
            good &= Report($"scale {scale}, canvas at {left},{top}, a part repainted", alone, repainted, left, top, width, height);
        }
        return good;
    }

    private static SKBitmap Draw(int surfaceWidth, int surfaceHeight, int left, int top, int width, int height, float scale, SKRectI? then)
    {
        using var surface = SKSurface.Create(new SKImageInfo(surfaceWidth, surfaceHeight, SKColorType.Bgra8888, SKAlphaType.Premul));
        var canvas = surface.Canvas;
        canvas.Clear(Beside);
        Paint(SKRectI.Create(left, top, width, height));
        if (then is { } part) Paint(part);
        using var image = surface.Snapshot();
        return SKBitmap.FromImage(image);

        void Paint(SKRectI clip)
        {
            canvas.Save();
            canvas.ClipRect(clip);
            canvas.Translate(left, top);
            canvas.Scale(scale);
            MacSurface.Draw(canvas, local => CanvasRenderer.Draw(local, EditorSession.Empty(), new Camera(1, 0, 0), hover: null, dots: true));
            canvas.Restore();
        }
    }

    private static bool Report(string name, SKBitmap alone, SKBitmap shared, int left, int top, int width, int height)
    {
        int wrong = 0, spoiled = 0, dots = 0, faint = 0;
        for (int y = 0; y < shared.Height; y++)
            for (int x = 0; x < shared.Width; x++)
            {
                bool inside = x >= left && y >= top && x < left + width && y < top + height;
                var color = shared.GetPixel(x, y);
                if (!inside) { if (color != Beside) spoiled++; continue; }
                var expected = alone.GetPixel(x - left, y - top);
                if (expected != Palette.Field) dots++;
                if (Differ(color, expected) > 2) wrong++;
                else if (color != expected) faint++;
            }
        bool good = wrong == 0 && spoiled == 0 && dots > 0;
        Console.WriteLine($"{(good ? "PASS" : "FAIL")} field: {name}: {wrong} wrong pixels inside, {spoiled} spoiled beside, {dots} pixels of dots{(faint > 0 ? $", {faint} off by 1-2 levels of 255" : "")}");
        return good;
    }

    private static int Differ(SKColor a, SKColor b) =>
        Math.Max(Math.Abs(a.Red - b.Red), Math.Max(Math.Abs(a.Green - b.Green), Math.Max(Math.Abs(a.Blue - b.Blue), Math.Abs(a.Alpha - b.Alpha))));
}
