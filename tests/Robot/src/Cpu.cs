using System; using System.Runtime.InteropServices;

/// <summary>Milliseconds that this thread has worked. A clock on the wall also counts the time in which other programs have the processor, and on a full computer that is most of it.</summary>
static class Cpu
{
    [DllImport("kernel32.dll")] static extern IntPtr GetCurrentThread(); [DllImport("kernel32.dll")] static extern bool QueryThreadCycleTime(IntPtr thread, out ulong cycles);
    static ulong Cycles() { QueryThreadCycleTime(GetCurrentThread(), out ulong c); return c; }
    static readonly double perMs = Rate();
    // The counter runs at one even pace. The pace is the best of some short runs, in which nobody came between.
    static double Rate() { double best = 0; for (int k = 0; k < 40; k++) { long t = System.Diagnostics.Stopwatch.GetTimestamp(); ulong c = Cycles(); while (System.Diagnostics.Stopwatch.GetElapsedTime(t).TotalMilliseconds < 2) { } best = Math.Max(best, (Cycles() - c) / System.Diagnostics.Stopwatch.GetElapsedTime(t).TotalMilliseconds); } return best; }
    public static double Now => Cycles() / perMs;
}
