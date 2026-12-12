using System.Collections.Generic;

namespace WrathEnemyEvolution.Core
{
    public sealed class RtwpTickSchedule
    {
        private const int Phases = 10;
        private readonly HashSet<string> m_Units = new HashSet<string>();
        private readonly Queue<string> m_Deferred = new Queue<string>();
        private readonly HashSet<string> m_Queued = new HashSet<string>();
        private string m_Priority;
        private int m_Phase;

        public int ActiveCount { get; private set; }
        public int DeferredCount => m_Deferred.Count;

        public void Advance()
        {
            m_Phase = (m_Phase + 1) % Phases;
            if (m_Phase == 0)
            {
                ActiveCount = m_Units.Count;
                m_Units.Clear();
            }

            m_Priority = m_Deferred.Count > 0 ? m_Deferred.Dequeue() : null;
            if (m_Priority != null)
                m_Queued.Remove(m_Priority);
        }

        public bool Allow(string id, bool hasAiCommand, bool overBudget)
        {
            if (string.IsNullOrEmpty(id))
                return true;
            m_Units.Add(id);
            // Never delay an idle unit. A deferred unit gets a native tick even if the next frame is full.
            if (!hasAiCommand || id == m_Priority)
                return true;
            if (!overBudget)
                return (uint)id.GetHashCode() % Phases == m_Phase;
            if (m_Deferred.Count >= 128)
                return true;
            if (m_Queued.Add(id))
                m_Deferred.Enqueue(id);
            return false;
        }
    }
}
