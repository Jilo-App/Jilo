using System.Globalization;
using Avalonia;
using Editor.Core.Model;
using Jilo.MacPrototype;

// No arguments or a project: the program for a person. --log FILE writes the frames of the gestures there on closing.
// --field and --documents: rendering and file checks without a window. --make DIR SAMPLES: working copies of projects.
// --scenario FILE DIR: the whole scenario in the window. --bench SECONDS FILE...: the time of frames; --only drag|pan|zoom.
// --stalls SECONDS [FILE]: long pauses between frames and their reasons, without a file of Avalonia alone.
// --hz HZ: known display refresh rate for --bench and --stalls.
// --screen 1|2: a usual screen or Retina. --render metal|opengl|software: only this one, no other to fall back to.
internal static partial class Program
{
    internal static Document Large(int pages, int perPage) => LargeProject(pages, perPage);

    [STAThread]
    private static int Main(string[] arguments)
    {
        var args = arguments.ToList();
        string? Take(string name)
        {
            int at = args.IndexOf(name);
            if (at < 0) return null;
            string value = args[at + 1];
            args.RemoveRange(at, 2);
            return value;
        }
        double? refreshHz = null;
        if (args.Contains("--hz"))
        {
            if (args[^1] == "--hz" || !double.TryParse(Take("--hz"), NumberStyles.Float, CultureInfo.InvariantCulture, out var hz)
                || !double.IsFinite(hz) || hz <= 0)
            {
                Console.Error.WriteLine("--hz requires a positive display refresh rate.");
                return 2;
            }
            refreshHz = hz;
        }
        int screen = int.Parse(Take("--screen") ?? "0", CultureInfo.InvariantCulture);
        string? render = Take("--render");
        string? only = Take("--only");
        App.Log = Take("--log");
        switch (args.FirstOrDefault())
        {
            case "--field": return FieldCheck.Run() ? 0 : 1;
            case "--timing": return TimingCheck.Run() ? 0 : 1;
            case "--documents": return DocumentCheck.Run() && LeaveGuard.Check().GetAwaiter().GetResult() ? 0 : 1;
            case "--make": Harness.Make(args[1], args[2]); return 0;
            case "--scenario":
                App.Project = args[1];
                App.Harness = window => Harness.Scenario(window, args[1], args[2], screen);
                break;
            case "--bench":
                App.Harness = window => Harness.Bench(window, args[2..], screen, double.Parse(args[1], CultureInfo.InvariantCulture), only, refreshHz);
                break;
            case "--stalls":
                App.Harness = window => Harness.Stalls(window, args.ElementAtOrDefault(2), screen, double.Parse(args[1], CultureInfo.InvariantCulture), refreshHz);
                break;
            case { } file when !file.StartsWith('-'): App.Project = file; break;
            case null: break;
            default: Console.WriteLine($"Unknown argument {args[0]}"); return 2;
        }
        var builder = AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace();
        if (render is not null) builder = builder.With(new AvaloniaNativePlatformOptions { RenderingMode = [Enum.Parse<AvaloniaNativeRenderingMode>(render, ignoreCase: true)] });
        return builder.StartWithClassicDesktopLifetime([]);
    }
}
