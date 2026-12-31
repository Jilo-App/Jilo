namespace Jilo.MacPrototype;

// Deterministic checks for the counters, independent of a display or GPU.
internal static class TimingCheck
{
    public static bool Run()
    {
        var values = Spread.Of(Enumerable.Range(1, 100).Reverse().Select(i => (double)i).ToArray());
        bool ok = Report(values == new Spread(100, 50.5, 95, 99, 100), "mean, p95, p99 and maximum");
        FrameLog.Frame[] frames = [new(20, 0, 0, 0, 0), new(35, 0, 0, 0, 0), new(85, 0, 0, 0, 0)];
        ok &= Report(FrameLog.Intervals(frames) == new Spread(2, 32.5, 50, 50, 50) &&
            FrameLog.Intervals([]).Count == 0, "intervals use frame starts and handle an empty run");
        var log = new FrameLog();
        for (int i = 0; i < FrameLog.SampleLimit + 3; i++) log.Input("scroll");
        ok &= Report(log.Gestures().Contains("0 frames, 3 inputs", StringComparison.Ordinal),
            "input history evicts the oldest samples and reports loss");
        return ok;
    }

    private static bool Report(bool passed, string description)
    {
        Console.WriteLine($"{(passed ? "PASS" : "FAIL")} timing: {description}");
        return passed;
    }
}
