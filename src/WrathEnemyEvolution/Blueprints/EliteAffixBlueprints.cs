using System;
using System.Collections.Generic;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Classes;
using Kingmaker.Blueprints.JsonSystem;
using Kingmaker.Designers.Mechanics.Buffs;
using Kingmaker.EntitySystem.Stats;
using Kingmaker.Enums;
using Kingmaker.Enums.Damage;
using Kingmaker.Localization;
using Kingmaker.ResourceLinks;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using Kingmaker.UnitLogic.Buffs.Blueprints;
using Kingmaker.UnitLogic.Buffs.Components;
using Kingmaker.UnitLogic.FactLogic;
using Kingmaker.UnitLogic.Mechanics;
using WrathEnemyEvolution.Core;

namespace WrathEnemyEvolution.Blueprints
{
    /// <summary>
    /// Creates and registers inspectable BlueprintFeatures for all 6 Race Traits,
    /// 8 Universal Affixes, and runtime BlueprintBuff markers/auras.
    /// Zero Save/SR/Touch-AC penalties or bonuses violate Redline A.
    /// </summary>
    public static class EliteAffixBlueprints
    {
        private static readonly Dictionary<RaceTraitId, BlueprintFeature> s_RaceTraits =
            new Dictionary<RaceTraitId, BlueprintFeature>();

        private static readonly Dictionary<UniversalAffixId, BlueprintFeature> s_UniversalAffixes =
            new Dictionary<UniversalAffixId, BlueprintFeature>();

        private static readonly Dictionary<DamageEnergyType, BlueprintBuff> s_AdaptiveBuffs =
            new Dictionary<DamageEnergyType, BlueprintBuff>();

        private static readonly List<(string Key, string Cn, string En)> s_LocalizedEntries =
            new List<(string Key, string Cn, string En)>();

        public static BlueprintFeature FeatureMentalResilience { get; private set; }
        public static BlueprintBuff BuffEncounter { get; private set; }
        public static BlueprintBuff BuffTacticalActions { get; private set; }
        public static BlueprintBuff BuffMentalResilience { get; private set; }
        public static BlueprintBuff BuffStaggeredBrief { get; private set; }
        public static BlueprintBuff BuffFortifiedBarrier { get; private set; }
        public static BlueprintBuff BuffBloodRage { get; private set; }
        public static BlueprintBuff BuffWarCry { get; private set; }
        public static BlueprintBuff BuffAbyssalSurge { get; private set; }
        public static BlueprintBuff BuffOverloadedCircuit { get; private set; }
        public static BlueprintBuff BuffPainLink { get; private set; }
        public static BlueprintBuff BuffDeathEmbersMark { get; private set; }
        public static BlueprintBuff BuffSpellCounterReady { get; private set; }

        // --- M3a Boss Phase & Counterplay Buffs (zero Save/SR/Touch-AC buffs) ---
        public static BlueprintBuff BuffBossPhaseShield { get; private set; }
        public static BlueprintBuff BuffPhaseBreakerExposed { get; private set; }
        public static BlueprintBuff BuffSteamArmorMelt { get; private set; }
        public static BlueprintBuff BuffFallenOath { get; private set; }
        public static BlueprintBuff BuffAbyssalDespair { get; private set; }
        public static BlueprintBuff BuffShadowPursuit { get; private set; }

        // --- M2 Boss Flavor & Counterplay Buffs (zero Save/SR/Touch-AC buffs) ---
        public static BlueprintBuff BuffQuasitGigglingShrink { get; private set; }
        public static BlueprintBuff BuffQuasitBoastExposed { get; private set; }
        public static BlueprintBuff BuffShadowMantleDisrupted { get; private set; }
        public static BlueprintBuff BuffXanthirSwarmDispersed { get; private set; }

        // --- M1 Counterplay Payoff, Squad Formation & Role Visual Cue Buffs ---
        public static BlueprintBuff BuffTacticalOpening { get; private set; }
        public static BlueprintBuff BuffSpellOpening { get; private set; }
        public static BlueprintBuff BuffCounterplayExposed { get; private set; }
        public static BlueprintBuff BuffFormationSynergy { get; private set; }

        // --- M3 Turn-Based Counterplay Prep Buff (zero Save/SR/Touch-AC buffs) ---
        public static BlueprintBuff BuffTbTelegraphPrep { get; private set; }
        private static readonly Dictionary<EliteRoleVisualId, BlueprintBuff> s_RoleVisualBuffs =
            new Dictionary<EliteRoleVisualId, BlueprintBuff>();
        private static readonly Dictionary<BossId, BlueprintBuff> s_BossBriefings = new Dictionary<BossId, BlueprintBuff>();

        private static bool s_Created;

