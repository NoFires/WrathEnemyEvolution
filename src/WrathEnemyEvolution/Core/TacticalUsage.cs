using System;

namespace WrathEnemyEvolution.Core
{
    internal readonly struct TacticalUsage
    {
        private readonly int m_Spent;
        private readonly TimeSpan m_ReadyAt;

        private TacticalUsage(int spent, TimeSpan readyAt)
        {
            m_Spent = spent;
            m_ReadyAt = readyAt;
        }

        public TacticalUsage Spend(TimeSpan readyAt) => new TacticalUsage(m_Spent + 1, readyAt);
        public int Remaining(int limit, int nativeCount) => Math.Max(0, limit - Math.Max(m_Spent, nativeCount));
        public int CooldownSeconds(TimeSpan now) => now >= m_ReadyAt ? 0 : (int)Math.Ceiling((m_ReadyAt - now).TotalSeconds);
    }
}
