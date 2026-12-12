# 参考资料与技术审计（REFERENCES）

本文档记录 `e:\Code\WOTR\references\` 下已归档并完成代码审计的 4 个参考 Mod 与本地 `2.7.0x` 游戏环境信息，明确每个项目的**可复用资产、工程坑点与开源协议/知识产权边界**。

---

## 一、参考项目总览

| 项目 | 版本 / 更新 | 本地位置 | 规模 | 协议 | 在本项目中的定位 |
|---|---|---|---|---|---|
| **WorldCrawl** | v0.594（目标 `2.5.0n`） | `references/decompiled/WorldCrawl` | 185 文件 / 49,321 行，31 处 Patch | 无开源协议文件 | **设计配方与蓝图参考（禁止整块照搬）**：提纯敌人超魔施法包、`AIActionSeries`、`DamageOnMiss` 等配方 |
| **Ardub's Enemy Intelligence** | v0.1.77 | `references/decompiled/ArdubsEnemyIntelligence` | 48 文件 / 10,344 行，51 处 Patch | **MIT** | **索敌与风险数学复用**：复用/改造 `RiskPolicy`、`TargetingPolicy` 的智力学习与风险模型（MIT 注明来源） |
| **Wrath Tactics** | master (`2026-12-01`) | `references/repos/wrath-tactics` | 83 文件 / 14,962 行（主工程），1 处 Patch | **MIT** | **RTwP 核心几何与槽位安全护栏**：复用 `FleeGeometry`、`UnitClusterMetrics`、`ActionSlots` 冲突模型与 `2.7.0x` 引擎坑点文档 |
| **AI Control (FACC)** | v0.5.50 (`2026-11-29`) | `references/repos/AIControll-FACC` | 208 文件 / 79,530 行，10 处 Patch | 无开源协议文件 | **仅作架构模式研究（禁止拷贝源码）**：学习 `TickBrain` 接管边界、错峰与帧预算、战时观察者与容错加载范式 |

> **合规原则**：仅在 **MIT** 授权项目（`ArdubsEnemyIntelligence`、`Wrath Tactics`）基础上做合法适配并保留版权声明；对无开源协议的 `WorldCrawl` 与 `AI Control (FACC)` 仅吸收设计思想、原版游戏机制知识与原版 GUID 索引，全部代码独立重写。

---

## 二、逐项深度审计

### 1. WorldCrawl（v0.594 by Swizzle）

- **本地路径**：`references/archives/WorldCrawl.zip`、`references/decompiled/WorldCrawl`
- **入口与工作方式**：`WorldCrawl/HarmonyPatches.cs` 在 `BlueprintsCache.Init` Postfix 阶段执行全量同步初始化（约 40 步），直接向 `BlueprintsCache` 注册新蓝图并按单位 GUID 逐一修改 `BlueprintUnit` 与 `BlueprintBrain`。
- **最值得提取/重构的敌人资产**：
  1. **`AIActionSeries.cs`（565 行）+ `AICastSpells.cs`（413 行）**：约 150+ 个命名规范的 `BlueprintAiCastSpell` 模板（涵盖迅捷施法、AoE 聚敌/避友、防重挂控场如 `NoBuffHoldPerson`/`NoBuffIcyPrisonEntangled`、大驱散、斩杀与召唤）。
  2. **`FeaturePacksWithActions.cs`（282 行）+ `FeaturePackReplacement.cs`（8,772 行）+ `FeatureReplacement.cs`（1,783 行）**：按恶魔/天使/亡灵/构装/神阶与 CR 分层的 `FeaturePackWithActions` 捆绑结构，以及针对敌人的强效/极效/迅捷超魔特性包。
  3. **特色敌人反逃课组件**：`OnMissDamageByLevel.cs`（72 行）实现 `IInitiatorRulebookHandler<RuleAttackWithWeapon>`，攻击未命中时按等级/神阶附加能量与神圣擦伤，用于对抗极高 AC 堆积。
  4. **动态刷怪示例**：`ProceduralSpawnLogic.cs`（242 行）演示了 `IUnitSpawnHandler.HandleUnitSpawned` 与 Boss/CR 权重逻辑。
- **必须剥离的模块与隐患**：
  - 玩家职业修改、新法术/新武器/掉落重构（`NewSpells.cs`、`ItemModifications.cs`、`ProceduralLootSetup.cs`、`AbyssalRitualist.cs`、`VampireMoroi.cs` 等）与本项目无关，且会与 `TabletopTweaks`、`IsekaiMod`、`ExpandedContent` 等严重冲突。
  - `NaturalArmorStacking.cs`、`MythicRebalances.cs`、`UnpauseController` 补丁等全局规则改写必须剥离。
  - **重要发现**：`NewConsiderations.cs`（12 行）与 `AIActionHandling.cs`（12 行）在 `0.594` 中均为空实现；WorldCrawl 并不具备“聪明 AI 评分”或“Boss 动态转阶段”能力，且目标版本为 `2.5.0n`，直接硬编码蓝图列表在 `2.7.0x` 需做 GUID 存活校验。

---

### 2. Ardub's Enemy Intelligence（v0.1.77 by The-Talik，MIT）

- **本地路径**：`references/decompiled/ArdubsEnemyIntelligence`、`references/extracted/ArdubsEnemyIntelligence/LICENSE`
- **入口与工作方式**：`ArdubsEnemyIntelligenceMain.cs` 加载设置并 `PatchAll`，51 处 Patch 全部围绕回合制战斗生命周期（`TurnController.Prepare`、`CombatController`）、AI 打分（`AiBrainController` IL Transpiler + `AiAction.ScoreTarget`/`ScorePath`）、战斗观测（`RuleDealStatDamage`/`RuleDrainEnergy`/`UnitImpatienceController.OnEventDidTrigger(RuleDealDamage)`）及寻路阻挡（`SeekerWithClearance`/`ABPathWithClearance`）。
- **可复用资产（MIT）**：
  1. **`RiskPolicy.cs`（136 行）与 `TargetingPolicy.cs`（104 行）**：纯逻辑无引擎依赖！包括攻击加值因子、护甲因子、均值分布削减（`MeanAfterReduction`/`MeanRawDamage`）、重击期望（`CriticalFactor`）、施法威胁系数（`CasterThreatFactor`）、属性伤害/负向等级风险权重，以及按智力插值的知识获取概率（`KnowledgeChance`）与物理护甲无效撞墙计数（`ObserveWeaponDamage`）。
  2. **`KnowledgeInspector.cs`（60 行）**：演示通过 `TooltipTemplateUnitInspect.GetBody` Postfix 在单位检视面板中注入 `TooltipBrick`（本项目如后续需要扩展检视明细可参考，首期先用真实 `Feature`/`Buff` + 战斗日志 + 头顶飘字）。
- **不应照搬的部分**：
  - 全套 `TargetingPatches.cs` 中的 3 个 `AiBrainController` IL Transpiler（对游戏小版本和第三方 AI Mod 较脆弱）以及仅针对回合制的 `BodyBlockingPatches.cs`（与我们“先做 RTwP”定位不符）。

---

### 3. Wrath Tactics（`Gh05d/wrath-tactics`，MIT）

- **本地路径**：`references/repos/wrath-tactics`（最新提交 `2026-12-01`，原生支持 `2.7.0x` RTwP）
- **核心架构特点**：仅 1 处 Harmony Patch（`CommandDiagnostics.cs` 对 `UnitCommand.Interrupt(bool)` 打日志），其余完全通过主循环 Tick 驱动并自带 xUnit 纯逻辑测试套（`WrathTactics.Tests/`）。
- **可直接复用的纯逻辑模块与引擎知识（MIT）**：
  1. **`WrathTactics/Engine/FleeGeometry.cs`（98 行）**：纯 XZ 平面 9 向扇形撤离点计算（`0°/±30°/±60°/±90°/±135°`），配合引擎原生的 `ObstacleAnalyzer.TraceAlongNavmesh(pos, end)` 做 Navmesh 射线裁剪，彻底免去自写寻路网格。
  2. **`WrathTactics/Engine/UnitClusterMetrics.cs`（39 行）**：`FindMostClustered` 计算 5m 半径内聚集度最高的单位（XZ 平面忽略地形高度差），适合敌人 AoE 选点。
  3. **`WrathTactics/Engine/ActionSlots.cs`（243 行）**：完整验证了 `2.7.0x` RTwP 的动作槽位互斥模型。
  4. **`WrathTactics/Engine/ThreatCalculator.cs`（17 行）与 `TargetingRelations.cs`（81 行）**：轻量威胁度估算及判断谁正在瞄准/近战锁定谁（`Commands.Standard.TargetUnit` + `CombatState.EngagedUnits`）。
  5. **`claude-context/gotchas-engine.md` 中经 IL 验证的 `2.7.0x` 关键坑点**（极高价值）：
     - **Move 与 Standard 槽位互锁**：`UnitCommands.Run` 内部调用 `InterruptAndRemoveCommand(type, alsoPaired: true)`——发出 Move 命令会直接删掉正在准备或施法中的 Standard 命令，反之亦然；Swift(2) 与 Free(0) 独立。
     - **禁止同帧并发两个动画命令**：`AnimationManager` 不会自动串行化命令，若在 Standard 施法期间再发一个带动画的技能，会导致原生日志报错 `Animation ... is done but not acted` 且法术白丢。
     - **命令可能被引擎静默丢弃或排入队列**：必须通过类似 `RunVerified` 检查 `Commands.Raw` 与 `Commands.ContainsOrQueued` 验证；同时 `Commands.Run` 在非 `doNotClearQueue` 时会清空 `m_Queue`。
     - **走路免疫动作冷却**：`UnitCommandController.ShouldStartCommand` 对 `UnitMoveTo` 在检查 `HasCooldownForCommand` 之前直接放行，因此施法后仍可在 RTwP 中走位撤离，但不能在自身施法读条未生效前打断自己。
     - **`ForEachLoaded` 全量遍历陷阱**：`BlueprintsCache.ForEachLoaded` 会遍历约 23.6 万条索引，但未加载的蓝图回调参数 `bp == null`；强制全量 `Load` 耗时约 79 秒且永久占用内存，因此**必须避免启动时全量扫描蓝图**。

---

### 4. AI Control - FACC（`recovribox-svg/AIControll-FACC` v0.5.50）

- **本地路径**：`references/repos/AIControll-FACC`、`references/decompiled/CompanionAI_Pathfinder`
- **开源协议状态**：仓库内无 `LICENSE` 文件，**仅作架构模式研究与兼容性校验，不复制任何源码**。
- **关键架构启示与共生边界**：
  1. **天然零冲突的 `TickBrain` 边界**：`GameInterface/CustomBrainPatch.cs` 对私有静态方法 `AiBrainController.TickBrain(UnitEntityData unit)` 做 Prefix；在非玩家可控分支（`!ShouldControlUnit(unit)`，即敌方单位）中直接 `return true` 放行给原版 AI。因此只要我们的 Mod 严格限定**仅处理敌方单位（`!unit.IsPlayerFaction && !unit.IsDirectlyControllable`）**，就能与 AI Control 及 Wrath Tactics 和平共存。
  2. **RTwP 性能控制双保险（`GameInterface/RealTimeController.cs`）**：
     - **10 相位错峰（Phase Staggering）**：按单位 ID 分配 0–0.45s 相位偏移，避免大量敌人在同一帧同时做重决策。
     - **帧时间预算（Frame Time Budget）**：每帧处理限制在 `<= 2.5~3.0ms` 以内，超时将未处理单位放进待处理队列下一帧补算，确保面对 `RandomReinforcementsPerEncounter` 爆兵时游戏不掉帧。
  3. **RTwP 专属防呆护栏**：起身动画期（`unit.View?.IsGetUp`）、被骑乘坐骑（`IsMountBeingRidden`）、正在施法读条且未生效期（`UnitUseAbility.IsStarted && !IsActed`）绝对不打断。
  4. **Harmony 单类隔离加载（`Main.PatchAttributeClassesIndividually`）**：对每个 `[HarmonyPatch]` 类独立 `try/catch` 注册，防止单个可选补丁因版本或 Mod 冲突导致整 Mod 崩溃。
  5. **事件观察者替代纯静态推测（`Tactics/DamageObserver.cs`、`CombatMemory.cs`）**：通过 `IGlobalRulebookHandler<RuleDealDamage>` 等监听真实战斗结算结果来修正 AI 对免疫/减伤/豁免的认知。

---

## 三、本地 `2.7.0x` 游戏环境与 51 Mod 生态核查

- **游戏与反编译底座**：
  - 游戏路径：`D:\SteamLibrary\steamapps\common\Pathfinder Second Adventure`（游戏版本 `2.7.0x`，UMM `0.32.4.0`）。
  - 本地已反编译的 `2.7.0x` 核心源码：`e:\Program\Development\WrathPerformance\analysis\decompiled\Assembly-CSharp`。
  - 关键 API 已实地验证：
    - 延迟加载钩子：`Kingmaker.Blueprints.JsonSystem.BlueprintsCache.Load(BlueprintGuid guid)`
    - AI 行为与评分基类：`Kingmaker.AI.AiBrainController`、`Kingmaker.UnitLogic.UnitBrain`、`Kingmaker.AI.AiAction`、`Kingmaker.AI.Blueprints.Considerations.Consideration`
    - 战局反馈 API：`Kingmaker.UI.UIAccess.Bark(...)`（`Game.Instance.UI.Bark`）、`Kingmaker.UI.Models.Log.CombatLog_ThreadSystem.CombatLogMessage` + `LogThreadService`
- **共存关键 Mod（摘自本机 `inventory.json` 51 个已装 Mod）**：
  - **数值/规则类**：`0ToyBox0`（含 Brutal Unfair 倍率）、`TabletopTweaks-Core/Base/Reworks`、`DarkCodex`、`ExpandedContent`、`PrestigePlus`、`IsekaiMod`、`MorePartySlots`
  - **敌军生成类**：`RandomReinforcementsPerEncounter`（开战动态刷额外敌人，依赖按需加载注入机制）
  - **队友 AI 类**：`AI Control` / `Wrath Tactics`（如用户后续启用，需保持阵营与控制权边界严格隔离）
  - **性能类**：`!ManyModsPerformanceFix`、`Cleaner`、`!!ModTimer`
