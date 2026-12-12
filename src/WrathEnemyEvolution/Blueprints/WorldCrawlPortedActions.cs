using System;
using System.Collections.Generic;
using Kingmaker.AI.Blueprints;
using Kingmaker.AI.Blueprints.Considerations;
using Kingmaker.Blueprints;
using Kingmaker.ElementsSystem;
using Kingmaker.RuleSystem;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using WrathEnemyEvolution.AI;
using WrathEnemyEvolution.Core;

namespace WrathEnemyEvolution.Blueprints
{
    /// <summary>
    /// Builds curated BlueprintAiCastSpell actions cleanly from verified vanilla templates
    /// for our 6 tactical archetypes across CR tiers. Strictly freezes Saves/SR/Touch AC (+0).
    /// </summary>
    public static class WorldCrawlPortedActions
    {
        private static readonly Dictionary<Tactic, BlueprintAiCastSpell> s_Actions =
            new Dictionary<Tactic, BlueprintAiCastSpell>();

        public static BlueprintAiCastSpell Get(Tactic tactic) => s_Actions[tactic];

        private static bool s_Created;

        public static void EnsureCreated()
        {
            if (s_Created)
                return;

            // Ensure vanilla templates exist gracefully; log warnings if any fails to load.
            s_Actions[Tactic.ArcaneMagicMissile] = CreateAction("WEE_Act_MagicMissile", VanillaGuids.SpellMagicMissile, VanillaGuids.TemplateMagicMissile,
                baseScore: 1.05f, combatCount: 4, cooldownRounds: 1, avoidShieldBuff: true);
            s_Actions[Tactic.ArcaneSnowball] = CreateAction("WEE_Act_Snowball", VanillaGuids.SpellSnowball, VanillaGuids.TemplateMagicMissile,
                baseScore: 1.10f, combatCount: 3, cooldownRounds: 1, extraTargetCons: CustomConsiderations.TargetWeakFort);
            s_Actions[Tactic.ArcaneFireball] = CreateAction("WEE_Act_Fireball", VanillaGuids.SpellFireball, VanillaGuids.TemplateFireball,
                baseScore: 1.25f, combatCount: 2, cooldownRounds: 2, isAoE: true, avoidFriends: true, extraTargetCons: CustomConsiderations.TargetWeakRef);
            s_Actions[Tactic.ArcaneLightningBolt] = CreateAction("WEE_Act_LightningBolt", VanillaGuids.SpellLightningBolt, VanillaGuids.TemplateLightningBolt,
                baseScore: 1.18f, combatCount: 2, cooldownRounds: 1, isAoE: true, extraTargetCons: CustomConsiderations.TargetWeakRef);
            s_Actions[Tactic.ArcaneDeepSlumber] = CreateAction("WEE_Act_DeepSlumber", VanillaGuids.SpellDeepSlumber, VanillaGuids.TemplateHoldMonster,
                baseScore: 1.12f, combatCount: 1, cooldownRounds: 2, isAoE: true, avoidFriends: true, isCc: true, extraTargetCons: CustomConsiderations.TargetWeakWill);
            s_Actions[Tactic.ArcaneFear] = CreateAction("WEE_Act_Fear", VanillaGuids.SpellFear, VanillaGuids.TemplateOverwhelmingPresence,
                baseScore: 1.15f, combatCount: 1, cooldownRounds: 3, isAoE: true, avoidFriends: true, isCc: true, extraTargetCons: CustomConsiderations.TargetWeakWill);
            s_Actions[Tactic.ArcaneHoldPerson] = CreateAction("WEE_Act_HoldPerson", VanillaGuids.SpellHoldPerson, VanillaGuids.TemplateHoldMonster,
                baseScore: 1.20f, combatCount: 2, cooldownRounds: 2, isCc: true, extraTargetCons: CustomConsiderations.TargetWeakWill);
            s_Actions[Tactic.ArcaneHoldMonster] = CreateAction("WEE_Act_HoldMonster", VanillaGuids.SpellHoldMonster, VanillaGuids.TemplateHoldMonster,
                baseScore: 1.22f, combatCount: 2, cooldownRounds: 2, isCc: true, extraTargetCons: CustomConsiderations.TargetWeakWill);
            s_Actions[Tactic.ArcaneIcyPrison] = CreateAction("WEE_Act_IcyPrison", VanillaGuids.SpellIcyPrison, VanillaGuids.TemplateHoldMonster,
                baseScore: 1.28f, combatCount: 2, cooldownRounds: 2, isCc: true, extraTargetCons: CustomConsiderations.TargetWeakRef);
            s_Actions[Tactic.ArcaneChainLightning] = CreateAction("WEE_Act_ChainLightning", VanillaGuids.SpellChainLightning, VanillaGuids.TemplateChainLightning,
                baseScore: 1.35f, combatCount: 2, cooldownRounds: 2, extraTargetCons: CustomConsiderations.TargetWeakRef);
            s_Actions[Tactic.ArcaneHoldMonsterMass] = CreateAction("WEE_Act_HoldMonsterMass", VanillaGuids.SpellHoldMonsterMass, VanillaGuids.TemplateHoldMonster,
                baseScore: 1.38f, combatCount: 1, cooldownRounds: 3, isAoE: true, avoidFriends: false, isCc: true, extraTargetCons: CustomConsiderations.TargetWeakWill);
            s_Actions[Tactic.ArcaneStormbolts] = CreateAction("WEE_Act_Stormbolts", VanillaGuids.SpellStormbolts, VanillaGuids.TemplateChainLightning,
                baseScore: 1.40f, combatCount: 1, cooldownRounds: 3, isAoE: true, avoidFriends: false, self: true);
            s_Actions[Tactic.ArcaneOverwhelmingPresence] = CreateAction("WEE_Act_OverwhelmingPresence", VanillaGuids.SpellOverwhelmingPresence, VanillaGuids.TemplateOverwhelmingPresence,
                baseScore: 1.42f, combatCount: 1, cooldownRounds: 4, isAoE: true, avoidFriends: false, isCc: true, extraTargetCons: CustomConsiderations.TargetWeakWill);
            s_Actions[Tactic.ArcaneDisintegrateSwift] = CreateAction("WEE_Act_DisintegrateSwift", VanillaGuids.SpellDisintegrate, VanillaGuids.TemplateHellfireRay,
                baseScore: 1.25f, combatCount: 2, cooldownRounds: 2, swift: true, extraTargetCons: CustomConsiderations.TargetWeakFort);
            s_Actions[Tactic.ArcaneFireballSwift] = CreateAction("WEE_Act_FireballSwift", VanillaGuids.SpellFireball, VanillaGuids.TemplateFireball,
                baseScore: 1.20f, combatCount: 2, cooldownRounds: 2, swift: true, isAoE: true, avoidFriends: true, extraTargetCons: CustomConsiderations.TargetWeakRef);
            s_Actions[Tactic.ArcaneMirrorImageSwift] = CreateAction("WEE_Act_MirrorImageSwift", VanillaGuids.SpellMirrorImage, VanillaGuids.TemplateHeal,
                baseScore: 1.52f, combatCount: 1, cooldownRounds: 4, swift: true, self: true);
            s_Actions[Tactic.CommanderHaste] = CreateAction("WEE_Act_CommanderHaste", VanillaGuids.SpellHaste, VanillaGuids.TemplateHealMass,
                baseScore: 1.34f, combatCount: 1, cooldownRounds: 4, self: true);

            s_Actions[Tactic.DivineDispelGreater] = CreateAction("WEE_Act_DispelGreater", VanillaGuids.SpellDispelMagicGreaterTarget, VanillaGuids.TemplateDispelMagic,
                baseScore: 1.35f, combatCount: 2, cooldownRounds: 2, forceEnemy: true, extraTargetCons: CustomConsiderations.TargetHeavilyBuffed);
            s_Actions[Tactic.DivineDispelGreaterSwift] = CreateAction("WEE_Act_DispelGreaterSwift", VanillaGuids.SpellDispelMagicGreaterTarget, VanillaGuids.TemplateDispelMagic,
                baseScore: 1.40f, combatCount: 2, cooldownRounds: 2, swift: true, forceEnemy: true, extraTargetCons: CustomConsiderations.TargetHeavilyBuffed);
            s_Actions[Tactic.DivineUnholyBlight] = CreateAction("WEE_Act_UnholyBlight", VanillaGuids.SpellUnholyBlight, VanillaGuids.TemplateFlameStrike,
                baseScore: 1.20f, combatCount: 2, cooldownRounds: 2, isAoE: true, avoidFriends: false, extraTargetCons: CustomConsiderations.TargetWeakWill);
            s_Actions[Tactic.DivineSearingLight] = CreateAction("WEE_Act_SearingLight", VanillaGuids.SpellSearingLight, VanillaGuids.TemplateHellfireRay,
                baseScore: 1.15f, combatCount: 3, cooldownRounds: 1);
            s_Actions[Tactic.DivineFlameStrike] = CreateAction("WEE_Act_FlameStrike", VanillaGuids.SpellFlameStrike, VanillaGuids.TemplateFlameStrike,
                baseScore: 1.25f, combatCount: 2, cooldownRounds: 2, isAoE: true, avoidFriends: true, extraTargetCons: CustomConsiderations.TargetWeakRef);
            s_Actions[Tactic.DivineCommandGreater] = CreateAction("WEE_Act_CommandGreater", VanillaGuids.SpellCommandGreaterFall, VanillaGuids.TemplateCommandGreaterFall,
                baseScore: 1.30f, combatCount: 2, cooldownRounds: 2, isAoE: true, avoidFriends: false, isCc: true, extraTargetCons: CustomConsiderations.TargetWeakWill);
            s_Actions[Tactic.DivineBoneshatter] = CreateAction("WEE_Act_Boneshatter", VanillaGuids.SpellBoneshatter, VanillaGuids.TemplateHellfireRay,
                baseScore: 1.22f, combatCount: 2, cooldownRounds: 2, extraTargetCons: CustomConsiderations.TargetWeakFort);
            s_Actions[Tactic.DivineHeal] = CreateAction("WEE_Act_Heal", VanillaGuids.SpellHealCast, VanillaGuids.TemplateHeal,
                baseScore: 1.45f, combatCount: 2, cooldownRounds: 2, targetFriend: true);
            s_Actions[Tactic.DivineCureSerious] = CreateAction("WEE_Act_CureSerious", VanillaGuids.SpellCureSeriousWoundsCast, VanillaGuids.TemplateHeal,
                baseScore: 1.30f, combatCount: 1, cooldownRounds: 3, targetFriend: true);
            s_Actions[Tactic.DivineRemoveParalysis] = CreateAction("WEE_Act_RemoveParalysis", VanillaGuids.SpellRemoveParalysis, VanillaGuids.TemplateHeal,
                baseScore: 1.48f, combatCount: 1, cooldownRounds: 3, targetFriend: true);
            s_Actions[Tactic.DivineHealMass] = CreateAction("WEE_Act_HealMass", VanillaGuids.SpellHealMass, VanillaGuids.TemplateHealMass,
                baseScore: 1.55f, combatCount: 1, cooldownRounds: 4, targetFriend: true);
            s_Actions[Tactic.DivineBladeBarrier] = CreateAction("WEE_Act_BladeBarrier", VanillaGuids.SpellBladeBarrier, VanillaGuids.TemplateFlameStrike,
                baseScore: 1.28f, combatCount: 1, cooldownRounds: 3, isAoE: true, avoidFriends: true, extraTargetCons: CustomConsiderations.TargetWeakRef);
            s_Actions[Tactic.DivineHarm] = CreateAction("WEE_Act_Harm", VanillaGuids.SpellHarmCast, VanillaGuids.TemplateHellfireRay,
                baseScore: 1.32f, combatCount: 2, cooldownRounds: 2, forceEnemy: true, extraTargetCons: CustomConsiderations.TargetWeakWill);

            s_Actions[Tactic.VanguardVitalStrike] = CreateAction("WEE_Act_VitalStrike", VanillaGuids.AbilityVitalStrikeStandard, VanillaGuids.TemplateVitalStrike,
                baseScore: 1.15f, combatCount: 4, cooldownRounds: 1);
            s_Actions[Tactic.VanguardVitalStrikeImproved] = CreateAction("WEE_Act_VitalStrikeImp", VanillaGuids.AbilityVitalStrikeImproved, VanillaGuids.TemplateVitalStrike,
                baseScore: 1.22f, combatCount: 4, cooldownRounds: 1);
            s_Actions[Tactic.VanguardVitalStrikeGreater] = CreateAction("WEE_Act_VitalStrikeGtr", VanillaGuids.AbilityVitalStrikeGreater, VanillaGuids.TemplateVitalStrike,
                baseScore: 1.30f, combatCount: 4, cooldownRounds: 1);

            s_Actions[Tactic.SenseVitals] = CreateAction("WEE_Act_SenseVitals", VanillaGuids.SpellSenseVitals, VanillaGuids.TemplateHeal,
                baseScore: 1.20f, combatCount: 1, cooldownRounds: 4, self: true);
            s_Actions[Tactic.TrueStrike] = CreateAction("WEE_Act_TrueStrike", VanillaGuids.SpellTrueStrike, VanillaGuids.TemplateHeal,
                baseScore: 1.16f, combatCount: 1, cooldownRounds: 3, self: true);
            s_Actions[Tactic.DivineDispel] = CreateAction("WEE_Act_Dispel", VanillaGuids.SpellDispelMagicTarget, VanillaGuids.TemplateDispelMagic,
                baseScore: 1.24f, combatCount: 1, cooldownRounds: 3, forceEnemy: true, extraTargetCons: CustomConsiderations.TargetHeavilyBuffed);
            s_Created = true;
        }

