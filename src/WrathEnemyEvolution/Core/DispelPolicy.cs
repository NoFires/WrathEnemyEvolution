using System;

namespace WrathEnemyEvolution.Core
{
    internal enum DispelResponse
    {
        Native, Suppress, LeaveSuppressed
    }

    internal static class DispelPolicy
    {
        public static bool PreferBuff(double candidate, double current, double duration)
        {
            if (current < duration)
                return candidate > current;
            return candidate >= duration && candidate < current;
        }

        public static int RemainingSeconds(double suppression, double remaining) =>
            (int)Math.Ceiling(Math.Max(0, Math.Min(suppression, remaining)));

        public static DispelResponse Resolve(bool featuredBoss, bool eligible, bool suppressed, bool owned)
        {
            if (featuredBoss || !eligible)
                return DispelResponse.Native;
            if (suppressed && !owned)
                return DispelResponse.LeaveSuppressed;
            return DispelResponse.Suppress;
        }
    }
}