        public static void EnsureCreated()
        {
            if (s_Created)
                return;

            // --- 6 Race Traits ---
            RegisterRaceTrait(RaceTraitId.AbyssalBloodlust, "WEE_Trait_AbyssalBloodlust",
                "深渊渴血", "Abyssal Bloodlust",
                "击倒目标/召唤物或首次跌破 35% 生命值时，触发 6 秒加速与狂化冲锋。反制：勿用炮灰召唤物送人头，低血期留硬控。",
                "Gains a 6s speed/attack surge on takedowns or when first dropping below 35% HP. Counter: avoid feeding summon fodder.");

            RegisterRaceTrait(RaceTraitId.FanaticSacrifice, "WEE_Trait_FanaticSacrifice",
                "狂信献祭", "Fanatic Sacrifice",
                "附近队友阵亡或自身降至 35% 生命值时，鼓舞 12m 内队友，攻击检定和伤害各 +2，持续 12 秒。每战一次。",
                "Once per combat, rallies allies within 12m for 12s (+2 attack and damage) on a nearby ally's death or at 35% HP.");

            RegisterRaceTrait(RaceTraitId.GraveChill, "WEE_Trait_GraveChill",
                "墓穴寒凛", "Grave Chill",
                "首次降至 35% 生命值时释放 5m 负能量寒潮。附近有不死队友存活时获得 6 秒临时生命护壁。反制：防死结界或先清不死随从。",
                "At 35% HP releases a 5m negative energy pulse. A surviving undead ally within 12m grants a 6s barrier. Counter with Death Ward or eliminate the undead first.");

            RegisterRaceTrait(RaceTraitId.OverloadCircuit, "WEE_Trait_OverloadCircuit",
                "过载能量回路", "Overload Energy Circuit",
                "闪电或强酸伤害可击碎临时生命护壁，触发「回路过载」（AC -6 持续 2 轮，12 秒冷却）。过载期间无法获得护壁。",
                "Lightning or acid damage strips temporary barriers and triggers Circuit Overload (-6 AC for 2 rounds, 12s cooldown). Prevents barriers while overloaded.");

            RegisterRaceTrait(RaceTraitId.RunicResonance, "WEE_Trait_RunicResonance",
                "符文共鸣装甲", "Runic Resonance Armor",
                "首次降至 35% 生命值时释放 5m 力场震波。精金武器或力场伤害可提前击碎符文，取消本次震波。",
                "At 35% HP releases a 5m force shockwave. Adamantine or force damage shatters the rune and prevents the wave.");

            RegisterRaceTrait(RaceTraitId.ApexTrample, "WEE_Trait_ApexTrample",
                "领主威压践踏", "Apex Lord Trample",
                "首次降至 35% 生命值时蓄力 2.5 秒，令 4.5 米内敌人踉跄 1 轮。使其无法行动或将其推出预警圈即可打断，本战不会再发动。",
                "At 35% HP, winds up for 2.5s and staggers enemies within 4.5 m for 1 round. Incapacitate or push the bearer out of the circle to cancel the only attempt.");

            // --- 8 Universal Affixes ---
            RegisterAffix(UniversalAffixId.FortifiedBarrier, "WEE_Affix_FortifiedBarrier",
                "词条·坚韧护壁", "Affix: Fortified Barrier",
                "首次跌破 60% 生命值时获得一次临时生命护壁（绝不阻止开局抢先攻爆发）。反制：强攻破盾或等 6 秒衰减。",
                "Once per combat when first dropping below 60% HP, gains temporary HP barrier (6s). Never blocks opening alpha strikes.");

            RegisterAffix(UniversalAffixId.BloodRage, "WEE_Affix_BloodRage",
                "词条·受击叠怒", "Affix: Blood Rage",
                "受击叠怒，0.9 秒冷却，每层攻击检定 +1、伤害 +2。首次降至 35% 生命值时叠满 6 层并加速，脱伤 6 秒后清空。",
                "Gains +1 attack and +2 damage per hit (0.9s cooldown). At 35% HP surges to 6 stacks and accelerates. Resets after 6s without damage.");

            RegisterAffix(UniversalAffixId.WarCry, "WEE_Affix_WarCry",
                "词条·战吼协防", "Affix: Rallying War Cry",
                "自身或附近队友降至 35% 生命值时激励 15m 内队友（攻击检定和伤害各 +2，持续和冷却均为 12 秒）。击杀携带者即可解除。",
                "At 35% HP or when a nearby ally is wounded to 35%, rallies allies within 15m (+2 attack and damage, 12s duration and cooldown). Ends on bearer death.");

            RegisterAffix(UniversalAffixId.AdaptiveCarapace, "WEE_Affix_AdaptiveCarapace",
                "词条·元素适应甲壳", "Affix: Adaptive Carapace",
                "6 秒内同一元素累计伤害达到最大生命值的 3% 时，获得该元素抗性 20，持续 15 秒。仅保留一种，切换冷却 3 秒。",
                "Taking 3% max HP in one element within 6s grants resistance 20 to it for 15s. Only one active element, 3s switch cooldown.");

            RegisterAffix(UniversalAffixId.SpellCounter, "WEE_Affix_SpellCounter",
                "词条·法术反制者", "Affix: Spell Counter",
                "对 15m 内敌方施法产生奥术反震（严格 6 秒冷却）。反制：先用低环或迅捷法术骗进冷却再丢核心大招！",
                "Triggers minor arcane backlash when nearby player casts a spell (strict 6s ICD). Counter: bait with low-level/swift spells.");

            RegisterAffix(UniversalAffixId.DeathEmbers, "WEE_Affix_DeathEmbers",
                "词条·阵亡余烬", "Affix: Death Embers",
                "阵亡后留下 2.5 秒清晰预警，随后生成持续 6 秒的燃烧地面池（同场最多 1 个预警圈）。反制：及时微调近战站位。",
                "On death, telegraphs for 2.5s then ignites a 6s burning DOT pool (max 1 active circle per combat).");

            RegisterAffix(UniversalAffixId.AbyssalPainLink, "WEE_Affix_AbyssalPainLink",
                "词条·深渊痛楚链接", "Affix: Abyssal Pain Link",
                "向一名友军转移 25% 所受伤害。拉开至 12 米以外、切断双方视线或击杀任一方均可解除，断链后不再重连。",
                "Transfers 25% of incoming damage to an ally. Separate them by more than 12 m, block line of sight or defeat either to sever the link for the rest of combat.");

            RegisterAffix(UniversalAffixId.SpellbreakerFocus, "WEE_Affix_SpellbreakerFocus",
                "词条·破法专注", "Affix: Spellbreaker Focus",
                "命中玩家目标时触发 1 次「临时增益压制」（6s CD，压制 1 项增益 15 秒，战后自动恢复不毁 24h Buff）。",
                "On hit (6s ICD), temporarily suppresses 1 visible spell buff for 15s (auto-restores post-combat).");

            FeatureMentalResilience = CreateFeature("WEE_Feature_MentalResilience",
                "高配保护·心智韧性", "Mental Resilience",
                "持有 1 层可消耗心智韧性：首次被即死/硬控命中时消耗该层，免疫控制并改为承受高额精神重创 + 1 轮踉跄；第二发照常生效。",
                "1 consumable stack: downgrades the FIRST failed instant-death/hard-CC save into psychic backlash + Staggered (1r).");

            // --- Runtime Buffs ---
            BuffEncounter = CreateBuff("WEE_Buff_Encounter", "战斗强化", "Encounter",
                "本场战斗有效。", "Lasts for this combat.", StackingType.Replace);
            BuffEncounter.m_Flags = BlueprintBuff.Flags.HiddenInUi;
            BuffTacticalActions = CreateBuff("WEE_Buff_TacticalActions", "战术动作", "Tactical actions",
                "本场战斗有效。", "Lasts for this combat.", StackingType.Replace);
            BuffTacticalActions.m_Flags = BlueprintBuff.Flags.HiddenInUi;

            BuffMentalResilience = CreateBuff("WEE_Buff_MentalResilience",
                "心智韧性", "Mental Resilience",
                "抵消一次硬控，精英还能抵消法术即死。代价为最多 250 点反噬和 1 轮踉跄。纯伤害法术不消耗此效果。重点首领的即死另按命匣规则处理。",
                "Negates one hard control or, for elites, an instant spell kill. Costs up to 250 HP and 1 round of stagger. Damage alone does not consume it. Featured bosses use separate death rules.",
                StackingType.Replace);

            BuffStaggeredBrief = CreateBuff("WEE_Buff_StaggeredBrief",
                "心智震荡（踉跄）", "Mental Shock (Staggered)",
                "因触发防即死/强震波保护而陷入短暂踉跄。",
                "Briefly Staggered by psychic backlash or trample shockwave.",
                StackingType.Replace,
                addStaggered: true);

            BuffFortifiedBarrier = CreateBuff("WEE_Buff_FortifiedBarrier",
                "坚韧护壁", "Fortified Barrier",
                "临时生命护壁，最多持续 6 秒。护盾量为最大生命值的 15%，上限为挑战等级的 3 倍。",
                "Temporary HP for 6s equal to 15% max HP, capped at 3 × CR.",
                StackingType.Replace);

            BuffBloodRage = CreateBuff("WEE_Buff_BloodRage",
                "受击叠怒", "Blood Rage",
                "每层攻击检定 +1、伤害 +2（最多 6 层，0.9s 叠层冷却）。",
                "+1 AB and +2 Damage per stack (max 6 stacks, 0.9s ICD).",
                StackingType.Rank,
                ranks: 6,
                comps: new BlueprintComponent[]
                {
                    CreateStatBonus("$RageAb", StatType.AdditionalAttackBonus, 1, ModifierDescriptor.Morale),
                    CreateStatBonus("$RageDmg", StatType.AdditionalDamage, 2, ModifierDescriptor.Morale)
                });

            BuffWarCry = CreateBuff("WEE_Buff_WarCry",
                "战吼协防", "Rallying War Cry",
                "战吼鼓舞：攻击检定 +2、伤害 +2。",
                "Rallied by elite War Cry (+2 AB, +2 Damage).",
                StackingType.Replace,
                comps: new BlueprintComponent[]
                {
                    CreateStatBonus("$CryAb", StatType.AdditionalAttackBonus, 2, ModifierDescriptor.Morale),
                    CreateStatBonus("$CryDmg", StatType.AdditionalDamage, 2, ModifierDescriptor.Morale)
                });

            BuffAbyssalSurge = CreateBuff("WEE_Buff_AbyssalSurge",
                "深渊狂化", "Abyssal Surge",
                "深渊渴血激增：移速 +15、攻击检定 +2。",
                "Abyssal frenzy (+15 Speed, +2 AB).",
                StackingType.Replace,
                comps: new BlueprintComponent[]
                {
                    CreateStatBonus("$SurgeSpd", StatType.Speed, 15, ModifierDescriptor.Enhancement),
                    CreateStatBonus("$SurgeAb", StatType.AdditionalAttackBonus, 2, ModifierDescriptor.Enhancement)
                });

            BuffShadowPursuit = CreateBuff("WEE_Buff_ShadowPursuit",
                "暗影追猎", "Shadow Pursuit",
                "预警 2 秒后追猎指定目标，移动速度 +15，最多 6 秒。由非召唤队友在 3 米内护卫目标，或脱离视野，可中止追猎。",
                "After a 2s warning, pursues the marked target at +15 speed for up to 6s. Break sight or guard the target with a non-summoned ally within 3m.",
                StackingType.Replace,
                comps: new BlueprintComponent[] { CreateStatBonus("$PursuitSpeed", StatType.Speed, 15, ModifierDescriptor.Enhancement) });

            BuffOverloadedCircuit = CreateBuff("WEE_Buff_OverloadedCircuit",
                "回路过载（破甲）", "Overloaded Circuit",
                "能量回路过载瘫痪！AC -6。",
                "Energy circuit overloaded (-6 AC penalty).",
                StackingType.Replace,
                comps: new BlueprintComponent[]
                {
                    CreateStatBonus("$OverloadAc", StatType.AC, -6, ModifierDescriptor.Penalty)
                });

            BuffPainLink = CreateBuff("WEE_Buff_PainLink",
                "深渊痛楚链接", "Abyssal Pain Link",
                "链接转移 25% 所受伤害。拉开至 12 米以外、切断视线或击杀任一方可永久断开本战链接。",
                "The link transfers 25% of damage. Break line of sight, separate by more than 12 m or defeat either to end the link.",
                StackingType.Replace);

            BuffDeathEmbersMark = CreateBuff("WEE_Buff_DeathEmbersMark",
                "余烬印记", "Death Embers Mark",
                "阵亡 2.5 秒后将在原地引燃 6 秒灼烧地面池。",
                "Telegraphs 2.5s after death before creating a 6s burning DOT pool.",
                StackingType.Replace);

            BuffSpellCounterReady = CreateBuff("WEE_Buff_SpellCounterReady",
                "奥术反制就绪", "Spell Counter Ready",
                "充能就绪（6s CD）：对 15m 内下一个施法者产生反震并进入冷却。",
                "Ready (6s ICD): triggers minor backlash on next nearby spell.",
                StackingType.Replace);

            RegisterAdaptiveEnergyBuff(DamageEnergyType.Fire, "适应甲壳：火焰", "Adaptive: Fire Resist 20");
            RegisterAdaptiveEnergyBuff(DamageEnergyType.Cold, "适应甲壳：寒冷", "Adaptive: Cold Resist 20");
            RegisterAdaptiveEnergyBuff(DamageEnergyType.Electricity, "适应甲壳：闪电", "Adaptive: Electricity Resist 20");
            RegisterAdaptiveEnergyBuff(DamageEnergyType.Acid, "适应甲壳：强酸", "Adaptive: Acid Resist 20");
            RegisterAdaptiveEnergyBuff(DamageEnergyType.Sonic, "适应甲壳：音波", "Adaptive: Sonic Resist 20");

            // --- M3a Boss Phase & Counterplay Buffs ---
            BuffBossPhaseShield = CreateBuff("WEE_Buff_BossPhaseShield",
                "Boss 阶段护盾", "Boss Phase Shield",
                "阶段转换激活的临时护盾（天生甲 AC +4，可用阶段命匣击碎或等待结束）。",
                "Temporary phase barrier (+4 Natural Armor AC; stripped by Phase Death-Breaker).",
                StackingType.Replace,
                comps: new BlueprintComponent[]
                {
                    CreateStatBonus("$PhaseShieldAc", StatType.AC, 4, ModifierDescriptor.NaturalArmor)
                });

            BuffPhaseBreakerExposed = CreateBuff("WEE_Buff_PhaseBreakerExposed",
                "命匣破防", "Phase Breaker Exposed",
                "即死突破阶段命匣奖励：阶段护盾已击碎、当前 DR 已清空、AC -4（绝不降低三豁免）。",
                "Phase Death-Breaker reward: phase shield & DR stripped, -4 AC (saves unchanged).",
                StackingType.Replace,
                comps: new BlueprintComponent[]
                {
                    CreateStatBonus("$BreakerExposedAc", StatType.AC, -4, ModifierDescriptor.Penalty)
                });

            BuffSteamArmorMelt = CreateBuff("WEE_Buff_SteamArmorMelt",
                "蒸汽融甲", "Steam Armor Melt",
                "火焰击中水元素触发正向破局：AC -4，持续 2 轮！",
                "Fire hit melted icy armor (-4 AC for 2 rounds).",
                StackingType.Replace,
                comps: new BlueprintComponent[]
                {
                    CreateStatBonus("$SteamMeltAc", StatType.AC, -4, ModifierDescriptor.Penalty)
                });

            BuffFallenOath = CreateBuff("WEE_Buff_FallenOath",
                "堕落圣誓", "Fallen Oath",
                $"米娜戈受压或阵亡后斯汤顿陷入狂怒（+{BossFlavorPolicy.FallenOathAttackBonus} AB，+{BossFlavorPolicy.FallenOathDamageBonus} 伤害，+{BossFlavorPolicy.FallenOathSpeedBonus} 移速；三豁免不变），同时舍防露出破绽（AC {BossFlavorPolicy.FallenOathRecklessAcPenalty}）。击杀顺序反制：先压制米娜戈即可逼出斯汤顿破绽并趁机集火！",
                $"Pressuring or defeating Minagho drives Staunton into a reckless frenzy (+{BossFlavorPolicy.FallenOathAttackBonus} AB, +{BossFlavorPolicy.FallenOathDamageBonus} DMG, +{BossFlavorPolicy.FallenOathSpeedBonus} Speed; saves unchanged) while exposing a Reckless Opening ({BossFlavorPolicy.FallenOathRecklessAcPenalty} AC). Kill-order counterplay: pressure Minagho first to expose Staunton's guard, then focus him down!",
                StackingType.Replace,
                comps: new BlueprintComponent[]
                {
                    CreateStatBonus("$FallenOathAb", StatType.AdditionalAttackBonus, BossFlavorPolicy.FallenOathAttackBonus, ModifierDescriptor.Morale),
                    CreateStatBonus("$FallenOathDmg", StatType.AdditionalDamage, BossFlavorPolicy.FallenOathDamageBonus, ModifierDescriptor.Morale),
                    CreateStatBonus("$FallenOathSpd", StatType.Speed, BossFlavorPolicy.FallenOathSpeedBonus, ModifierDescriptor.Morale),
                    CreateStatBonus("$FallenOathRecklessAc", StatType.AC, BossFlavorPolicy.FallenOathRecklessAcPenalty, ModifierDescriptor.Penalty)
                });

            BuffAbyssalDespair = CreateBuff("WEE_Buff_AbyssalDespair",
                "深渊绝望", "Abyssal Despair",
                $"斯汤顿受压或阵亡后米娜戈展开幻象护盾（天生护甲 +{BossFlavorPolicy.AbyssalDespairNaturalArmorBonus}，移速 +{BossFlavorPolicy.AbyssalDespairSpeedBonus}；三豁免不变）。击杀顺序反制：用接触攻击/射线绕过幻盾，并打断她的定身他人！",
                $"Pressuring or defeating Staunton raises Minagho's illusory veil (+{BossFlavorPolicy.AbyssalDespairNaturalArmorBonus} Natural Armor, +{BossFlavorPolicy.AbyssalDespairSpeedBonus} Speed; saves unchanged). Kill-order counterplay: bypass the veil with touch/ray attacks and interrupt her Hold Person!",
                StackingType.Replace,
                comps: new BlueprintComponent[]
                {
                    CreateStatBonus("$DespairAc", StatType.AC, BossFlavorPolicy.AbyssalDespairNaturalArmorBonus, ModifierDescriptor.NaturalArmor),
                    CreateStatBonus("$DespairSpd", StatType.Speed, BossFlavorPolicy.AbyssalDespairSpeedBonus, ModifierDescriptor.Enhancement)
                });

            // --- M2 Boss Flavor & Counterplay Buffs ---
            BuffQuasitGigglingShrink = CreateBuff("WEE_Buff_QuasitGigglingShrink",
                "咯咯缩小术", "Giggling Shrink",
                "被可悲夸塞魔的恶作剧缩小 1 个体型等级（持续 6 秒，战后自动恢复）。",
                "Shrunk 1 size category by the Pathetic Quasit's prank (6s; auto-restores after combat).",
                StackingType.Replace,
                comps: new BlueprintComponent[]
                {
                    new ChangeUnitSize { name = "$QuasitShrink", SizeDelta = -1 }
                });
            BuffQuasitGigglingShrink.m_Flags = 0;

            BuffQuasitBoastExposed = CreateBuff("WEE_Buff_QuasitBoastExposed",
                "炫耀破绽", "Boastful Opening",
                $"可悲夸塞魔得意忘形或恶作剧反噬露出破绽：AC {BossFlavorPolicy.QuasitBoastAcPenalty}（三豁免不变）。趁机集火可触发破局奖励！",
                $"The Pathetic Quasit is exposed by boasting or prank backlash: {BossFlavorPolicy.QuasitBoastAcPenalty} AC (saves unchanged). Punish it for a counterplay payoff!",
                StackingType.Replace,
                comps: new BlueprintComponent[]
                {
                    CreateStatBonus("$QuasitBoastAc", StatType.AC, BossFlavorPolicy.QuasitBoastAcPenalty, ModifierDescriptor.Penalty)
                });
            BuffQuasitBoastExposed.m_Flags = 0;

            BuffShadowMantleDisrupted = CreateBuff("WEE_Buff_ShadowMantleDisrupted",
                "猎手失势", "Shadow Mantle Disrupted",
                $"暗影狩猎受阻导致暗影斗篷动摇：AC {BossFlavorPolicy.ShadowMantleDisruptedAcPenalty}，持续 12 秒（三豁免不变）。",
                $"Shadow Hunt was foiled, destabilizing Playful Darkness's mantle: {BossFlavorPolicy.ShadowMantleDisruptedAcPenalty} AC for 12s (saves unchanged).",
                StackingType.Replace,
                comps: new BlueprintComponent[]
                {
                    CreateStatBonus("$ShadowMantleAc", StatType.AC, BossFlavorPolicy.ShadowMantleDisruptedAcPenalty, ModifierDescriptor.Penalty)
                });
            BuffShadowMantleDisrupted.m_Flags = 0;

            BuffXanthirSwarmDispersed = CreateBuff("WEE_Buff_XanthirSwarmDispersed",
                "虫群溃散", "Swarm Dispersed",
                $"双元素冲击驱散虫群护体，本体暴露：AC {BossFlavorPolicy.XanthirSwarmDispersedAcPenalty}，持续 12 秒（三豁免不变）。",
                $"Dual-element hits dispersed the swarm, exposing the host: {BossFlavorPolicy.XanthirSwarmDispersedAcPenalty} AC for 12s (saves unchanged).",
                StackingType.Replace,
                comps: new BlueprintComponent[]
                {
                    CreateStatBonus("$XanthirDispersedAc", StatType.AC, BossFlavorPolicy.XanthirSwarmDispersedAcPenalty, ModifierDescriptor.Penalty)
                });
            BuffXanthirSwarmDispersed.m_Flags = 0;

            // --- M1 Counterplay Payoff, Squad Formation & Role Visual Cue Buffs ---
            BuffTacticalOpening = CreateBuff("WEE_Buff_TacticalOpening",
                "洞察破绽", "Tactical Opening",
                $"战术反制激励：+{CounterplayPayoffPolicy.TacticalOpeningAttackBonus} 攻击/武器伤害，+{CounterplayPayoffPolicy.TacticalOpeningSpellDamageBonusPercent}% 法术伤害。",
                $"Counterplay momentum: +{CounterplayPayoffPolicy.TacticalOpeningAttackBonus} attack and +{CounterplayPayoffPolicy.TacticalOpeningWeaponDamageBonus} weapon damage, +{CounterplayPayoffPolicy.TacticalOpeningSpellDamageBonusPercent}% spell damage.",
                StackingType.Replace,
                comps: new BlueprintComponent[]
                {
                    CreateStatBonus("$TacticalOpeningAb", StatType.AdditionalAttackBonus, CounterplayPayoffPolicy.TacticalOpeningAttackBonus, ModifierDescriptor.UntypedStackable),
                    CreateStatBonus("$TacticalOpeningDmg", StatType.AdditionalDamage, CounterplayPayoffPolicy.TacticalOpeningWeaponDamageBonus, ModifierDescriptor.UntypedStackable)
                });
            BuffTacticalOpening.m_Flags = 0;

            BuffSpellOpening = CreateBuff("WEE_Buff_SpellOpening",
                "施法破口", "Spell Opening",
                $"骗出反制后的施法空档：+{CounterplayPayoffPolicy.SpellOpeningAttackBonus} 攻击，+{CounterplayPayoffPolicy.SpellOpeningSpellDamageBonusPercent}% 法术伤害。",
                $"Baited counter opening: +{CounterplayPayoffPolicy.SpellOpeningAttackBonus} attack and +{CounterplayPayoffPolicy.SpellOpeningSpellDamageBonusPercent}% spell damage.",
                StackingType.Replace,
                comps: new BlueprintComponent[]
                {
                    CreateStatBonus("$SpellOpeningAb", StatType.AdditionalAttackBonus, CounterplayPayoffPolicy.SpellOpeningAttackBonus, ModifierDescriptor.UntypedStackable)
                });
            BuffSpellOpening.m_Flags = 0;

            BuffCounterplayExposed = CreateBuff("WEE_Buff_CounterplayExposed",
                "反制破防", "Counterplay Exposed",
                $"机制遭破解而暴露弱点：AC {CounterplayPayoffPolicy.CounterplayExposedAcPenalty}，承受玩家伤害 +{CounterplayPayoffPolicy.CounterplayExposedIncomingDamageBonusPercent}%。",
                $"Exposed by counterplay: {CounterplayPayoffPolicy.CounterplayExposedAcPenalty} AC and +{CounterplayPayoffPolicy.CounterplayExposedIncomingDamageBonusPercent}% damage taken from the party.",
                StackingType.Replace,
                comps: new BlueprintComponent[]
                {
                    CreateStatBonus("$CounterplayExposedAc", StatType.AC, CounterplayPayoffPolicy.CounterplayExposedAcPenalty, ModifierDescriptor.Penalty)
                });
            BuffCounterplayExposed.m_Flags = 0;

            BuffFormationSynergy = CreateBuff("WEE_Buff_FormationSynergy",
                "精英阵型协同", "Squad Formation Synergy",
                $"精英小队阵型协同：攻击检定 +{SquadFormationPolicy.FormationSynergyAttackBonus}、天生护甲 AC +{SquadFormationPolicy.FormationSynergyNaturalArmorBonus}（不增加豁免/法抗/接触 AC）。击杀阵眼即可破阵！",
                $"Elite squad synergy: +{SquadFormationPolicy.FormationSynergyAttackBonus} attack and +{SquadFormationPolicy.FormationSynergyNaturalArmorBonus} Natural Armor AC (no Save/SR/Touch AC bonus). Slay the anchor to break formation!",
                StackingType.Replace,
                comps: new BlueprintComponent[]
                {
                    CreateStatBonus("$FormationSynergyAb", StatType.AdditionalAttackBonus, SquadFormationPolicy.FormationSynergyAttackBonus, ModifierDescriptor.UntypedStackable),
                    CreateStatBonus("$FormationSynergyAc", StatType.AC, SquadFormationPolicy.FormationSynergyNaturalArmorBonus, ModifierDescriptor.NaturalArmor)
                });
            BuffFormationSynergy.m_Flags = 0;

            // --- M3 Turn-Based Counterplay Prep Buff ---
            BuffTbTelegraphPrep = CreateBuff("WEE_Buff_TbTelegraphPrep",
                "蓄力预警（下回合生效）", "Telegraph Prep (Next Turn)",
                "目标正在回合制蓄力预警，将在其下回合开始时生效。本回合内控制打断、击退出圈、元素反制或护卫可破解并触发反制破口。",
                "Charging a turn-based telegraph that resolves at the start of this unit's next turn. Interrupt with control, push out, hit elemental counters, or guard the marked ally this round to break it and earn a Counterplay Payoff.",
                StackingType.Replace);
            BuffTbTelegraphPrep.m_Flags = 0;

            RegisterRoleVisualBuff(EliteRoleVisualId.Bulwark, "WEE_Buff_RoleCue_Bulwark", "精英职阶光环：铁壁", "Role Cue: Bulwark");
            RegisterRoleVisualBuff(EliteRoleVisualId.Arcane, "WEE_Buff_RoleCue_Arcane", "精英职阶光环：奥术", "Role Cue: Arcane");
            RegisterRoleVisualBuff(EliteRoleVisualId.Divine, "WEE_Buff_RoleCue_Divine", "精英职阶光环：神术", "Role Cue: Divine");
            RegisterRoleVisualBuff(EliteRoleVisualId.Assassin, "WEE_Buff_RoleCue_Assassin", "精英职阶光环：刺客", "Role Cue: Assassin");
            RegisterRoleVisualBuff(EliteRoleVisualId.Sniper, "WEE_Buff_RoleCue_Sniper", "精英职阶光环：狙击", "Role Cue: Sniper");
            RegisterRoleVisualBuff(EliteRoleVisualId.Commander, "WEE_Buff_RoleCue_Commander", "精英职阶光环：统帅", "Role Cue: Commander");

            foreach (var def in BossCatalog.Encounters.Values)
            {
                string cn = "", en = "";
                foreach (var phase in def.Phases)
                {
                    if (def.PartnerBossId != BossId.None)
                    {
                        cn += $"搭档生命降至 {phase.ThresholdPercent}% 或阵亡时触发「{phase.BarkCn}」。";
                        en += $"When the partner falls to {phase.ThresholdPercent}% HP or dies, {phase.BarkEn}. ";
                    }
                    else
                    {
                        cn += $"{phase.ThresholdPercent}% 生命时触发「{phase.BarkCn}」。";
                        en += $"At {phase.ThresholdPercent}% HP, {phase.BarkEn}. ";
                    }
                    if (phase.TelegraphRadiusMeters > 0)
                    {
                        cn += $"即时战斗中有 {phase.TelegraphDelaySeconds:F1} 秒离开 {phase.TelegraphRadiusMeters:0.#} 米预警区。";
                        en += $"In RTwP, leave the {phase.TelegraphRadiusMeters:0.#} m area within {phase.TelegraphDelaySeconds:F1}s. ";
                    }
                    if (phase.ShieldDurationSeconds > 0)
                    {
                        cn += $"若开启阶段护盾，天生护甲 +4，持续 {phase.ShieldDurationSeconds:0} 秒。";
                        en += $"With phase shields enabled, +4 natural armor for {phase.ShieldDurationSeconds:0}s. ";
                    }
                    if (phase.BonusTactic is Tactic tactic)
                    {
                        cn += $"战术包达到解锁条件后，可追加{BonusName(tactic, true)}。";
                        en += $"Eligible tactical packs unlock {BonusName(tactic, false)}. ";
                    }
                    cn += "\n";
                    en += "\n";
                }
                var briefing = CreateBuff("WEE_Encounter_" + def.BossId,
                    "首领战 · " + def.DisplayNameCn, "Encounter · " + def.DisplayNameEn, cn.TrimEnd(), en.TrimEnd(), StackingType.Replace);
                briefing.m_Icon = GetBossIcon(def.Phases[0].EffectKind) ?? briefing.m_Icon;
                s_BossBriefings[def.BossId] = briefing;
            }
            RefreshLocalizedStrings();
            s_Created = true;
        }

