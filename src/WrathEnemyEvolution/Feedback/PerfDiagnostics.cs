using System;
using System.Collections.Generic;
using System.Linq;

namespace WrathEnemyEvolution.Feedback
{
    /// <summary>
    /// Fixed-capacity frame timing metrics and Harmony patch health status for UMM panel.
    /// </summary>
    public static class PerfDiagnostics
    {
        private const int SampleCapacity = 100;
        private static readonly double[] s_Samples = new double[SampleCapacity];
        private static int s_SampleCursor;
        private static int s_SampleCount;
        private static readonly object s_Lock = new object();
        private static readonly Dictionary<string, string> s_PatchStatus = new Dictionary<string, string>(StringComparer.Ordinal);

        public static int InjectedBlueprintCount { get; set; }
        public static int ActiveEnemyCount { get; set; }
        public static int DeferredUnitCount { get; set; }
        public static int ModBlueprintsCreated { get; set; }
        public static double BlueprintInitMs { get; set; }
        public static double LastWorkMs { get; private set; }

        public static void RecordFrameDurationMs(double ms)
        {
            if (ms < 0 || double.IsInfinity(ms) || double.IsNaN(ms))
                return;
            lock (s_Lock)
            {
                LastWorkMs = ms;
                s_Samples[s_SampleCursor] = ms;
                s_SampleCursor = (s_SampleCursor + 1) % SampleCapacity;
                if (s_SampleCount < SampleCapacity)
                    s_SampleCount++;
            }
        }

        public static void SetPatchStatus(string patchName, string status)
        {
            lock (s_Lock)
            {
                s_PatchStatus[patchName] = status;
            }
        }

        public static IReadOnlyList<KeyValuePair<string, string>> GetPatchStatuses()
        {
            lock (s_Lock)
            {
                return s_PatchStatus.ToList();
            }
        }

        public static void GetTimingSummary(out double avgMs, out double p99Ms, out double maxMs, out int count)
        {
            lock (s_Lock)
            {
                count = s_SampleCount;
                if (count == 0)
                {
                    avgMs = 0.0;
                    p99Ms = 0.0;
                    maxMs = 0.0;
                    return;
                }

                double[] copy = new double[count];
                Array.Copy(s_Samples, copy, count);
                Array.Sort(copy);

                double sum = 0.0;
                for (int i = 0; i < count; i++)
                    sum += copy[i];

                avgMs = sum / count;
                maxMs = copy[count - 1];
                int p99Index = Math.Min(count - 1, (int)Math.Ceiling(count * 0.99) - 1);
                p99Ms = copy[Math.Max(0, p99Index)];
            }
        }
    }
}
