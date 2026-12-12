using System.Collections.Generic;

namespace WrathEnemyEvolution.Core
{
    internal sealed class CombatJournal
    {
        private const int Limit = 16;
        private readonly Queue<(float Seconds, string Cn, string En)> m_Entries = new(Limit);
        public IReadOnlyCollection<(float Seconds, string Cn, string En)> Entries => m_Entries;
        public bool Finished { get; private set; }

        public void Clear()
        {
            m_Entries.Clear();
            Finished = false;
        }

        public void Finish() => Finished = true;

        public void Begin()
        {
            if (Finished)
                Clear();
        }

        public void Add(float seconds, string cn, string en)
        {
            Begin();
            if (m_Entries.Count == Limit)
                m_Entries.Dequeue();
            m_Entries.Enqueue((seconds, cn, en));
        }
    }
}
