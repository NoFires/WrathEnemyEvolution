using System;

namespace WrathEnemyEvolution.Core
{
    public class CombatObservations
    {
        private int m_Attacks;
        private int m_BlockedPhysicalHits;
        private float m_Resistance;
        private float m_Threat;
        private float m_LastDamageTime;

        public int TotalObservations { get; protected set; }
        public float ExpectedHitChance { get; private set; } = 0.5f;
        public bool HasAttackSample => m_Attacks > 0;
        public bool PhysicalBlocked => m_BlockedPhysicalHits >= 2;

        public void RecordAttack(int attackBonus, int targetAC)
        {
            float chance = RiskAndLearningPolicy.ComputeHitProbability(attackBonus, targetAC);
            ExpectedHitChance += (chance - ExpectedHitChance) / Math.Min(++m_Attacks, 4);
            TotalObservations++;
        }

        public void RecordPhysicalHit(bool hurt)
        {
            m_BlockedPhysicalHits = hurt ? 0 : m_BlockedPhysicalHits + 1;
            TotalObservations++;
        }

        public void RecordSpellResistance(bool resisted)
        {
            // A dispel can remove resistance mid-fight. Prefer recent checks over the opening volley.
            m_Resistance += ((resisted ? 1f : 0f) - m_Resistance) * 0.4f;
            TotalObservations++;
        }

        public float ResistanceWeight(float confidence)
        {
            return 1f - 0.85f * confidence * m_Resistance;
        }

        public void RecordThreat(int damage, int maxHp, float now)
        {
            m_Threat = Math.Min(0.45f, RecentThreat(now) + (float)damage / Math.Max(1, maxHp));
            m_LastDamageTime = now;
        }

        public float RecentThreat(float now)
        {
            return m_Threat * RiskAndLearningPolicy.Clamp(1f - (now - m_LastDamageTime) / 12f, 0f, 1f);
        }
    }
}
