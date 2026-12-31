using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;

namespace Jilo.MacPrototype;

public sealed class App : Application
{
    // What to do once the window is there; null: the person works with it
    public static Func<MainWindow, Task<int>>? Harness { get; set; }
    public static string? Project { get; set; }
    public static string? Log { get; set; }

    public override void Initialize()
    {
        Name = "Jilo Prototype";
        Styles.Add(new FluentTheme());
        RequestedThemeVariant = ThemeVariant.Dark;
        // Set before the platform builds its menu, or it adds "About Avalonia"; Hide and Quit still come from Avalonia
        var about = new NativeMenuItem("About Jilo Prototype");
        about.Click += (_, _) => ((ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow as MainWindow)?.ShowAbout();
        NativeMenu.SetMenu(this, new() { about });
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new MainWindow();
            desktop.MainWindow = window;
            if (Project is { } file)
            {
                if (Harness is null) _ = window.OpenInitial(file);
                else window.OpenProject(file);
            }
            if (Harness is { } run) window.Opened += async (_, _) =>
            {
                int code = 1;
                try { code = await run(window); }
                catch (Exception ex) { Console.WriteLine($"FAIL {ex}"); }
                desktop.Shutdown(code);
            };
            else if (Log is { } log) window.Closed += (_, _) =>
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(log))!);
                File.WriteAllText(log, $"{DateTime.Now:yyyy-MM-dd HH:mm}, {Project}\n{window.View.Frames.Description}\n{window.View.Frames.Gestures()}");
                Console.WriteLine($"Measurements of your gestures: {log}");
            };
        }
        base.OnFrameworkInitializationCompleted();
    }
}
