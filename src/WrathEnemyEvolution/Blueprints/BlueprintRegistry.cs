using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using HarmonyLib;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.JsonSystem;
using WrathEnemyEvolution.Feedback;

namespace WrathEnemyEvolution.Blueprints
{
    /// <summary>
    /// Deterministic BlueprintGuid creation and one-time BluePrintsCache registration (<300ms target).
    /// </summary>
    public static class BlueprintRegistry
    {
        private static readonly HashSet<BlueprintGuid> s_Registered = new HashSet<BlueprintGuid>();
        public static bool Initialized { get; private set; }

        public static BlueprintGuid MakeDeterministicGuid(string key)
        {
            if (string.IsNullOrEmpty(key))
                throw new ArgumentNullException(nameof(key));

            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes("WrathEnemyEvolution:" + key));
                byte[] guidBytes = new byte[16];
                Array.Copy(hash, 0, guidBytes, 0, 16);
                // Mark as RFC 4122 version 5 / variant-1 style deterministic UUID bytes
                guidBytes[7] = (byte)((guidBytes[7] & 0x0F) | 0x50);
                guidBytes[8] = (byte)((guidBytes[8] & 0x3F) | 0x80);
                return new BlueprintGuid(new Guid(guidBytes));
            }
        }

        public static bool RegisterBlueprint(SimpleBlueprint bp)
        {
            if (bp == null || bp.AssetGuid == BlueprintGuid.Empty)
                return false;

            if (!s_Registered.Add(bp.AssetGuid))
                return false;

            ResourcesLibrary.BlueprintsCache.AddCachedBlueprint(bp.AssetGuid, bp);
            PerfDiagnostics.ModBlueprintsCreated++;
            return true;
        }

        public static void EnsureInitialized()
        {
            if (Initialized)
                return;

            var sw = Stopwatch.StartNew();
            try
            {
                AI.CustomConsiderations.EnsureCreated();
                EliteAffixBlueprints.EnsureCreated();
                WorldCrawlPortedActions.EnsureCreated();
                TacticalFeaturePacks.EnsureCreated();
                Initialized = true;
                PerfDiagnostics.SetPatchStatus(nameof(BlueprintRegistry), "OK");
            }
            catch (Exception ex)
            {
                PerfDiagnostics.SetPatchStatus(nameof(BlueprintRegistry), "FAILED: " + ex.Message);
                Main.LogError("BlueprintRegistry initialization failed", ex);
            }
            finally
            {
                sw.Stop();
                PerfDiagnostics.BlueprintInitMs = sw.Elapsed.TotalMilliseconds;
                Main.Log($"Blueprints ready={Initialized}, {PerfDiagnostics.BlueprintInitMs:F1}ms (mod blueprints: {PerfDiagnostics.ModBlueprintsCreated}).");
            }
        }

        [HarmonyPatch(typeof(BlueprintsCache), nameof(BlueprintsCache.Init))]
        internal static class BlueprintsCacheInitPatch
        {
            [HarmonyPostfix]
            private static void Postfix()
            {
                EnsureInitialized();
            }
        }
    }
}
