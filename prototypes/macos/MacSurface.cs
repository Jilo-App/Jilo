using SkiaSharp;

namespace Jilo.MacPrototype;

// Studio draws in device coordinates starting at (0, 0). Record only commands,
// then play them at the clip origin on Avalonia's shared surface. No raster copy.
internal static class MacSurface
{
    internal static void Draw(SKCanvas target, Action<SKCanvas> render)
    {
        var clip = target.DeviceClipBounds;
        if (clip.IsEmpty) return;
        if (clip.Left == 0 && clip.Top == 0) { render(target); return; }

        using var recorder = new SKPictureRecorder();
        var local = recorder.BeginRecording(SKRect.Create(clip.Width, clip.Height));
        local.SetMatrix(target.TotalMatrix.PostConcat(SKMatrix.CreateTranslation(-clip.Left, -clip.Top)));
        render(local);
        using var picture = recorder.EndRecording();
        using var saved = new SKAutoCanvasRestore(target);
        target.ResetMatrix();
        target.DrawPicture(picture, clip.Left, clip.Top);
    }
}
