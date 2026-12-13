using System.Collections.Generic;
using System.Text;

namespace FPVSim.Game
{
    /// <summary>
    /// Measures where the managed heap grows (the cause of the garbage collections). Only active with the benchmark
    /// argument -benchmarkGcProbe; otherwise <see cref="Measure"/> costs one bool test. A scope notes the bytes the
    /// main thread allocated between its start and its Dispose, summed per name; the benchmark prints the table.
    /// </summary>
    public static class GcProbe
    {
        public static bool On;
        static bool perThread = true;          // GC.GetAllocatedBytesForCurrentThread works on this runtime
        static readonly Dictionary<string, long> bytes = new Dictionary<string, long>();
        static readonly Dictionary<string, long> calls = new Dictionary<string, long>();

        /// <summary>Allocated bytes so far on this thread (or the used mono heap where the runtime has no per-thread counter).</summary>
        public static long Now() =>
            perThread ? System.GC.GetAllocatedBytesForCurrentThread() : UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();

        /// <summary>Checks which counter moves and returns its name (for the report).</summary>
        public static string Init()
        {
            On = true;
            long a = System.GC.GetAllocatedBytesForCurrentThread();
            var junk = new byte[1 << 20];
            long b = System.GC.GetAllocatedBytesForCurrentThread();
            perThread = b - a >= (1 << 20) - 4096 && junk.Length > 0;
            return perThread ? "GC.GetAllocatedBytesForCurrentThread" : "Mono-Heap (grob)";
        }

        public readonly struct Scope : System.IDisposable
        {
            readonly string name; readonly long start;
            public Scope(string n) { name = n; start = Now(); }
            public void Dispose()
            {
                if (name == null) return;
                long d = Now() - start;
                if (d < 0) return;     // a collection ran inside (only without the per-thread counter)
                bytes.TryGetValue(name, out var b); bytes[name] = b + d;
                calls.TryGetValue(name, out var c); calls[name] = c + 1;
            }
        }

        /// <summary>using var _ = GcProbe.Measure("Name");</summary>
        public static Scope Measure(string name) => On ? new Scope(name) : default;

        public static string Report(int frames, long totalBytes)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"GC-Sonde ({frames} Frames, gesamt {totalBytes / 1024f / System.Math.Max(1, frames):F2} kB/Frame, {totalBytes / 1048576f:F1} MB):");
            var list = new List<KeyValuePair<string, long>>(bytes);
            list.Sort((x, y) => y.Value.CompareTo(x.Value));
            long sum = 0;
            foreach (var kv in list)
            {
                sum += kv.Value;
                sb.AppendLine($"  {kv.Key,-28} {kv.Value / 1024f / System.Math.Max(1, frames),8:F3} kB/Frame  {kv.Value / 1048576f,7:F2} MB  ({calls[kv.Key]} Aufrufe)");
            }
            sb.AppendLine($"  {"nicht zugeordnet",-28} {(totalBytes - sum) / 1024f / System.Math.Max(1, frames),8:F3} kB/Frame  {(totalBytes - sum) / 1048576f,7:F2} MB");
            return sb.ToString();
        }
    }
}
