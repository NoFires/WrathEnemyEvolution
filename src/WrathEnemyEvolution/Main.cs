using System;
using System.Globalization;
using System.Linq;
using System.Text;
using HarmonyLib;
using Kingmaker;
using Kingmaker.PubSubSystem;
using UnityEngine;
using UnityModManagerNet;
using WrathEnemyEvolution.AI;
using WrathEnemyEvolution.Blueprints;
using WrathEnemyEvolution.Core;
using WrathEnemyEvolution.Feedback;
using WrathEnemyEvolution.Mechanics;
using WrathEnemyEvolution.Perception;

namespace WrathEnemyEvolution
{
    public static class Main
    {
        private static Harmony s_Harmony;
        private static CombatObservers s_Observers;
        private static LazyUnitInjectorPatch s_TacticalActions;
        private static ElitePromotionController s_ElitePromotionController;
        private static EliteAffixRuntime s_EliteAffixRuntime;
        private static BossPhaseController s_BossPhaseController;
        private static AntiCheeseComponents s_AntiCheeseComponents;
        private static CounterplayPayoffRuntime s_CounterplayPayoffRuntime;
        private static readonly CombatClock s_CombatClock = new CombatClock();
        internal static float CombatSeconds => Game.Instance?.Player == null ? 0f
            : s_CombatClock.Elapsed(Game.Instance.Player.GameTime.TotalSeconds);

        public static UnityModManager.ModEntry ModEntry { get; private set; }
        public static Settings Settings { get; private set; }
        public static bool IsEnabled => ModEntry?.Active == true && Settings?.Enabled == true;

        private static readonly Type[] s_PatchTypes =
        {
            typeof(BlueprintRegistry.BlueprintsCacheInitPatch),
            typeof(LazyUnitInjectorPatch),
            typeof(LazyUnitInjectorPatch.TacticalUsagePatch),
            typeof(BossPhaseController.PhaseDeathBreakerPatch),
            typeof(NativeScoreAugmentPatch),
            typeof(TickBrainEnemyPatch),
            typeof(TempBuffSuppressionService.BeforeSavePatch),
            typeof(TempBuffSuppressionService.RuleDispelMagicSuppressPatch)
        };

        public static bool Load(UnityModManager.ModEntry modEntry)
        {
            ModEntry = modEntry;
            Settings = Settings.Load(modEntry);

            modEntry.OnUpdate = OnUpdate;
            modEntry.OnToggle = OnToggle;
            modEntry.OnGUI = OnGUI;
            modEntry.OnFixedGUI = CombatHudOverlay.OnFixedGUI;
            modEntry.OnSaveGUI = OnSaveGUI;
            modEntry.OnUnload = OnUnload;

            s_Harmony = new Harmony(modEntry.Info.Id);
            PatchAllIsolated();

            s_Observers = new CombatObservers();
            s_TacticalActions = new LazyUnitInjectorPatch();
            s_ElitePromotionController = new ElitePromotionController();
            s_EliteAffixRuntime = new EliteAffixRuntime();
            s_BossPhaseController = new BossPhaseController();
            s_AntiCheeseComponents = new AntiCheeseComponents();
            s_CounterplayPayoffRuntime = new CounterplayPayoffRuntime();

            EventBus.Subscribe(s_Observers);
            EventBus.Subscribe(s_TacticalActions);
            EventBus.Subscribe(s_ElitePromotionController);
            EventBus.Subscribe(s_EliteAffixRuntime);
            EventBus.Subscribe(s_BossPhaseController);
            EventBus.Subscribe(s_AntiCheeseComponents);
            EventBus.Subscribe(s_CounterplayPayoffRuntime);

            Log($"WrathEnemyEvolution {modEntry.Info.Version} loaded.");
            return true;
        }

        private static void PatchAllIsolated()
        {
            foreach (var patchType in s_PatchTypes)
            {
                try
                {
                    s_Harmony.CreateClassProcessor(patchType).Patch();
                    PerfDiagnostics.SetPatchStatus(patchType.Name, "OK");
                }
                catch (Exception ex)
                {
                    PerfDiagnostics.SetPatchStatus(patchType.Name, "FAILED: " + ex.Message);
                    LogError($"Patch {patchType.Name} failed and was skipped", ex);
                }
            }
        }

