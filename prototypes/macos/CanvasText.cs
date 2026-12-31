using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.VisualTree;
using Editor.Canvas;

namespace Jilo.MacPrototype;

// The words of a control typed in their place, as desktop/Windows/CanvasText does it with a WPF field: a system field stands
// over the canvas and the document gets the words once, as one step of undo.
public sealed class CanvasText
{
    private readonly Avalonia.Controls.Canvas layer;
    private readonly CanvasView view;
    private (TextBox Box, string Key)? open;

    public CanvasText(Avalonia.Controls.Canvas layer, CanvasView view)
    {
        (this.layer, this.view) = (layer, view);
        view.CameraChanged += Place;
        view.Pressed += () => Finish(keep: true);
    }

    public TextBox? Box => open?.Box;

    // at: where the caret goes, in units of the canvas; null: all the words are selected
    public void Begin(string key, Point? at)
    {
        Finish(keep: true);
        if (!view.Read(s => s.HasText(key))) return;
        string words = view.Read(s => s.TextOf(key));
        view.Change(s => s.BeginText(key));
        var box = new TextBox
        {
            Text = words, BorderThickness = default, Background = Brushes.Transparent, MinHeight = 0, MinWidth = 0, CornerRadius = default,
            AcceptsReturn = false, TextWrapping = TextWrapping.NoWrap, VerticalContentAlignment = Avalonia.Layout.VerticalAlignment.Top
        };
        // No pairs of letters drawn closer, as the canvas draws none
        box.FontFeatures = [FontFeature.Parse("-kern"), FontFeature.Parse("-liga")];
        // Bare: the field of the theme paints itself under the mouse and with the focus
        foreach (string state in new[] { "PointerOver", "Focused" }) box.Resources["TextControlBackground" + state] = Brushes.Transparent;
        box.Resources["TextControlBorderThemeThicknessFocused"] = default(Thickness);
        open = (box, key);
        layer.Children.Add(box);
        box.TextChanged += (_, _) => Place();
        box.KeyDown += (_, e) => { if (e.Key is Key.Enter or Key.Escape) { e.Handled = true; Finish(keep: true); } };
        box.LostFocus += Left;
        Place();
        box.UpdateLayout();
        box.Focus();
        if (at is { } point && box.GetVisualDescendants().OfType<TextPresenter>().FirstOrDefault() is { } shown && layer.TranslatePoint(point, shown) is { } inside)
            box.CaretIndex = box.SelectionStart = box.SelectionEnd = shown.TextLayout.HitTestPoint(inside).TextPosition;
        else box.SelectAll();
    }

    // The menu of the application takes the focus for a moment; only another control ends the typing
    private void Left(object? sender, FocusChangedEventArgs e)
    {
        if (open is { } typed && e.NewFocusedElement is Visual now &&
            !ReferenceEquals(now, typed.Box) && !typed.Box.IsVisualAncestorOf(now) &&
            TopLevel.GetTopLevel(now) == TopLevel.GetTopLevel(layer))
            Finish(keep: true);
    }

    public void Finish(bool keep)
    {
        if (open is not { } typed) return;
        bool hadFocus = typed.Box.IsKeyboardFocusWithin;
        open = null;  // first: what is written refreshes the window
        typed.Box.LostFocus -= Left;
        layer.Children.Remove(typed.Box);
        view.Change(s => s.EndText(keep ? typed.Box.Text : null));
        if (hadFocus && TopLevel.GetTopLevel(view) is Window { IsActive: true }) view.Focus();
    }

    private void Place()
    {
        if (open is not { } typed) return;
        var (box, key) = typed;
        var camera = view.View;
        var found = view.Read(s => s.Layer(key) is { } layer && LayerPainters.PlaceOf(s, layer) is { } words
            ? (layer, words, SceneLayout.Place(s).First(p => p.Screen.Key == s.ActiveScreen)) : ((Editor.Core.Editing.LayerView, TextPlace, Placed)?)null);
        if (found is not { } at) return;
        var (drawn, ink, page) = at;
        double scale = camera.Scale;
        var corner = camera.ToView(page.X + drawn.X, page.Y + drawn.Y);

        box.FontFamily = new FontFamily(ink.Family);
        box.FontWeight = ink.Bold ? FontWeight.Bold : FontWeight.Normal;
        box.FontSize = Math.Max(.1, ink.Size * scale);
        box.Foreground = box.CaretBrush = new SolidColorBrush(Color.FromArgb(ink.Color.Alpha, ink.Color.Red, ink.Color.Green, ink.Color.Blue));

        const double spare = 8;
        using var line = new TextLayout(box.Text ?? "", new Typeface(box.FontFamily, FontStyle.Normal, box.FontWeight),
            box.FontSize, box.Foreground, fontFeatures: box.FontFeatures);
        double width = drawn.Width * scale, text = Math.Max(ink.Width(box.Text ?? "") * scale, line.WidthIncludingTrailingWhitespace), pad = TextPlace.Pad * scale;
        double wide = Math.Max(width, text + pad + spare), left = corner.X;
        if (ink.Align == "center") { wide = Math.Max(width, text + 2 * spare); left += (width - wide) / 2; }
        else if (ink.Align == "right") left += width - wide;
        box.TextAlignment = ink.Align switch { "center" => TextAlignment.Center, "right" => TextAlignment.Right, _ => TextAlignment.Left };

        double top = ink.Baseline * scale - line.Baseline;
        box.Padding = new Thickness(ink.Align == "left" ? pad : 0, 0, ink.Align == "right" ? pad : 0, 0);
        box.Width = wide;
        box.Height = Math.Ceiling(line.Height) + 1;
        Avalonia.Controls.Canvas.SetLeft(box, left);
        Avalonia.Controls.Canvas.SetTop(box, corner.Y + top);
    }
}
