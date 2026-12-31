namespace Jilo.MacPrototype;

// A dismissed dialog returns the default value, so cancellation must be first.
internal enum LeaveDecision { Cancel, Discard, Copy }

internal static class LeaveGuard
{
    internal static Task<bool> MayLeave(LeaveDecision decision, Func<Task<bool>> saveCopy) =>
        decision switch
        {
            LeaveDecision.Discard => Task.FromResult(true),
            LeaveDecision.Copy => saveCopy(),
            _ => Task.FromResult(false)
        };

    internal static async Task<bool> Check()
    {
        int attempts = 0;
        Task<bool> Save(bool saved) { attempts++; return Task.FromResult(saved); }
        bool passed = !await MayLeave(default, () => Save(true)) &&
            await MayLeave(LeaveDecision.Discard, () => Save(false)) && attempts == 0 &&
            !await MayLeave(LeaveDecision.Copy, () => Save(false)) && attempts == 1 &&
            await MayLeave(LeaveDecision.Copy, () => Save(true)) && attempts == 2;
        Console.WriteLine($"{(passed ? "PASS" : "FAIL")} document: cancel, discard, canceled copy and successful copy");
        return passed;
    }
}