        private static BlueprintAiCastSpell CreateAction(
            string name,
            string abilityGuid,
            string templateGuid,
            float baseScore,
            int combatCount,
            int cooldownRounds,
            bool swift = false,
            bool isAoE = false,
            bool avoidFriends = true,
            bool isCc = false,
            bool avoidShieldBuff = false,
            bool forceEnemy = false,
            bool targetFriend = false,
            bool self = false,
            Consideration extraTargetCons = null)
        {
            var ability = ResourcesLibrary.TryGetBlueprint<BlueprintAbility>(abilityGuid);
            var template = ResourcesLibrary.TryGetBlueprint<BlueprintAiCastSpell>(templateGuid);
            if (ability == null || ability.HasVariants || template == null)
            {
                Main.Log($"[Warning] Skipped action {name}: missing or non-castable ability ({abilityGuid}) or template ({templateGuid}).");
                return null;
            }

            var action = new TacticalCastSpell
            {
                name = name,
                AssetGuid = BlueprintRegistry.MakeDeterministicGuid(name),
                BaseScore = baseScore,
                CombatCount = combatCount,
                CooldownRounds = cooldownRounds,
                CooldownDice = DiceFormula.Zero,
                StartCooldownRounds = 0,
                AdditionalBehaviour = false,
                // Native OncePerRound forces a one-round cooldown even if CooldownRounds is longer.
                Quickened = swift,
                OncePerRound = false,
                Actions = new ActionList(),
                CheckCasterDistance = template.CheckCasterDistance,
                MinCasterDistanceToLocator = template.MinCasterDistanceToLocator,
                CheckPartyDistance = template.CheckPartyDistance,
                MinPartyDistanceToLocator = template.MinPartyDistanceToLocator,
                MaxPartyDistanceToLocator = template.MaxPartyDistanceToLocator
            };

            action.m_Ability = ability.ToReference<BlueprintAbilityReference>();
            action.m_Variant = null;
            action.m_RandomVariant = false;
            action.m_ForceTargetSelf = self;
            action.m_ForceTargetEnemy = forceEnemy || (!self && !targetFriend && (ability.CanTargetEnemies || ability.CanTargetPoint));
            action.m_TargetPointUnderTarget = ability.CanTargetPoint && !ability.CanTargetEnemies;
            action.m_DeadTargetType = DeadTargetType.AliveOnly;
            action.m_AffectedByImpatience = false;

            var actorCons = new List<ConsiderationReference>
            {
                (swift ? CustomConsiderations.PackGateHighTierSwift : CustomConsiderations.PackGateStandard)
                    .ToReference<ConsiderationReference>()
            };

            if (TryRef(VanillaGuids.ConsiderationChaoticBehaviour, out var chaoticRef))
                actorCons.Add(chaoticRef);

            if (swift && TryRef(VanillaGuids.ConsiderationSwiftActionOffCooldown, out var swiftRef))
                actorCons.Add(swiftRef);

            if (!swift && !targetFriend && !self && templateGuid != VanillaGuids.TemplateVitalStrike
                && TryRef(VanillaGuids.ConsiderationNoThreateningUnits, out var safeCastRef))
            {
                // Avoid casters standing next to two fighters casting long-cast spells without defense.
                actorCons.Add(safeCastRef);
            }

            var targetCons = new List<ConsiderationReference>();
            if (targetFriend)
            {
                if (abilityGuid != VanillaGuids.SpellRemoveParalysis)
                    targetCons.Add(CustomConsiderations.InjuredAlly.ToReference<ConsiderationReference>());
                if (abilityGuid == VanillaGuids.SpellHealMass && TryRef(VanillaGuids.ConsiderationAoEChooseMoreFriends, out var friendsRef))
                    targetCons.Add(friendsRef);
            }
            else if (!self)
            {
                if (TryRef(VanillaGuids.ConsiderationAttackTargetsPriority, out var priorityRef))
                    targetCons.Add(priorityRef);
            }

            if (isAoE)
            {
                targetCons.Add((avoidFriends ? CustomConsiderations.AoEClusterEnemy : CustomConsiderations.AoEClusterEnemySafe)
                    .ToReference<ConsiderationReference>());
                if (avoidFriends && TryRef(VanillaGuids.ConsiderationAoEAvoidFriends, out var avoidRef))
                    targetCons.Add(avoidRef);
            }

            if (isCc)
                targetCons.Add(CustomConsiderations.AntiRedundantCc.ToReference<ConsiderationReference>());

            if (avoidShieldBuff && TryRef(VanillaGuids.ConsiderationNoBuffShield, out var noShieldRef))
                targetCons.Add(noShieldRef);

            if (extraTargetCons != null)
                targetCons.Add(extraTargetCons.ToReference<ConsiderationReference>());

            action.m_ActorConsiderations = actorCons.ToArray();
            action.m_TargetConsiderations = targetCons.ToArray();
            action.OnEnable();

            BlueprintRegistry.RegisterBlueprint(action);
            return action;
        }

        private static bool TryRef(string guid, out ConsiderationReference reference)
        {
            var cons = ResourcesLibrary.TryGetBlueprint<Consideration>(guid);
            if (cons != null)
            {
                reference = cons.ToReference<ConsiderationReference>();
                return true;
            }
            reference = null;
            return false;
        }
    }
}
