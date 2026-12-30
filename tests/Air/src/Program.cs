using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Linq; using WeatherWerks.Air;

/// <summary>Checks the air model by itself, without the game. Every check has its answer from outside: a rule of the weather, or a number measured in the unchanged game.</summary>
static partial class Program
{
    /// <summary>How many sums run side by side. THREADS=2 when the computer is full.</summary>
    static readonly int Threads = int.TryParse(Environment.GetEnvironmentVariable("THREADS"), out int n) ? n : 4;
    static int bad; static void Check(bool ok, string what) { Console.WriteLine((ok ? "PASS " : "FAIL ") + what); if (!ok) bad++; }
    /// <summary>A normal world: 50,000 blocks from equator to pole, spawn at about 45 degrees north, 108 days a year.</summary>
    internal static Globe World(long seed = 12345, double days = 108, double pole = 50000) => new(seed, pole, days, 24, z => { double u = (z - 487000) / pole % 4; if (u < 0) u += 4; return u < 2 ? 1 - u : u - 3; }, false);
    internal const double Mid = 512000;
    static int Main(string[] a)
    {
        string what = a.Length > 0 ? a[0] : "all", to = a.Length > 1 ? a[1] : "."; Directory.CreateDirectory(to);
        if (what == "calibrate") return Calibrate(to);
        if (what == "maps") return Maps(to);
        if (what == "skies") return Skies(to);
        if (what is "all" or "low") OneLow(); if (what is "all" or "large") LargePicture(); if (what is "all" or "year") Year(); if (what is "all" or "damp") Damp(); if (what is "all" or "gales") Gales(); if (what is "all" or "land") Land(); if (what is "all" or "climate") Climate(); if (what is "all" or "typhoon") Typhoon(); if (what is "all" or "spells") Spells(); if (what is "all" or "signs") Signs(); if (what is "all" or "twister") Twister(); if (what is "all" or "creatures") Creatures(); if (what is "all" or "hills") HillsAndValleys(); if (what is "all" or "cost") Cost();
        Console.WriteLine(bad == 0 ? "ALL PASS" : bad + " FAILED"); return bad == 0 ? 0 : 1;
    }
    static double Bearing(double east, double south) { double b = Math.Atan2(east, -south) * 180 / Math.PI; return b < 0 ? b + 360 : b; }          // where it blows to, 0 is north, 90 east
}