        private static string BonusName(Tactic tactic, bool zh) => tactic switch
        {
            Tactic.DivineSearingLight => zh ? "炽热光辉" : "Searing Light",
            Tactic.ArcaneHoldPerson => zh ? "定身他人" : "Hold Person",
            Tactic.ArcaneFear => zh ? "恐惧术" : "Fear",
            Tactic.DivineCommandGreater => zh ? "高等命令术（倒）" : "Command, Greater — Fall",
            Tactic.ArcaneIcyPrison => zh ? "冰封之牢" : "Icy Prison",
            Tactic.ArcaneHoldMonsterMass => zh ? "群体定身怪物" : "Hold Monster, Mass",
            Tactic.ArcaneChainLightning => zh ? "链状闪电" : "Chain Lightning",
            Tactic.ArcaneFireball => zh ? "火球术" : "Fireball",
            _ => tactic.ToString()
        };

        private static UnityEngine.Sprite GetBossIcon(BossActionEffectKind kind)
        {
            string guid = kind switch
            {
                BossActionEffectKind.FrostTideTelegraph => VanillaGuids.SpellSnowball,
                BossActionEffectKind.Swarm => VanillaGuids.SpellUnholyBlight,
                BossActionEffectKind.FallenOathSurge => VanillaGuids.AbilityVitalStrikeStandard,
                BossActionEffectKind.AbyssalDespairSurge or BossActionEffectKind.Mirage => VanillaGuids.SpellMirrorImage,
                BossActionEffectKind.ArcaneCoreChargeShield or BossActionEffectKind.Storm => VanillaGuids.SpellChainLightning,
                BossActionEffectKind.ShadowHuntPounce => VanillaGuids.SpellSenseVitals,
                BossActionEffectKind.WarCry => VanillaGuids.SpellHaste,
                BossActionEffectKind.Labyrinth or BossActionEffectKind.Mischief => VanillaGuids.SpellCommandGreaterFall,
                BossActionEffectKind.Hellfire => VanillaGuids.SpellFireball,
                BossActionEffectKind.ShadowBreath => VanillaGuids.SpellFear,
                BossActionEffectKind.RuneSeal => VanillaGuids.SpellDispelMagicGreater,
                BossActionEffectKind.Rift => VanillaGuids.SpellShout,
                BossActionEffectKind.DevourMawTelegraph => VanillaGuids.SpellBoneshatter,
                _ => VanillaGuids.SpellHarmCast
            };
            return ResourcesLibrary.TryGetBlueprint<BlueprintAbility>(guid)?.Icon;
        }

