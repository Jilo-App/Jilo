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
    private readonly PrototypeDocument project;
    private bool fileDialog, allowClose;
    private Window? about;

    public CanvasView View { get; } = new();
    public CanvasText Words { get; }
    public SnapshotProbe Probe { get; } = new();
    public string? LastSaved { get; private set; }

    public MainWindow()
    {
        (Width, Height, MinWidth, MinHeight) = (1200, 780, 560, 360);
        project = new(View.Read(s => s.Document));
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
        Deactivated += (_, _) => View.ResetHand();
        Closing += (_, e) =>
        {
            if (allowClose || App.Harness is not null) return;
            if (fileDialog) { e.Cancel = true; return; }
            Words.Finish(keep: true);
            if (!NeedsCopy()) return;
            e.Cancel = true;
            _ = Ask(async () =>
            {
                await Task.Yield();  // finish canceling the first close before presenting a modal window
                if (!await MayLeave()) return;
                allowClose = true;
                Close();
            });
        };
    }

    // ---------- The menu of the system ----------

    private NativeMenu Menu() => new()
    {
        new NativeMenuItem("File") { Menu = new()
        {
            Item("Open…", Key.O, KeyModifiers.Meta, () => _ = Ask(OpenAsked)),
            new NativeMenuItemSeparator(),
            Item("Save a Copy…", Key.S, KeyModifiers.Meta, () => _ = Ask(async () => { await SaveAsked(); })),  // the prototype never writes over the project it opened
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
        if (fileDialog) return;
        if (Words.Box is { } box) { field?.Invoke(box); return; }
        try { View.Change(project); }
        catch (Exception ex) when (ex is InvalidOperationException or InvalidDataException) { Title = ex.Message; }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!e.Handled && Words.Box is null && e.Key is Key.Back or Key.Delete && e.KeyModifiers == KeyModifiers.None)
        {
            Edit(null, s => { if (s.CanEdit && s.Selected.Count > 0) s.DeleteSelection(); });
            e.Handled = true;
        }
    }

    // ---------- Files ----------

    private async Task Ask(Func<Task> act)
    {
        if (fileDialog) return;
        fileDialog = true;
        try { await act(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or InvalidOperationException or System.Text.Json.JsonException)
        {
            Title = ex.Message;
        }
        finally { fileDialog = false; }
    }

    private bool NeedsCopy() => project.IsModified(View.Read(s => s.Document));

    // Closing the dialog itself always cancels. Saving a copy never changes the source path.
    private async Task<bool> MayLeave()
    {
        var dialog = new Window
        {
            Title = "Unsaved changes", CanResize = false, ShowInTaskbar = false,
            SizeToContent = SizeToContent.WidthAndHeight, WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        Button Choice(string label, LeaveDecision result)
        {
            var button = new Button { Content = label, IsCancel = result == LeaveDecision.Cancel, IsDefault = result == LeaveDecision.Copy };
            button.Click += (_, _) => dialog.Close(result);
            return button;
        }
        dialog.Content = new StackPanel
        {
            Margin = new Thickness(24), Spacing = 20,
            Children =
            {
                new TextBlock { Text = "Save your changes as a new copy before leaving?" },
                new StackPanel
                {
                    Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 12,
                    Children = { Choice("Discard", LeaveDecision.Discard), Choice("Cancel", LeaveDecision.Cancel), Choice("Save a Copy…", LeaveDecision.Copy) }
                }
            }
        };
        var decision = await dialog.ShowDialog<LeaveDecision>(this);
        return await LeaveGuard.MayLeave(decision, SaveAsked);
    }

    internal Task OpenInitial(string file) => Ask(() =>
    {
        OpenProject(file);
        return Task.CompletedTask;
    });

    private async Task OpenAsked()
    {
        Words.Finish(keep: true);
        var chosen = await StorageProvider.OpenFilePickerAsync(new() { Title = "Open a project", FileTypeFilter = [Projects], SuggestedStartLocation = await Beside() });
        if (chosen is not [var file] || file.TryGetLocalPath() is not { } local) return;
        if (!NeedsCopy() || await MayLeave()) OpenProject(local);
    }

    private async Task<bool> SaveAsked()
    {
        Words.Finish(keep: true);
        string name = project.Path is { } path ? ProjectFile.Title(path) + " copy" : "Untitled";
        var chosen = await StorageProvider.SaveFilePickerAsync(new() { Title = "Save a new copy", SuggestedFileName = name, DefaultExtension = "jilo", FileTypeChoices = [NewProject], SuggestedStartLocation = await Beside() });
        if (chosen?.TryGetLocalPath() is not { } local) return false;
        SaveCopy(local);
        return true;
    }

    // Panels start in the folder of the open project; without one the system chooses
    private async Task<IStorageFolder?> Beside() =>
        project.Path is { } path ? await StorageProvider.TryGetFolderFromPathAsync(Path.GetDirectoryName(path)!) : null;

    // Not modal, so that it never holds back closing or quitting
    internal void ShowAbout()
    {
        if (about is { } shown) { shown.Activate(); return; }
        about = new Window
        {
            Title = "About Jilo Prototype", CanResize = false, ShowInTaskbar = false,
            SizeToContent = SizeToContent.WidthAndHeight, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new StackPanel
            {
                Margin = new Thickness(24), Spacing = 8,
                Children =
                {
                    new TextBlock { Text = "Jilo Prototype", FontSize = 16, FontWeight = FontWeight.SemiBold },
                    new TextBlock { Text = "Jilo's canvas on macOS, for testing. Not a release." }
                }
            }
        };
        about.Closed += (_, _) => about = null;
        about.Show(this);
    }

    public void OpenProject(string file)
    {
        View.Use(project.Open(file));
        Title = $"{Path.GetFileName(project.Path)} — Jilo";
        View.Focus();
    }

    public void SaveCopy(string target)
    {
        target = Path.GetFullPath(target);
        project.SaveCopy(target, View.Read(s => s.Document));
        LastSaved = target;
        Title = $"{Path.GetFileName(project.Path) ?? "Untitled"} — saved a copy: {Path.GetFileName(target)}";
    }
}
