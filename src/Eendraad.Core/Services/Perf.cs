using System.Diagnostics;

namespace Eendraad.Core.Services;

/// <summary>Optional timing of the heavy steps, printed to the console when <see cref="Enabled"/> (the browser host turns it on with ?perf=1).</summary>
public static class Perf
{
    public static bool Enabled { get; set; }

    public static T Measure<T>(string name, Func<T> work)
    {
        if (!Enabled) return work();
        var sw = Stopwatch.StartNew();
        try { return work(); }
        finally { Console.WriteLine($"[perf] {name} {sw.Elapsed.TotalMilliseconds:0.0} ms"); }
    }

    public static void Measure(string name, Action work) => Measure<object?>(name, () => { work(); return null; });
}