        public static BlueprintFeature GetRaceTraitFeature(RaceTraitId id)
        {
            return s_RaceTraits.TryGetValue(id, out var f) ? f : null;
        }

        public static BlueprintBuff GetBossBriefing(BossId id) => s_BossBriefings.TryGetValue(id, out var buff) ? buff : null;

        public static BlueprintFeature GetAffixFeature(UniversalAffixId id)
        {
            return s_UniversalAffixes.TryGetValue(id, out var f) ? f : null;
        }

        public static BlueprintBuff GetAdaptiveBuff(DamageEnergyType energyType)
        {
            return s_AdaptiveBuffs.TryGetValue(energyType, out var b) ? b : null;
        }

        public static BlueprintBuff GetRoleVisualBuff(EliteRoleVisualId roleVisual)
        {
            return s_RoleVisualBuffs.TryGetValue(roleVisual, out var b) ? b : null;
        }

        public static IEnumerable<BlueprintBuff> AllAdaptiveBuffs => s_AdaptiveBuffs.Values;

        public static void RefreshLocalizedStrings()
        {
            var pack = LocalizationManager.CurrentPack;
            if (pack == null)
                return;

            bool zh = Main.Settings == null || Main.Settings.UseChineseUi;
            for (int i = 0; i < s_LocalizedEntries.Count; i++)
            {
                var entry = s_LocalizedEntries[i];
                pack.PutString(entry.Key, zh ? entry.Cn : entry.En);
            }
        }

