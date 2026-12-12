using Kingmaker;
using Kingmaker.Armies.TacticalCombat;
using Kingmaker.Armies.TacticalCombat.Parts;
using Kingmaker.Blueprints;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.GameModes;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Parts;
using WrathEnemyEvolution.Blueprints;

namespace WrathEnemyEvolution
{
    internal static class EnemyScope
    {
        private static readonly BlueprintGuid s_Summoned = BlueprintGuid.Parse(VanillaGuids.FactionSummoned);

        public static bool CanChooseActions(UnitEntityData unit) =>
            Game.Instance?.CurrentMode == GameModeType.Default && IsEnemy(unit) && unit.IsInCombat
            && !unit.Passive && !unit.IsSleeping && !unit.State.Features.IsIgnoredByCombat
            && unit.CutsceneControlledUnit?.GetCurrentlyActive() == null;

        public static bool IsEnemy(UnitEntityData unit)
        {
            return Game.Instance?.Player != null && !TacticalCombatHelper.IsActive && unit != null && !unit.IsDisposed
                && unit.Descriptor?.Faction != null
                && !unit.IsPlayerFaction && !unit.IsDirectlyControllable && !unit.IsMainCharacter
                && unit.Get<UnitPartTacticalCombat>() == null
                && unit.Group != null && !unit.Group.IsFake && !unit.Group.IsPlayerParty
                && unit.Blueprint?.m_Faction?.Guid != s_Summoned
                && unit.Get<UnitPartSummonedMonster>() == null && unit.IsPlayersEnemy
                && (!IconicEncounterRegistry.IsKnownBossBlueprint(unit)
                    || (IconicEncounterRegistry.TryGetBossDefinition(unit, out var boss)
                        && (!boss.StorySensitive || (Main.Settings.EnableStoryBossPhases && Main.Settings.EnableBossPhaseSystem))));
        }
    }
}
