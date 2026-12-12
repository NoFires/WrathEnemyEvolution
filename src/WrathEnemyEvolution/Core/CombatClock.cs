namespace WrathEnemyEvolution.Core
{
    // At campaign day 200, adjacent single-precision timestamps are already two seconds apart.
    internal sealed class CombatClock
    {
        private double? m_Origin;

        public float Elapsed(double gameSeconds)
        {
            if (!m_Origin.HasValue || gameSeconds < m_Origin.Value)
                m_Origin = gameSeconds;
            return (float)(gameSeconds - m_Origin.Value);
        }

        public void Reset() => m_Origin = null;
    }
}