        private static void RegisterRaceTrait(RaceTraitId id, string name, string cnTitle, string enTitle, string cnDesc, string enDesc)
        {
            s_RaceTraits[id] = CreateFeature(name, cnTitle, enTitle, cnDesc, enDesc);
        }

        private static void RegisterAffix(UniversalAffixId id, string name, string cnTitle, string enTitle, string cnDesc, string enDesc)
        {
            s_UniversalAffixes[id] = CreateFeature(name, cnTitle, enTitle, cnDesc, enDesc);
        }

        private static void RegisterAdaptiveEnergyBuff(DamageEnergyType energyType, string cnTitle, string enTitle)
        {
            string name = "WEE_Buff_Adaptive_" + energyType;
            var res = new AddDamageResistanceEnergy
            {
                name = "$Resist$" + name,
                Type = energyType,
                Value = new ContextValue
                {
                    ValueType = ContextValueType.Simple,
                    Value = 20
                }
            };
            s_AdaptiveBuffs[energyType] = CreateBuff(name, cnTitle, enTitle,
                "对应元素抗性 20，持续 15 秒。3 秒后可改用其他元素触发不同抗性。",
                $"Currently adapted to {energyType} (Resist 20, 3s switch ICD).",
                StackingType.Replace,
                comps: new BlueprintComponent[] { res });
        }

