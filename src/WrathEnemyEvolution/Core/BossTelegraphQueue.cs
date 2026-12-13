using System;
using System.Collections.Generic;

namespace WrathEnemyEvolution.Core
{
    internal sealed class BossTelegraphQueue
    {
        private readonly Queue<BossPhaseDefinition> m_Phases = new Queue<BossPhaseDefinition>();
        private readonly HashSet<string> m_Targets = new HashSet<string>();
        private float m_NextCast;
        public int PulseIndex { get; private set; }
        public bool HasPending => m_Phases.Count > 0;

        public BossPhaseDefinition PeekNextPhase() => m_Phases.Count > 0 ? m_Phases.Peek() : null;

        public int RemainingPulsesFor(BossPhaseDefinition phase)
        {
            if (phase == null || m_Phases.Count == 0)
                return 0;
            int count = 0;
            foreach (var queued in m_Phases)
            {
                if (queued == phase)
                    count++;
                else
                    break;
            }
            return count;
        }

        public static int PulseCount(BossActionEffectKind effect) =>
            effect == BossActionEffectKind.Storm || effect == BossActionEffectKind.FinalTide
                ? 3 : effect == BossActionEffectKind.Mischief ? 2 : 1;

        // All candidates are within 18 m. Prefer a new target, but keep solo players eligible.
        public float TargetScore(string unitId, float distance) => m_Targets.Contains(unitId) ? distance - 20f : distance;

        public void Enqueue(BossPhaseDefinition phase, float now)
        {
            var effect = phase.EffectKind;
            if (m_Phases.Count == 0)
                m_NextCast = Math.Max(m_NextCast, now + (effect == BossActionEffectKind.ShadowHuntPounce ? 2f : 0f));
            int count = PulseCount(effect);
            for (int i = 0; i < count; i++)
                m_Phases.Enqueue(phase);
        }

        public BossPhaseDefinition Ready(float now) =>
            m_Phases.Count > 0 && now >= m_NextCast ? m_Phases.Peek() : null;

        public float SecondsUntilCast(float now) => m_Phases.Count == 0 ? 0f : Math.Max(0f, m_NextCast - now);

        public void Advance(float now, string targetId = null)
        {
            var previous = m_Phases.Dequeue();
            if (m_Phases.Count > 0 && m_Phases.Peek() == previous)
            {
                if (targetId != null)
                    m_Targets.Add(targetId);
                PulseIndex++;
                m_NextCast = now + (previous.EffectKind == BossActionEffectKind.Mischief ? 4f : 8f);
            }
            else
            {
                m_NextCast = now + previous.TelegraphDelaySeconds + 0.5f;
                m_Targets.Clear();
                PulseIndex = 0;
            }
        }

        public int FinishPulse(BossPhaseDefinition phase, float now, bool interrupted)
        {
            if (interrupted)
            {
                int cancelled = 0;
                while (m_Phases.Count > 0 && m_Phases.Peek() == phase)
                {
                    m_Phases.Dequeue();
                    cancelled++;
                }
                m_Targets.Clear();
                PulseIndex = 0;
                m_NextCast = now + 0.5f;
                return cancelled;
            }

            m_NextCast = Math.Max(m_NextCast, now + 0.5f);
            return 0;
        }

        public void Clear()
        {
            m_Phases.Clear();
            m_Targets.Clear();
            m_NextCast = 0f;
            PulseIndex = 0;
        }
    }
}
