using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Editor.Canvas;
using Editor.Core.Editing;
using Editor.Core.Model;

namespace Jilo.MacPrototype;

public sealed class MainWindow : Window
{
    public const double PanelWidth = 240;
    public static readonly Color PanelColor = Color.Parse("#1C1D20");
    private static readonly FilePickerFileType Projects = new("Jilo project") { Patterns = ["*.jilo", "*.json"] };
    private static readonly FilePickerFileType NewProject = new("Jilo project") { Patterns = ["*.jilo"] };

    private LayerClip? clip;
    private string? path;

    public CanvasView View { get; } = new();
    public CanvasText Words { get; }
    public SnapshotProbe Probe { get; } = new();
    public string? LastSaved { get; private set; }

    public MainWindow()
    {
        (Width, Height, MinWidth, MinHeight) = (1200, 780, 560, 360);
        Title = "Jilo";
        var above = new Avalonia.Controls.Canvas { ClipToBounds = true };
        var canvas = new Panel { Children = { View, above } };
        // Drawn before the canvas on purpose: a canvas that leaves its place covers the panel
        var panel = new Border { Background = new SolidColorBrush(PanelColor), BorderBrush = new SolidColorBrush(Color.Parse("#2C2D31")), BorderThickness = new Thickness(0, 0, 1, 0) };
        Grid.SetColumn(canvas, 1);
        var grid = new Grid { ColumnDefinitions = [new(PanelWidth, GridUnitType.Pixel), new(1, GridUnitType.Star)], Children = { panel, canvas } };
        Content = new Panel { Children = { grid, Probe } };
        Words = new CanvasText(above, View);
        View.TextAsked += Words.Begin;
        View.Failed += message => Title = message;
        NativeMenu.SetMenu(this, Menu());
        Opened += (_, _) => View.Focus();
        Closing += (_, _) => Words.Finish(keep: true);
    }

    // ---------- The menu of the system ----------

    private NativeMenu Menu() => new()
    {
        new NativeMenuItem("File") { Menu = new()
        {
            Item("Open…", Key.O, KeyModifiers.Meta, () => _ = Ask(OpenAsked)),
            new NativeMenuItemSeparator(),
            Item("Save a Copy…", Key.S, KeyModifiers.Meta, () => _ = Ask(SaveAsked)),  // the prototype never writes over the project it opened
            new NativeMenuItemSeparator(),
            Item("Close", Key.W, KeyModifiers.Meta, Close)
        } },
        new NativeMenuItem("Edit") { Menu = new()
        {
            Item("Undo", Key.Z, KeyModifiers.Meta, () => Edit(box => box.Undo(), s => s.Undo())),
            Item("Redo", Key.Z, KeyModifiers.Meta | KeyModifiers.Shift, () => Edit(box => box.Redo(), s => s.Redo())),
            new NativeMenuItemSeparator(),
            Item("Cut", Key.X, KeyModifiers.Meta, () => Edit(box => box.Cut(), s => { if (s.CanEdit && s.Selected.Count > 0) s.CutSelection(taken => clip = taken); })),
            Item("Copy", Key.C, KeyModifiers.Meta, () => Edit(box => box.Copy(), s => { if (s.Selected.Count > 0) clip = s.CopySelection(); })),
            Item("Paste", Key.V, KeyModifiers.Meta, () => Edit(box => box.Paste(), s => { if (s.CanEdit && clip is { } held) s.Paste(held); })),
            Item("Delete", Key.Back, KeyModifiers.None, () => Edit(null, s => { if (s.CanEdit && s.Selected.Count > 0) s.DeleteSelection(); }), key: false),
            Item("Select All", Key.A, KeyModifiers.Meta, () => Edit(box => box.SelectAll(), s => s.SelectAll()))
        } }
    };

    private static NativeMenuItem Item(string title, Key letter, KeyModifiers modifiers, Action run, bool key = true)
    {
        var item = new NativeMenuItem(title);
        if (key) item.Gesture = new KeyGesture(letter, modifiers);
        item.Click += (_, _) => run();
        return item;
    }

    // The menu takes its keys before the field does, so the field gets its own commands from here
    private void Edit(Action<TextBox>? field, Action<EditorSession> project)
    {
        if (Words.Box is { } box) { field?.Invoke(box); return; }
        try { View.Change(project); }
        catch (Exception ex) when (ex is InvalidOperationException or InvalidDataException) { Title = ex.Message; }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!e.Handled && Words.Box is null && e.Key is Key.Back or Key.Delete && e.KeyModifiers == KeyModifiers.None && Words.Box is null)
        {
            Edit(null, s => { if (s.CanEdit && s.Selected.Count > 0) s.DeleteSelection(); });
            e.Handled = true;
        }
    }

    // ---------- Files ----------

    private async Task Ask(Func<Task> act)
    {
        try { await act(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or InvalidOperationException or System.Text.Json.JsonException) { Title = ex.Message; }
    }

    private async Task OpenAsked()
    {
        Words.Finish(keep: true);
        var chosen = await StorageProvider.OpenFilePickerAsync(new() { Title = "Open a project", FileTypeFilter = [Projects] });
        if (chosen is [var file] && file.TryGetLocalPath() is { } local) OpenProject(local);
    }

    private async Task SaveAsked()
    {
        Words.Finish(keep: true);
        string name = path is null ? "Untitled" : ProjectFile.Title(path) + " copy";
        var chosen = await StorageProvider.SaveFilePickerAsync(new() { Title = "Save a copy", SuggestedFileName = name, DefaultExtension = "jilo", FileTypeChoices = [NewProject] });
        if (chosen?.TryGetLocalPath() is { } local) SaveCopy(local);
    }

    // Read without a lock, a draft or anything else beside the file
    public void OpenProject(string file)
    {
        var document = ProjectFile.Peek(file);
        path = Path.GetFullPath(file);
        View.Use(new EditorSession(document));
        Title = $"{Path.GetFileName(path)} — Jilo";
        View.Focus();
    }

    public void SaveCopy(string target)
    {
        target = Path.GetFullPath(target);
        if (target == path) throw new InvalidOperationException("The prototype does not write over the project it opened. Choose another name.");
        var document = View.Read(s => s.Document);
        // The system's window has asked about the file that is there
        if (File.Exists(target)) { using var there = ProjectFile.Open(target); there.Save(document); }
        else ProjectFile.Create(target, document).Dispose();
        LastSaved = target;
        Title = $"{Path.GetFileName(path)} — saved a copy: {Path.GetFileName(target)}";
    }
}