        private static void RegisterRoleVisualBuff(EliteRoleVisualId roleVisual, string name, string cnTitle, string enTitle)
        {
            var buff = CreateBuff(
                name,
                cnTitle,
                enTitle,
                "精英职阶视觉锚点（无属性加成）。",
                "Elite role visual cue (no stat bonus).",
                StackingType.Replace);
            buff.m_Flags = BlueprintBuff.Flags.HiddenInUi;
            s_RoleVisualBuffs[roleVisual] = buff;
        }

        private static BlueprintFeature CreateFeature(string name, string cnTitle, string enTitle, string cnDesc, string enDesc)
        {
            var feature = new BlueprintFeature
            {
                name = name,
                AssetGuid = BlueprintRegistry.MakeDeterministicGuid(name),
                HideInUI = false,
                HideInCharacterSheetAndLevelUp = false,
                Ranks = 1,
                IsClassFeature = true,
                m_Icon = GetIcon(name),
                m_DisplayName = MakeString(name + ".Name", cnTitle, enTitle),
                m_Description = MakeString(name + ".Desc", cnDesc, enDesc),
                ComponentsArray = Array.Empty<BlueprintComponent>()
            };
            feature.OnEnable();
            BlueprintRegistry.RegisterBlueprint(feature);
            return feature;
        }

