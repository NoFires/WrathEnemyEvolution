using System.Collections.Generic;
using Kingmaker;
using Kingmaker.Blueprints;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.Enums.Damage;
using WrathEnemyEvolution.Core;

namespace WrathEnemyEvolution.Blueprints
{
    public static class IconicEncounterRegistry
    {
        private static readonly Dictionary<BlueprintGuid, BossEncounterDefinition> s_BossByGuid =
            new Dictionary<BlueprintGuid, BossEncounterDefinition>();

        private static readonly Dictionary<BlueprintGuid, DamageEnergyType> s_SignatureElementByGuid =
            new Dictionary<BlueprintGuid, DamageEnergyType>();

        static IconicEncounterRegistry()
        {
            RegisterBosses();
        }

        public static bool IsKnownBossBlueprint(UnitEntityData unit) =>
            unit?.Blueprint != null && s_BossByGuid.ContainsKey(unit.Blueprint.AssetGuid);

        public static bool TryGetBossDefinition(UnitEntityData unit, out BossEncounterDefinition definition)
        {
            definition = null;
            if (unit?.Blueprint == null)
                return false;

            if (!s_BossByGuid.TryGetValue(unit.Blueprint.AssetGuid, out var boss)
                || !BossCatalog.MatchesArea(boss.BossId, Game.Instance?.CurrentlyLoadedArea?.name))
                return false;

            definition = boss;
            return true;
        }

        public static bool TryGetSignatureElement(UnitEntityData unit, out DamageEnergyType energyType)
        {
            energyType = DamageEnergyType.Fire;
            if (unit?.Blueprint == null)
                return false;

            return s_SignatureElementByGuid.TryGetValue(unit.Blueprint.AssetGuid, out energyType);
        }

        public static bool IsCuratedIconicElite(UnitEntityData unit)
        {
            return TryGetCuratedEliteLoadout(unit, out _, out _);
        }

        public static bool TryGetCuratedEliteLoadout(
            UnitEntityData unit,
            out RaceTraitId raceTrait,
            out UniversalAffixId affix)
        {
            var area = Game.Instance?.CurrentlyLoadedArea;
            if (unit?.Blueprint != null && area != null
                && EliteEncounterCatalog.Entries.TryGetValue((area.AssetGuid.m_Guid, unit.Blueprint.AssetGuid.m_Guid), out var entry))
            {
                raceTrait = entry.RaceTrait;
                affix = entry.Affix;
                return true;
            }

            raceTrait = default;
            affix = default;
            return false;
        }

        private static void RegisterBosses()
        {
            AddBoss(VanillaGuids.UnitWaterElementalLabyrinthBoss, BossId.WaterElemental);
            AddBoss(VanillaGuids.UnitBlightmawDrezenOptional, BossId.Blightmaw, DamageEnergyType.Cold);
            AddBoss(VanillaGuids.UnitHundredFacesBoss, BossId.HundredFaces, DamageEnergyType.Electricity);
            AddBoss(VanillaGuids.UnitHundredFacesBossAlt, BossId.HundredFaces, DamageEnergyType.Electricity);
            AddBoss(VanillaGuids.UnitPlayfulDarkness, BossId.PlayfulDarkness);
            AddBoss(VanillaGuids.UnitStauntonVaneBoss, BossId.StauntonVane);
            AddBoss(VanillaGuids.UnitMinaghoDrezenBoss, BossId.MinaghoDrezen);
            AddBoss(VanillaGuids.UnitJeslyn, BossId.Jeslyn);
            AddBoss(VanillaGuids.UnitMarketNabasu, BossId.MarketNabasu);
            AddBoss(VanillaGuids.UnitXanthir, BossId.Xanthir);
            AddBoss(VanillaGuids.UnitXanthirSecondStage, BossId.Xanthir);
            AddBoss(VanillaGuids.UnitHepzamirah, BossId.Hepzamirah);
            AddBoss(VanillaGuids.UnitBaphomet, BossId.Baphomet);
            AddBoss(VanillaGuids.UnitDeskari, BossId.Deskari);
            AddBoss(VanillaGuids.UnitKhorramzadeh, BossId.Khorramzadeh, DamageEnergyType.Electricity);
            AddBoss(VanillaGuids.UnitAreelu, BossId.Areelu);
            AddBoss(VanillaGuids.UnitAreeluDemonicForm, BossId.Areelu);
            AddBoss(VanillaGuids.UnitMephisto, BossId.Mephistopheles, DamageEnergyType.Fire);
            AddBoss(VanillaGuids.UnitMephistoAzata, BossId.Mephistopheles, DamageEnergyType.Fire);
            AddBoss(VanillaGuids.UnitMelazmera, BossId.Melazmera);
            AddBoss(VanillaGuids.UnitPatheticQuasit, BossId.PatheticQuasit);
            AddBoss(VanillaGuids.UnitPatheticQuasit1, BossId.PatheticQuasit);
            AddBoss(VanillaGuids.UnitPatheticQuasit2, BossId.PatheticQuasit);
            AddBoss(VanillaGuids.UnitPatheticQuasit3, BossId.PatheticQuasit);
            AddBoss(VanillaGuids.UnitAlderpash, BossId.Alderpash);
            AddBoss(VanillaGuids.UnitAreshkagal, BossId.Areshkagal);
        }

        private static void AddBoss(string guidString, BossId id, DamageEnergyType? signatureElement = null)
        {
            var guid = BlueprintGuid.Parse(guidString);
            if (guid == BlueprintGuid.Empty)
                return;

            s_BossByGuid.Add(guid, BossCatalog.Encounters[id]);
            if (signatureElement.HasValue)
            {
                s_SignatureElementByGuid[guid] = signatureElement.Value;
            }
        }
    }
}