        private static bool OnToggle(UnityModManager.ModEntry modEntry, bool enabled)
        {
            if (!enabled)
                ResetCombat();
            return true;
        }

        internal static void ResetCombat(bool keepJournal = false)
        {
            if (keepJournal && IsEnabled && Settings.EnableCombatLog)
            {
                int done = LazyUnitInjectorPatch.SuccessfulOrders;
                int interrupted = LazyUnitInjectorPatch.InterruptedOrders;
                int failed = LazyUnitInjectorPatch.FailedOrders;
                if (done + interrupted + failed > 0)
                    CombatFeedback.Journal.Add(CombatSeconds,
                        $"[战术指令] 完成 {done} · 中断 {interrupted} · 失败 {failed}",
                        $"[Tactical orders] Completed {done} · Interrupted {interrupted} · Failed {failed}");
            }
            LazyUnitInjectorPatch.ResetCombat();
            TempBuffSuppressionService.ReleaseAll();
            MentalResilienceRuntime.Clear();
            BossPhaseController.ResetCombatState();
            EliteAffixRuntime.ResetCombatState();
            ElitePromotionController.ResetCombatState();
            CounterplayPayoffRuntime.ResetCombatState();
            CombatHudOverlay.Reset();
            CombatObservers.ResetTactics();
            CombatFeedback.Reset(keepJournal);
            s_CombatClock.Reset();
            s_FieldPage = 0;
        }

        private static void OnUpdate(UnityModManager.ModEntry modEntry, float delta)
        {
            if (!IsEnabled)
                return;

            RtwpEnemyDirector.BeginFrame();

            if (Game.Instance?.Player != null)
            {
                PartyPowerSampler.RefreshIfNeeded();
                s_TacticalActions.ApplyFactionChanges(s_BossPhaseController);
                TempBuffSuppressionService.Tick();
                EliteAffixRuntime.Tick();
                BossPhaseController.Tick();
                CounterplayPayoffRuntime.Tick();
            }
        }

        private static void OnSaveGUI(UnityModManager.ModEntry modEntry)
        {
            Settings?.Save(modEntry);
        }

        private static bool OnUnload(UnityModManager.ModEntry modEntry)
        {
            try
            {
                modEntry.OnFixedGUI = null;
                ResetCombat();
                CombatHudOverlay.DisposeResources();
                if (s_TacticalActions != null)
                {
                    EventBus.Unsubscribe(s_TacticalActions);
                    s_TacticalActions = null;
                }
                if (s_Observers != null)
                {
                    EventBus.Unsubscribe(s_Observers);
                    s_Observers = null;
                }
                if (s_ElitePromotionController != null)
                {
                    EventBus.Unsubscribe(s_ElitePromotionController);
                    s_ElitePromotionController = null;
                }
                if (s_EliteAffixRuntime != null)
                {
                    EventBus.Unsubscribe(s_EliteAffixRuntime);
                    s_EliteAffixRuntime = null;
                }
                if (s_BossPhaseController != null)
                {
                    EventBus.Unsubscribe(s_BossPhaseController);
                    s_BossPhaseController = null;
                }
                if (s_AntiCheeseComponents != null)
                {
                    EventBus.Unsubscribe(s_AntiCheeseComponents);
                    s_AntiCheeseComponents = null;
                }
                if (s_CounterplayPayoffRuntime != null)
                {
                    EventBus.Unsubscribe(s_CounterplayPayoffRuntime);
                    s_CounterplayPayoffRuntime = null;
                }
                s_Harmony?.UnpatchAll(modEntry.Info.Id);
                s_Harmony = null;
            }
            catch (Exception ex)
            {
                LogError("Error during unload", ex);
            }
            return true;
        }

        private static int s_Page;
        private static int s_FieldPage;
        private static int s_ReportTab;

        private static void OnGUI(UnityModManager.ModEntry modEntry)
        {
            var s = Settings;
            if (s == null)
                return;
            bool zh = s.UseChineseUi;
            string Tr(string cn, string en) => Localization.Tr(zh, cn, en);
            bool Toggle(bool value, string cn, string en) => GUILayout.Toggle(value, " " + Tr(cn, en));
            int Slider(string name, int value, int min, int max, string suffix = "")
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label($"{name}   {value}{suffix}", GUILayout.Width(290f));
                int result = Mathf.RoundToInt(GUILayout.HorizontalSlider(value, min, max, GUILayout.Width(220f)));
                GUILayout.EndHorizontal();
                return result;
            }