        private static BlueprintBuff CreateBuff(
            string name,
            string cnTitle,
            string enTitle,
            string cnDesc,
            string enDesc,
            StackingType stacking,
            int ranks = 1,
            bool addStaggered = false,
            BlueprintComponent[] comps = null)
        {
            var componentList = new List<BlueprintComponent>
            {
                new RemoveWhenCombatEnded { name = "$RemoveAfterCombat" }
            };
            if (addStaggered)
            {
                componentList.Add(new AddCondition
                {
                    name = "$Staggered$" + name,
                    Condition = UnitCondition.Staggered
                });
            }
            if (comps != null)
            {
                componentList.AddRange(comps);
            }

            string fxSource = name switch
            {
                "WEE_Buff_WarCry" or "WEE_Buff_FormationSynergy" => VanillaGuids.BuffBless,
                "WEE_Buff_BossPhaseShield" or "WEE_Buff_FortifiedBarrier" => VanillaGuids.BuffHeroism,
                "WEE_Buff_AbyssalSurge" or "WEE_Buff_AbyssalDespair" or "WEE_Buff_ShadowPursuit" => VanillaGuids.BuffHaste,
                "WEE_Buff_FallenOath" => VanillaGuids.BuffRage,
                "WEE_Buff_TacticalOpening" or "WEE_Buff_RoleCue_Divine" => VanillaGuids.BuffInspireCourageEffect,
                "WEE_Buff_SpellOpening" or "WEE_Buff_RoleCue_Arcane" => VanillaGuids.BuffForesight,
                "WEE_Buff_CounterplayExposed" or "WEE_Buff_QuasitGigglingShrink" or "WEE_Buff_QuasitBoastExposed" or "WEE_Buff_ShadowMantleDisrupted" or "WEE_Buff_XanthirSwarmDispersed" => VanillaGuids.BuffFaerieFire,
                "WEE_Buff_RoleCue_Bulwark" => VanillaGuids.BuffStoneskin,
                "WEE_Buff_RoleCue_Assassin" => VanillaGuids.BuffVampiricShadowShield,
                "WEE_Buff_RoleCue_Sniper" or "WEE_Buff_TbTelegraphPrep" => VanillaGuids.BuffStudyTarget,
                "WEE_Buff_RoleCue_Commander" => VanillaGuids.BuffSmiteEvil,
                _ => null
            };
            var fx = fxSource == null ? null : ResourcesLibrary.TryGetBlueprint<BlueprintBuff>(fxSource)?.FxOnStart;
            var buff = new BlueprintBuff
            {
                name = name,
                AssetGuid = BlueprintRegistry.MakeDeterministicGuid(name),
                IsClassFeature = true,
                Stacking = stacking,
                Ranks = ranks,
                FxOnStart = fx ?? new PrefabLink(),
                FxOnRemove = new PrefabLink(),
                m_Icon = GetIcon(name),
                m_DisplayName = MakeString(name + ".Name", cnTitle, enTitle),
                m_Description = MakeString(name + ".Desc", cnDesc, enDesc),
                ComponentsArray = componentList.ToArray()
            };
            buff.OnEnable();
            BlueprintRegistry.RegisterBlueprint(buff);
            return buff;
        }

