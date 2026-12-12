using System;
using System.Collections.Generic;
using WrathEnemyEvolution.Blueprints;

namespace WrathEnemyEvolution.Core
{
    internal sealed class PersistentSaveGuard
    {
        private readonly Dictionary<object, (object Context, int Type, int BaseDc)> _pending = new();

        public void Remember(object context, object target, int type, int baseDc) =>
            _pending[target] = (context, type, baseDc);

        public bool TryTake(object context, object target, int type, int baseDc, bool reroll)
        {
            if (target == null || !_pending.TryGetValue(target, out var first))
                return false;
            _pending.Remove(target);
            return reroll && ReferenceEquals(context, first.Context) && type == first.Type && baseDc == first.BaseDc;
        }

        public void Clear() => _pending.Clear();
    }

    internal static class MentalResiliencePolicy
    {
        public static bool ResistsSave(bool hardControl, bool deathDescriptor, string spellGuid, bool includeDeath = false)
        {
            if (deathDescriptor || spellGuid == VanillaGuids.SpellPhantasmalKiller || spellGuid == VanillaGuids.SpellWeird)
                return includeDeath;

            // Fear and Compulsion include soft penalties. Some paralysis and stun spells only report an element.
            return spellGuid switch
            {
                VanillaGuids.SpellDoom or VanillaGuids.SpellBane or VanillaGuids.SpellCrushingDespair => false,
                VanillaGuids.SpellIcyPrison or VanillaGuids.SpellIcyPrisonMass => true,
                VanillaGuids.SpellShout or VanillaGuids.SpellShoutGreater => true,
                _ => hardControl
            };
        }

        public static int Backlash(int maxHp, int hpLeft) =>
            hpLeft <= 1 ? 0 : Math.Min(hpLeft - 1, Math.Min(250, Math.Max(15, maxHp / 4)));
    }
}