            GUILayout.BeginVertical("box");
            GUILayout.BeginHorizontal();
            bool enabled = Toggle(s.Enabled, "启用敌军进化", "Enable WrathEnemyEvolution");
            if (enabled != s.Enabled)
            {
                s.Enabled = enabled;
                if (!enabled)
                    ResetCombat();
            }
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(zh ? "English" : "中文", GUILayout.Width(80f)))
            {
                s.UseChineseUi = !zh;
                EliteAffixBlueprints.RefreshLocalizedStrings();
            }
            GUILayout.EndHorizontal();

            s_Page = GUILayout.Toolbar(s_Page, zh
                ? new[] { "强度与保护", "技能与精英", "首领战", "即时与回合", "战场情报", "反馈与诊断" }
                : new[] { "Difficulty", "Abilities & elites", "Bosses", "RTwP & TB", "Battle", "Diagnostics" });
            GUILayout.Space(6f);

            switch (s_Page)
            {
                case 0:
                    GUILayout.Label(Tr("手动选档 · 所有档位的常规豁免、法抗和接触 AC 加值均为 0",
                        "Manual selection · No passive save, spell resistance or touch AC bonuses"));
                    s.SelectedTier = (DifficultyPresetTier)GUILayout.Toolbar((int)s.SelectedTier, zh
                        ? new[] { "仅机制（默认）", "轻量强化", "高配多 Mod", "自定义" }
                        : new[] { "Mechanics only", "Light", "High power", "Custom" });
                    if (s.SelectedTier == DifficultyPresetTier.Custom)
                    {
                        s.CustomHpPercentBonus = Slider(Tr("精英与首领生命", "Elite & boss HP"), s.CustomHpPercentBonus, 0, 200, "%");
                        s.CustomAbBonus = Slider(Tr("攻击加值", "Attack bonus"), s.CustomAbBonus, 0, 10);
                        s.CustomAcBonus = Slider(Tr("天生护甲", "Natural armor"), s.CustomAcBonus, 0, 10);
                        s.CustomClBonus = Slider(Tr("新增法术施法者等级", "Added spell CL"), s.CustomClBonus, 0, 5);
                        s.CustomDcBonus = Slider(Tr("新增法术难度等级", "Added spell DC"), s.CustomDcBonus, 0, 5);
                        s.CustomEnableMentalResilience = Toggle(s.CustomEnableMentalResilience,
                            "CR 12 以上精英与首领获得一层心智韧性", "One mental resilience charge for CR 12+ elites and bosses");
                    }
                    else
                    {
                        var elite = DifficultyScalingPolicy.Resolve(s.SelectedTier, 12, true, false);
                        var boss = DifficultyScalingPolicy.Resolve(s.SelectedTier, 12, false, true);
                        GUILayout.Label(Tr(
                            $"以 CR 12 为例，精英生命 +{elite.HpPercentBonus}%，首领生命 +{boss.HpPercentBonus}%，攻击 +{elite.AbBonus}，天生护甲 +{elite.AcBonus}。",
                            $"At CR 12, elite HP +{elite.HpPercentBonus}%, boss HP +{boss.HpPercentBonus}%, attack +{elite.AbBonus}, natural armor +{elite.AcBonus}."));
                        if (elite.EnableMentalResilience)
                            GUILayout.Label(Tr("心智韧性仅吸收一次硬控或即死，代价为生命损失和踉跄。", "Mental resilience trades one control or death effect for damage and stagger."));
                    }

                    GUILayout.Space(6f);
                    int level = Slider(Tr("战术解锁等级", "Unlock level"), s.UnlockLevelThreshold, 1, 10);
                    bool ignore = Toggle(s.IgnorePrologueGate, "允许序章与 1–2 级提前解锁（仍受等级门槛限制）",
                        "Allow early unlock in the prologue and at levels 1–2 (level threshold still applies)");
                    bool protect = Toggle(s.EnableSmallPartyProtection, "少于 4 人时限制切后，关闭动态晋升、超魔和擦伤",
                        "Under four members, limit dives and disable promotions, metamagic and grazes");
                    if (level != s.UnlockLevelThreshold || ignore != s.IgnorePrologueGate || protect != s.EnableSmallPartyProtection)
                    {
                        s.UnlockLevelThreshold = level;
                        s.IgnorePrologueGate = ignore;
                        s.EnableSmallPartyProtection = protect;
                        PartyPowerSampler.RefreshIfNeeded(true);
                    }
                    break;
                case 1:
                    s.EnableT2ActionPacks = Toggle(s.EnableT2ActionPacks, "参战敌人获得六职能战术动作", "Tactical actions for six enemy roles");
                    if (!s.EnableT2ActionPacks && LazyUnitInjectorPatch.ActiveCount > 0)
                        LazyUnitInjectorPatch.DetachAll();
                    s.EnableTacticalMetamagic = Toggle(s.EnableTacticalMetamagic, "10 级起解锁高阶敌人的迅捷、强效与高配档极效施法",
                        "Unlock quickened and empowered spells at level 10, maximize in high power");
                    s.EnableEliteSystem = Toggle(s.EnableEliteSystem, "精英晋升 · 每名至多一个种族特质和一个通用词条",
                        "Elite promotions · up to one racial trait and one tactical affix");
                    s.EnableIconicEliteTuning = Toggle(s.EnableIconicEliteTuning, "为指定遭遇优先配装专属词条", "Curated affixes in selected encounters");
                    bool payoffs = Toggle(s.EnableCounterplayPayoffs, "反制正向收益 · 破防、打断与破阵触发短时战术破口",
                        "Counterplay payoffs · interrupts, breaks and formation shatters grant short tactical openings");
                    if (s.EnableCounterplayPayoffs && !payoffs)
                        CounterplayPayoffRuntime.ResetCombatState();
                    s.EnableCounterplayPayoffs = payoffs;
                    bool formations = Toggle(s.EnableEliteFormations, "精英小队阵型 · 双精英协同与击杀阵眼破阵奖励",
                        "Elite squad formations · dual-elite synergy and anchor-kill formation break rewards");
                    if (s.EnableEliteFormations && !formations)
                        EliteAffixRuntime.ClearFormations();
                    s.EnableEliteFormations = formations;
                    s.DynamicPromotionChancePercent = Slider(Tr("中型遭遇晋升概率", "Medium encounter chance"), s.DynamicPromotionChancePercent, 0, 100, "%");
                    bool suppress = Toggle(s.EnableTempBuffSuppression, "非首领驱散改为临时压制，15 秒或离战后恢复",
                        "Non-boss dispels suppress eligible buffs for 15s or until combat ends");
                    if (s.EnableTempBuffSuppression && !suppress)
                        TempBuffSuppressionService.ReleaseAll();
                    s.EnableTempBuffSuppression = suppress;
                    GUILayout.Label(Tr("关闭临时压制后，原版驱散会正常移除增益。", "With suppression off, normal dispels remove buffs."));
                    break;
                case 2:
                    s.EnableBossPhaseSystem = Toggle(s.EnableBossPhaseSystem,
                        "开启重点首领的专属阶段机制、反制破口、联动与走位预警",
                        "Boss signature phases, counterplay openings, linked encounters and ground warnings");
                    s.EnablePrologueWaterElementalTrial = Toggle(s.EnablePrologueWaterElementalTrial, "护盾迷宫水元素试炼 · 火焰破甲并打断潮汐",
                        "Shield Maze trial · fire melts armor and interrupts the tide");
                    s.EnableStoryBossPhases = Toggle(s.EnableStoryBossPhases, "扩展剧情首领（默认关闭）· 赞提尔、赫普扎米拉、巴风特、德斯卡里、阿瑞露",
                        "Optional story phases · Xanthir, Hepzamirah, Baphomet, Deskari and Areelu");
                    s.EnablePhaseShields = Toggle(s.EnablePhaseShields, "部分首领转阶段时获得短时护盾", "Short phase shields in selected fights");
                    s.EnableBossGuards = Toggle(s.EnableBossGuards, "凋零巨口和梅菲斯特的预警结束后召来两只地狱犬，持续 3 轮",
                        "Blightmaw and Mephistopheles call two hellhounds for three rounds after a warning");
                    s.EnableBossDamageOnMiss = Toggle(s.EnableBossDamageOnMiss, "15 级起，部分高 CR 首领未命中时造成轻微擦伤",
                        "Selected high-CR bosses can graze on a miss from party level 15");
                    s.EnableBossElementalPenetration = Toggle(s.EnableBossElementalPenetration, "指定首领的单项招牌元素可穿透免疫和抗性",
                        "Signature element bypasses immunity and resistance on selected bosses");
                    GUILayout.Label(Tr("即死处理 · 剧情敏感首领及眷泽城双人战保留原版死亡流程", "Instant death · story-sensitive and Drezen duo deaths remain vanilla"));
                    s.BossDeathProtectionMode = (BossDeathProtectionMode)GUILayout.Toolbar((int)s.BossDeathProtectionMode, zh
                        ? new[] { "命匣破阶 · 最终阶段可斩杀", "允许直接秒杀" }
                        : new[] { "Break a phase until final phase", "Vanilla instant death" });
                    break;
                case 3:
                    s.EnableT3AiTargeting = Toggle(s.EnableT3AiTargeting, "实战学习与防抖索敌", "Combat learning and target persistence");
                    s.EnableSmartScoring = Toggle(s.EnableSmartScoring, "智能施法 · 弱项、治疗和范围评分", "Smart spell scoring, healing and area targeting");
                    s.EnableSquadBlackboard = Toggle(s.EnableSquadBlackboard, "小队共享情报、破法和集火协同", "Squad knowledge, dispels and focus fire");
                    s.EnableCasterTacticalFlee = Toggle(s.EnableCasterTacticalFlee, "远程与施法者安全撤离", "Safe retreat for ranged units and casters");
                    bool tbCounterplay = Toggle(s.EnableTurnBasedCounterplay,
                        "回合制等效反制 · 首领预警、暗影狩猎与精英地面圈改为下回合/下轮结算",
                        "Turn-based equivalent counterplay · boss telegraphs, Shadow Hunt and elite ground circles resolve next turn/round");
                    if (s.EnableTurnBasedCounterplay && !tbCounterplay)
                    {
                        BossPhaseController.CancelTurnBasedState();
                        EliteAffixRuntime.CancelTurnBasedState();
                    }
                    s.EnableTurnBasedCounterplay = tbCounterplay;
                    s.TargetLockSeconds = Slider(Tr("锁敌时间", "Target lock"), Mathf.RoundToInt(s.TargetLockSeconds), 3, 5, " s");
                    s.FleeCooldownSeconds = Slider(Tr("撤离冷却", "Retreat cooldown"), Mathf.RoundToInt(s.FleeCooldownSeconds), 6, 10, " s");
                    int tenths = Slider(Tr("每帧预算（0.1 毫秒）", "Frame budget (0.1 ms)"), Mathf.RoundToInt(s.FrameBudgetMs * 10), 10, 50);
                    s.FrameBudgetMs = tenths * 0.1f;
                    GUILayout.Label(Tr($"预算 {s.FrameBudgetMs:F1} 毫秒。切换回合制后暂停即时 AI 调度；开启回合制等效反制时，首领预警、暗影狩猎与精英地面圈仍以回合节奏生效。",
                        $"Budget {s.FrameBudgetMs:F1} ms. Turn-based mode suspends RTwP AI scheduling; with TB equivalent counterplay enabled, boss telegraphs, Shadow Hunt and elite ground circles run on turn cadence."));
                    break;
                case 4:
                    DrawBattleReport(zh);
                    break;
                case 5:
                    s.EnableCombatLog = Toggle(s.EnableCombatLog, "战斗简报与反制提示", "Combat log and counterplay hints");
                    s.EnableBarks = Toggle(s.EnableBarks, "头顶台词", "Overhead messages");
                    GUILayout.BeginHorizontal();
                    bool hudEnabled = Toggle(s.EnableCombatHud, "战中反制 HUD · 实时显示预警、破绽窗口与阵型（可拖动/折叠）",
                        "In-combat Tactical HUD · live warnings, counter windows and formations (draggable/collapsible)");
                    if (s.EnableCombatHud && !hudEnabled)
                        CombatHudOverlay.Reset();
                    s.EnableCombatHud = hudEnabled;
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button(Tr("重置 HUD 位置", "Reset HUD Position"), GUILayout.Width(150f)))
                        CombatHudOverlay.ResetPosition();
                    GUILayout.EndHorizontal();
                    s.EnableDebugLogging = Toggle(s.EnableDebugLogging, "详细调试日志", "Verbose debug log");
                    DrawDiagnostics(zh);
                    break;
            }
            GUILayout.Space(5f);
            GUILayout.Label(Tr("战术技能、精英和数值档位在入战时确定。建议战外改档，卸载前保留独立存档。",
                "Packs, elite rolls and scaling apply on combat entry. Change tiers between fights and keep a separate save before uninstalling."));
            GUILayout.EndVertical();
        }

        private static void DrawBattleReport(bool zh)
        {
            s_ReportTab = GUILayout.Toolbar(s_ReportTab, zh
                ? new[] { "威胁与反制", "战术技能", "战斗回顾" }
                : new[] { "Counterplay", "Tactical abilities", "Combat recap" });
            var text = new StringBuilder();
            if (s_ReportTab == 0)
            {
                BossPhaseController.AppendBattleReport(text, zh);
                EliteAffixRuntime.AppendBattleReport(text, zh);
                if (text.Length == 0)
                    text.AppendLine(zh ? "暂无可见的参战首领或精英。" : "No visible bosses or elites in combat.");
                CounterplayPayoffRuntime.AppendBattleReport(text, zh);
                text.AppendLine().AppendLine(zh ? "<b>我方增益压制</b>" : "<b>Suppressed party buffs</b>");
                int count = 0;
                foreach (var entry in TempBuffSuppressionService.ActiveSuppressions())
                {
                    text.AppendLine($"{entry.Unit}   {entry.Buff}   {entry.Seconds} s");
                    count++;
                }
                if (count == 0)
                    text.Append(zh ? "无" : "None");
                GUILayout.Label(text.ToString());
                return;
            }
            if (s_ReportTab == 2)
            {
                var journal = CombatFeedback.Journal;
                if (!Settings.EnableCombatLog)
                    text.AppendLine(zh ? "战斗简报已关闭。可在“反馈与诊断”页开启。" : "Enable the combat log in Diagnostics to record briefings.");
                else if (journal.Entries.Count == 0)
                    text.AppendLine(zh ? "暂无战斗简报。" : "No combat briefings yet.");
                else
                {
                    text.AppendLine(journal.Finished
                        ? (zh ? "<b>上一战</b>" : "<b>Previous combat</b>")
                        : (zh ? "<b>当前战斗</b>" : "<b>Current combat</b>"));
                    foreach (var entry in journal.Entries.Reverse())
                        text.Append($"<color=#EBC281>+{entry.Seconds:F1}s</color>  ").AppendLine(zh ? entry.Cn : entry.En);
                }
                GUILayout.Label(text.ToString());
                return;
            }

            const int perPage = 4;
            var packs = LazyUnitInjectorPatch.VisiblePacks().ToList();
            int lastPage = Math.Max(0, (packs.Count - 1) / perPage);
            s_FieldPage = Math.Min(lastPage, s_FieldPage);
            GUILayout.BeginHorizontal();
            GUILayout.Label(zh ? $"可见战术敌人 · {packs.Count}" : $"Visible tactical enemies · {packs.Count}");
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(zh ? "上一页" : "Prev", GUILayout.Width(70f)))
                s_FieldPage = Math.Max(0, s_FieldPage - 1);
            GUILayout.Label($" {s_FieldPage + 1} / {lastPage + 1} ");
            if (GUILayout.Button(zh ? "下一页" : "Next", GUILayout.Width(70f)))
                s_FieldPage = Math.Min(lastPage, s_FieldPage + 1);
            GUILayout.EndHorizontal();

            if (packs.Count == 0)
                text.AppendLine(zh ? "当前没有可见的战术敌人。" : "No visible enemies with tactical packs.");
            for (int i = s_FieldPage * perPage; i < packs.Count && i < (s_FieldPage + 1) * perPage; i++)
            {
                var (unit, role, actions) = packs[i];
                text.AppendLine($"<color=#EBC281>{unit.CharacterName}</color>   {Localization.Role(zh, role)}");
                int index = 0;
                foreach (var action in actions)
                {
                    if (!(action.Blueprint is TacticalCastSpell spell))
                        continue;
                    if (index++ > 0)
                        text.Append(index % 3 == 1 ? "\n" : "   ·   ");
                    if (spell.Quickened)
                        text.Append(zh ? "迅捷 " : "Quickened ");
                    text.Append(spell.Ability.Name);
                    var (left, cooldown) = LazyUnitInjectorPatch.GetUsage(unit, action);
                    text.Append($" ×{left}");
                    if (left == 0)
                        continue;
                    if (!LazyUnitInjectorPatch.CanUseAction(unit, spell) || (spell.Quickened
                        && (!Settings.EnableTacticalMetamagic || !PartyPowerSampler.CurrentSafetyGate.AllowHighTierMetamagic)))
                        text.Append(zh ? "（停用）" : " (off)");
                    else if (cooldown > 0)
                        text.Append(zh ? $"（冷却 {cooldown} 秒）" : $" ({cooldown}s cooldown)");
                    else if (unit.CombatState.AIData.IsUnderCooldown(action))
                        text.Append(zh ? "（冷却）" : " (cooldown)");
                }
                text.AppendLine().AppendLine();
            }
            text.AppendLine(zh ? "次数为本战剩余额度，实际使用仍需满足目标与行动条件。"
                : "Uses left this fight. Casting still requires a valid target and an available action.");
            GUILayout.Label(text.ToString());
        }

        private static void DrawDiagnostics(bool zh)
        {
            // Live Performance & Safety Gate Diagnostics
            GUILayout.Space(6f);
            GUILayout.BeginVertical("box");
            PerfDiagnostics.GetTimingSummary(out double avgMs, out double p99Ms, out double maxMs, out int samples);
            GUILayout.Label(Localization.Tr(zh,
                $"<b>性能与精英黑板监控</b> | Init: {PerfDiagnostics.BlueprintInitMs:F1} ms | Mod蓝图: {PerfDiagnostics.ModBlueprintsCreated} | 本战精英: {ElitePromotionController.PromotedElitesThisCombat} | 活跃Boss: {BossPhaseController.ActiveBossCount} | 活跃黑板: {SquadBlackboard.ActiveBlackboardCount}",
                $"<b>Performance & Elites</b> | Init: {PerfDiagnostics.BlueprintInitMs:F1} ms | Mod BPs: {PerfDiagnostics.ModBlueprintsCreated} | Combat Elites: {ElitePromotionController.PromotedElitesThisCombat} | Active Bosses: {BossPhaseController.ActiveBossCount} | Blackboards: {SquadBlackboard.ActiveBlackboardCount}"));
            GUILayout.Label(string.Format(CultureInfo.InvariantCulture,
                Localization.Tr(zh,
                    "帧耗时({0}帧): Avg={1:F3} ms | P99={2:F3} ms | Max={3:F3} ms | 活跃敌军={4} | 延后队列={5}",
                    "AI Tick({0}f): Avg={1:F3} ms | P99={2:F3} ms | Max={3:F3} ms | ActiveEnemies={4} | Deferred={5}"),
                samples, avgMs, p99Ms, maxMs, PerfDiagnostics.ActiveEnemyCount, PerfDiagnostics.DeferredUnitCount));
            GUILayout.Label(zh
                ? $"最近一次 AI 计时 {PerfDiagnostics.LastWorkMs:F3} ms · 预算 {Settings.FrameBudgetMs:F1} ms"
                : $"Last measured AI work {PerfDiagnostics.LastWorkMs:F3} ms · Budget {Settings.FrameBudgetMs:F1} ms");

            if (LazyUnitInjectorPatch.ActiveCount > 0 || LazyUnitInjectorPatch.SuccessfulOrders + LazyUnitInjectorPatch.FailedOrders + LazyUnitInjectorPatch.InterruptedOrders > 0)
            {
                int Count(RoleArchetype role) => LazyUnitInjectorPatch.Count(role);
                GUILayout.Label(zh
                    ? $"前排 {Count(RoleArchetype.MeleeVanguard)} · 影袭 {Count(RoleArchetype.SkirmisherAssassin)} · 狙击 {Count(RoleArchetype.RangedSniper)} · 奥术 {Count(RoleArchetype.ArcaneController)} · 神术 {Count(RoleArchetype.DivineSupport)} · 指挥 {Count(RoleArchetype.CommanderBoss)}"
                    : $"Vanguard {Count(RoleArchetype.MeleeVanguard)} · Assassin {Count(RoleArchetype.SkirmisherAssassin)} · Sniper {Count(RoleArchetype.RangedSniper)} · Arcane {Count(RoleArchetype.ArcaneController)} · Divine {Count(RoleArchetype.DivineSupport)} · Commander {Count(RoleArchetype.CommanderBoss)}");
                GUILayout.Label(zh
                    ? $"本战新增指令 · 成功 {LazyUnitInjectorPatch.SuccessfulOrders} · 被打断 {LazyUnitInjectorPatch.InterruptedOrders} · 失败 {LazyUnitInjectorPatch.FailedOrders}"
                    : $"Tactical orders · Completed {LazyUnitInjectorPatch.SuccessfulOrders} · Interrupted {LazyUnitInjectorPatch.InterruptedOrders} · Failed {LazyUnitInjectorPatch.FailedOrders}");
            }

            if (Game.Instance?.Player != null)
            {
                if (GUILayout.Button(Localization.Tr(zh, "立即刷新战力诊断", "Refresh Party Diagnostics"), GUILayout.Width(200f)))
                {
                    PartyPowerSampler.SampleNow();
                }
            }

            var report = PartyPowerSampler.CurrentReport;
            var gate = PartyPowerSampler.CurrentSafetyGate;
            GUILayout.Label(Localization.Tr(zh,
                $"<b>双态战力透明诊断</b> | 安全阶段: {gate.Phase} (LvMax={PartyPowerSampler.CachedPartyMaxLevel}, 切后上限={gate.MaxBacklineDivers})",
                $"<b>Dual-State Party Diagnostics</b> | Gate: {gate.Phase} (LvMax={PartyPowerSampler.CachedPartyMaxLevel}, DiveCap={gate.MaxBacklineDivers})"));
            GUILayout.Label(zh
                ? $"队员 {report.ActivePartyCount} 人 · 等级基准 {report.LevelBaseline:F1} · 无增益 {report.UnbuffedPowerCr:F1} · 实战 {report.BuffedCombatCr:F1} · 人均可驱散 {report.AvgBuffCount:F1}"
                : report.SummaryLine);
            GUILayout.Label(Localization.Tr(zh,
                $"队内单项最高值 · 主属性 {report.PeakPrimaryStat} · CL {report.PeakCasterLevel} · AC {report.PeakAc} · 估算 AB {report.PeakAb} · 构筑溢价 {report.HighPowerPremium:F1}",
                $"Party peaks · Primary stat {report.PeakPrimaryStat} · CL {report.PeakCasterLevel} · AC {report.PeakAc} · Est. AB {report.PeakAb} · Premium {report.HighPowerPremium:F1}"));
            string suggested = report.SuggestedTier == DifficultyPresetTier.HighPowerMultiMod ? "高配多 Mod"
                : report.SuggestedTier == DifficultyPresetTier.LightEnhanced ? "轻量强化" : "仅机制";
            GUILayout.Label(Localization.Tr(zh,
                $"建议档位 {suggested}（仅供参考） · 本战技能包 {LazyUnitInjectorPatch.ActiveCount} · 压制中 {TempBuffSuppressionService.ActiveCount}",
                $"Suggested {report.SuggestedTier} (advisory) · Active packs {LazyUnitInjectorPatch.ActiveCount} · Suppressed {TempBuffSuppressionService.ActiveCount}"));
            GUILayout.EndVertical();

            // Patch Isolation Health
            GUILayout.Space(6f);
            GUILayout.BeginVertical("box");
            GUILayout.Label(Localization.Tr(zh, "<b>Harmony 补丁隔离健康度</b>", "<b>Harmony Patch Health</b>"));
            foreach (var kv in PerfDiagnostics.GetPatchStatuses())
            {
                GUILayout.Label($"  • {kv.Key}: {kv.Value}");
            }
            GUILayout.EndVertical();
        }

        public static void Log(string message)
        {
            ModEntry?.Logger?.Log(message);
        }

        public static void LogDebug(string message)
        {
            if (Settings != null && Settings.EnableDebugLogging)
                ModEntry?.Logger?.Log("[DEBUG] " + message);
        }

        public static void LogError(string message, Exception ex = null)
        {
            ModEntry?.Logger?.Error(ex != null ? $"{message}: {ex}" : message);
        }
    }
}