        private static UnityEngine.Sprite GetIcon(string name)
        {
            string buffIconGuid = name switch
            {
                "WEE_Buff_TacticalOpening" => VanillaGuids.BuffInspireCourageEffect,
                "WEE_Buff_SpellOpening" => VanillaGuids.BuffForesight,
                "WEE_Buff_CounterplayExposed" => VanillaGuids.BuffFaerieFire,
                "WEE_Buff_FormationSynergy" => VanillaGuids.BuffBless,
                _ => null
            };
            if (buffIconGuid != null)
            {
                var buffIcon = ResourcesLibrary.TryGetBlueprint<BlueprintBuff>(buffIconGuid)?.Icon;
                if (buffIcon != null)
                    return buffIcon;
            }

            string guid = name switch
            {
                "WEE_Affix_DeathEmbers" or "WEE_Buff_DeathEmbersMark" or "WEE_Buff_Adaptive_Fire" => VanillaGuids.SpellFireball,
                "WEE_Trait_GraveChill" or "WEE_Buff_Adaptive_Cold" => VanillaGuids.SpellSnowball,
                "WEE_Trait_OverloadCircuit" or "WEE_Buff_OverloadedCircuit" or "WEE_Buff_Adaptive_Electricity" => VanillaGuids.SpellLightningBolt,
                "WEE_Trait_RunicResonance" or "WEE_Affix_SpellCounter" or "WEE_Buff_SpellCounterReady" => VanillaGuids.SpellMagicMissile,
                "WEE_Affix_SpellbreakerFocus" or "WEE_Buff_PhaseBreakerExposed" or "WEE_Buff_CounterplayExposed" => VanillaGuids.SpellDispelMagicGreater,
                "WEE_Buff_SpellOpening" or "WEE_Buff_TbTelegraphPrep" => VanillaGuids.SpellTrueStrike,
                "WEE_Buff_ShadowPursuit" or "WEE_Buff_ShadowMantleDisrupted" => VanillaGuids.SpellSenseVitals,
                "WEE_Buff_QuasitGigglingShrink" or "WEE_Buff_QuasitBoastExposed" => VanillaGuids.SpellCommandGreaterFall,
                "WEE_Buff_XanthirSwarmDispersed" => VanillaGuids.SpellUnholyBlight,
                "WEE_Affix_AbyssalPainLink" or "WEE_Buff_PainLink" => VanillaGuids.SpellHarmCast,
                "WEE_Trait_AbyssalBloodlust" or "WEE_Buff_AbyssalSurge" or "WEE_Trait_FanaticSacrifice" => VanillaGuids.SpellFear,
                "WEE_Affix_AdaptiveCarapace" or "WEE_Trait_ApexTrample" => VanillaGuids.SpellChainLightning,
                "WEE_Buff_StaggeredBrief" => VanillaGuids.SpellHoldPerson,
                "WEE_Affix_BloodRage" or "WEE_Buff_BloodRage" or "WEE_Affix_WarCry" or "WEE_Buff_WarCry" or "WEE_Buff_TacticalOpening" or "WEE_Buff_FormationSynergy" => VanillaGuids.AbilityVitalStrikeStandard,
                _ => VanillaGuids.SpellHealCast
            };
            return ResourcesLibrary.TryGetBlueprint<BlueprintAbility>(guid)?.Icon;
        }

        private static AddStatBonus CreateStatBonus(string compName, StatType stat, int value, ModifierDescriptor desc)
        {
            return new AddStatBonus
            {
                name = compName,
                Stat = stat,
                Value = value,
                Descriptor = desc
            };
        }

        private static LocalizedString MakeString(string key, string cnText, string enText)
        {
            s_LocalizedEntries.Add((key, cnText, enText));
            if (LocalizationManager.CurrentPack != null)
            {
                bool zh = Main.Settings == null || Main.Settings.UseChineseUi;
                LocalizationManager.CurrentPack.PutString(key, zh ? cnText : enText);
            }
            return new LocalizedString { Key = key };
        }
    }
}
