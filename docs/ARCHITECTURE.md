# 系统架构设计说明书（ARCHITECTURE）

## 0.6.0 实现与早期方案的差异

下文保留最初的规划和设计依据。实际调用链以此节及 [验证记录](VALIDATION.md) 为准。

1. `BlueprintsCache.Init` 创建和注册本 Mod 的动作、检视、特质与效果蓝图。只有具体敌人进战时才分配技能。旧方案在 `BlueprintsCache.Load` 改写共享单位模板和克隆大脑，无法区分同一模板的敌友实例。本版由 `LazyUnitInjectorPatch` 监听入战、离战、变阵营和切图事件，向实例的可用动作列表加入原生 `AiActionSimple`。`UnitBrain.RestoreAvailableActions` 重新生成列表时复用本场实例，保留冷却。新增动作不会写入玩家的职业、法术书或单位模板。
2. `TacticalLoadout` 将 6 职能和 4 个 CR 档映射到 36 个动作。技能和精英选拔共用 `ResolveRole`，优先读取实例法术书与武器。四环及以下武职法术书不覆盖武器定位。队伍等级限制战术档位，第三方敌人缺失 CR 时回退角色等级加一半神话等级。复用原有技能，跳过已禁用的实例。缺失技能由敌人临时获得，独立隐藏效果通过 `Buff.StoreFact` 记录新增实例，离战、转阵营和关闭时回收。
3. `EnemyScope` 要求当前阵营实际敌对，排除玩家、可控单位、玩家小队和召唤物。RTwP 评分在原生 `AiAction.ScoreTarget` 之后施加降权，保留无效候选和原生评分上界。只有实际接受的指令才建立锁定。切换回合制重置战术记忆，首领与精英的进度随战斗结束清除。预算只测量计时点覆盖的自有战术工作，单个事务可能超出预算。
4. 组内晋升、词条、心智韧性与数值分开处理。原生 `UnitPartBuffSuppress` 会序列化压制状态，Mod 的计时器只保存在内存，因此保存流程开始、脱战、切图、关闭压制与卸载时释放本 Mod 的压制引用。原来的增益照常计时。
5. `BossCatalog` 描述 19 个首领身份，`IconicEncounterRegistry` 对照原版 GUID 和易复用身份的区域。命匣在玩家法术实际执行 `ContextActionKill.RunAction` 时处理，避免吞掉前置意志豁免或伤害型死亡系法术。剧情敏感首领与眷泽城双人战不拦截死亡。地面预警使用 Unity 线条绘制，预警生成失败则跳过判定。临时强化复用本机原版效果引用。
6. `scripts/package-release.ps1` 检查蓝图 GUID 和记录类型，构建、测试、核对本机游戏方法名称及参数、验证 UMM 清单版本并回读 ZIP。旧规划中的性能与实机目标仍需专门验收。
7. 保留旧版技能包的隐藏蓝图 ID。若入战敌人的大脑蓝图丢失、原动作列表仍包含本 Mod 动作且存在默认大脑，才尝试用默认大脑重建动作。已有大脑和无法确认来源的空大脑不做恢复。
8. `TacticalCastSpell` 为单个动作的有效技能实例创建独立 `AbilityData`。更换技能实例或超魔、CL、DC 生效值改变时重建缓存，保留在途施法。大驱散及高等命令术选择直接可执行的子技能。迅捷使用单独标记，避开原生 `OncePerRound` 将多轮冷却改写成一轮的行为。目标合法性按最终落点或单位复查。
9. `CombatClock` 先用双精度秒数减去战斗起点，再转为单精度供短时动作使用。战役第 200 天时，直接转换绝对时间将丢失秒级精度。原生阵营通知早于战斗组敌对缓存更新，下一次更新时复查相关单位，暂停时也处理。圣教军战棋、友军、剧情复用区域和过场中的指令均有单独保护。
10. `BossPhaseMachine.AvailableBonus` 从已跨越的阶段和实时保护条件决定是否解锁后续动作。九名首领获得指定战术，若职能包中已有同一动作，开场预留至阶段触发。过载提前触发和同击触发共用恢复逻辑。战斗内再入可取回动作，不重播血线事件。
11. `EliteEncounterCatalog` 使用区域和单位 GUID 配对，不按名称向全图扩散。增援不会刷新已用晋升名额。原生驱散例外同样按首领及区域判定。精英的心智韧性在实际硬控失败或法术即死时消耗，顽强超魔复投仅对同一上下文、目标、豁免类型、基础 DC 的紧接复投有效。
12. 单位离战时，游戏先清空 `CombatAiData`，再通知 `IUnitCombatHandler`。因此在 `CombatAiData.UseAction` 只记录活动战术包的支出，按单位 ID 和动作 GUID 跟踪到整队脱战。专注失败时，同一指令的重复调用仅结算一次。原生动作不受影响。动作参数每次初始化决策时失效，同一次决策的候选目标仍共享难度值。
13. 战术评分按真实豁免修正与当前 DC 估算成功率，忽略自动通过和替代检定。法术抗力保留近期加权结果，普通抗性吸收和穿透伤害不作为免疫证据。参战人数在全队状态确定后允许个人或所在组已入战，兼顾延迟入战的成员。
14. 临时压制计时与原始增益实例绑定。破法专注和符文封印优先选择剩余时间能覆盖压制窗口的最短增益。原生解除魔法仍由引擎选择目标。压制期间重施同一法术产生新实例时，下次更新或下一次压制前先撤销旧实例的引用。
15. `GroundTelegraph` 用固定边界的宽度和颜色表示蓄力进度，标记丢失后不再结算。首领与精英共用同场单圈限制。首领的多波连招记录已点名目标，打断当前蓄力取消同一招的剩余波次。精英践踏可被控制或击退出圈打断。链接失去视线后不再重连。
16. UMM 只在打开情报时汇总可见威胁和战术余量。`CombatJournal` 在内存中保留最近 16 条双语简报和战斗相对时间，不保存单位引用。下一战的首条简报可能早于整队入战通知，两种顺序均会清除上一战记录且保留新简报。

> **项目名称**：`WrathEnemyEvolution`（《敌军进化》）  
> **目标运行基线**：`Pathfinder: Wrath of the Righteous 2.7.0x` | `.NET Framework 4.8.1` | `UMM 0.27.0+` | **RTwP 优先**

---

## 1. 总体分层架构

系统划分为 **5 个单向依赖层级**。其中所有核心数学公式、分类策略、状态机与几何运算均沉淀为不依赖 `Assembly-CSharp` 的纯 C# 策略层（`Core/`），使逻辑可以在 xUnit 中脱离游戏 100% 离线回归。

```mermaid
flowchart TD
    L4["Layer 4: 反馈、本地化与 UMM 配置界面"]
    L3["Layer 3: T3 RTwP 混合决策引擎（TickBrain 覆写层 + Consideration 评分增强层）"]
    L2["Layer 2: T3 战斗感知观察者、智力学习记忆与小队黑板"]
    L1["Layer 1: T2 动态机制运行时（Boss 阶段状态机 / 精英词条 / 反逃课组件）"]
    L0["Layer 0: 蓝图提纯注册（Init）与零启动卡顿按需注入管线（Load）"]

    L0 --> L1
    L1 --> L2
    L2 --> L3
    L3 --> L4
    L1 --> L4
```

### 各层职责边界
1. **Layer 0（蓝图与懒加载层）**：在 `BlueprintsCache.Init` 阶段仅创建本 Mod 自有精简蓝图；在 `BlueprintsCache.Load(BlueprintGuid)` 时对首次加载的敌方 `BlueprintUnit` 按规则自动注入能力包/词条/`AiAction`，并对重点 Boss 精确覆写。
2. **Layer 1（T2 动态机制运行时）**：基于 `EventBus`、`Rulebook`（如 `RuleDealDamage`、`RuleAttackWithWeapon`、`IUnitCombatHandler`、`IUnitSpawnHandler`）驱动精英动态词条与 Boss 多阶段状态机。
3. **Layer 2（感知与小队黑板）**：无侵入只读监听伤害、豁免、抗性与攻击目标关系，构建“按智力概率学习”的玩家防御/威胁记忆表，每 `0.5s` 节流刷新一次小队共享黑板。
4. **Layer 3（T3 RTwP 混合决策引擎）**：仅接管敌方单位（`!unit.IsPlayerFaction && !unit.IsDirectlyControllable`），在帧预算（`<= 2.5ms`）与 10 相位错峰下，结合自定义 `Consideration` / `AiAction.ScoreTarget` 与 `TickBrain` 轻量动作覆写（锁敌防抖 + 施法者几何撤离 + 协同指令）执行安全 RTwP 指令。
5. **Layer 4（可观测性与配置）**：中文/英文双语资源、彩色战斗日志（`CombatLogMessage`）、头顶台词（`Game.Instance.UI.Bark`）、原版 VFX、UMM 即时设置面板与每帧性能统计探针。

---

## 2. 仓库与工程目录规划（M1 落地结构）

```text
e:\Code\WOTR\
├── .gitignore
├── README.md
├── WrathEnemyEvolution.sln                     # [M1] 解决方案（主工程 + 测试工程）
├── docs/
│   ├── GAME_DESIGN.md                          # 游戏策划总案（全六章节奏、精英怪体系、Boss策划案、反制矩阵）
│   ├── REFERENCES.md
│   ├── REQUIREMENTS.md
│   └── ARCHITECTURE.md
├── references/                                 # [gitignored] 4 个参考 Mod 与源码
├── scripts/
│   ├── audit-wc-guids.py                       # [M1] 校验 WorldCrawl 引用的原版 GUID 在 2.7.0x 是否全部存活
│   ├── build.ps1                               # [M1] 构建 Release 并打包 UMM 发布包
│   └── deploy-local.ps1                        # [M1] 一键复制到本地 Mods\WrathEnemyEvolution 目录测试
├── src/
│   └── WrathEnemyEvolution/
│       ├── WrathEnemyEvolution.csproj          # net481 + LangVersion=latest + AssemblyPublicizer/Harmony
│       ├── Info.json                           # UMM 清单
│       ├── Main.cs                             # UMM Load/OnGUI/OnSaveGUI + PatchAttributeClassesIndividually
│       ├── Core/                               # 【纯逻辑，无游戏引擎类型依赖，直接链入 xUnit】
│       │   ├── ClassificationPolicy.cs         # 单位层阶判定（杂兵/精英/Boss）与职业原型识别
│       │   ├── RiskAndLearningPolicy.cs        # 改编自 Ardubs MIT：风险评分、命中期望与按智力学习概率
│       │   ├── TargetHysteresisPolicy.cs       # RTwP 同距档位锁敌滞回与拉远防遛狗解除判定
│       │   ├── SquadBlackboardPolicy.cs        # 小队集火配额、先压制后集火标记与残血收割优先级
│       │   ├── FleeGeometry.cs                 # 改编自 Wrath Tactics MIT：9 向 XZ 扇形安全撤离与 AoO 死亡风险门控
│       │   ├── ClusterGeometry.cs              # 改编自 Wrath Tactics MIT：AoE 聚怪密度计算
│       │   ├── SlotConflictPolicy.cs           # RTwP Move/Standard/Swift 槽位互斥模型
│       │   ├── BossPhaseMachine.cs             # 纯状态机：Boss 多阶段与阶段命匣防连跳破阶（1 轮冷却 + 递进心智适应）
│       │   ├── CampaignSafetyGatePolicy.cs     # 纯逻辑：序章静默、Lv 3-4/5-6 分级与实时参战人数 <4 自适应降级
│       │   ├── PartyPowerEvaluator.cs          # 纯逻辑：计算 LevelBaseline / UnbuffedPowerCR（仅诊断）/ BuffedCombatCR
│       │   ├── ElitePromotionPolicy.cs         # 纯逻辑：过时 ΔCR 熔断、CombatGroup 相对梯队与职能多样性选拔、概率冷却晋升
│       │   └── EliteAffixPolicy.cs             # 2 槽词条抽选（1 种族特质+1 通用词条）、受击/切属性 ICD 阈值与心智韧性判定
│       ├── Blueprints/                         # Layer 0：蓝图工厂、提纯包与延迟注入
│       │   ├── BlueprintRegistry.cs            # 确定性 GUID 管理器与蓝图创建工具
│       │   ├── WorldCrawlPortedActions.cs      # 从 WorldCrawl 配方提纯重写的 2.7.0x AIActionSeries
│       │   ├── TacticalFeaturePacks.cs         # 6 职能敌人超魔包、定位战术包与独立数值适配包（严守冻结防御区）
│       │   ├── EliteAffixBlueprints.cs         # 8 通用精英词条 + 6 种族专属精英特质 Feature/Buff 定义
│       │   ├── IconicEncounterRegistry.cs      # 双轨 16 大重点 Boss（8主线+8支线可选）+ 10 处名场面精英数据表
│       │   └── LazyUnitInjectorPatch.cs        # BlueprintsCache.Load Postfix 按需分类注入（零启动卡顿）
│       ├── Mechanics/                          # Layer 1：T2 事件与 Rulebook 组件
│       │   ├── ElitePromotionController.cs     # 动态晋升头领、模型 1.12x-1.18x 缩放、职能光环 VFX 与开战简报
│       │   ├── EliteAffixRuntime.cs            # 2 槽精英运行时（含内嵌低血线变招、ICD/阈值与高配档心智韧性）
│       │   ├── BossPhaseController.cs          # 驱动 BossPhaseMachine（含双 Boss 联动、Etude 锁血防呆与阶段命匣）
│       │   └── AntiCheeseComponents.cs         # UnitPartBuffSuppress 临时增益压制、Boss 驱散、未命中擦伤与元素穿透
│       ├── Perception/                         # Layer 2：感知观察者与小队黑板
│       │   ├── PartyPowerSampler.cs            # 通过 ModifiableValue.FilterIsNoTempBuff 与 ModifiedValue 微秒级采样双态面板
│       │   ├── CombatObservers.cs              # IGlobalRulebookHandler<RuleDealDamage / RuleSavingThrow / RuleSpellResistanceCheck>
│       │   ├── EnemyKnowledgeStore.cs          # 每场战斗按敌方单位/蓝图维护的实战记忆（脱战清理）
│       │   └── SquadBlackboard.cs              # 敌方 CombatGroup 黑板缓存（0.5s 节流刷新）
│       ├── AI/                                 # Layer 3：T3 RTwP 混合决策引擎
│       │   ├── CustomConsiderations.cs         # 原版 Consideration 子类（驱散Buff数/弱项豁免/聚怪/防重控/协同）
│       │   ├── NativeScoreAugmentPatch.cs      # AiAction.ScoreTarget Postfix 增强原版索敌与黑板协同评分
│       │   ├── RtwpEnemyDirector.cs            # 10 相位错峰 + 2.5ms 帧预算 + 待处理队列
│       │   ├── RtwpTacticalOverrides.cs        # 锁敌滞回维持、高优协同动作与施法者 Navmesh 安全撤离
│       │   ├── RtwpCommandSafety.cs            # 封装 RunVerified、IsGetUp/骑乘/施法保护与槽位冲突检查
│       │   └── TickBrainEnemyPatch.cs          # 仅接管 !IsPlayerFaction && !IsDirectlyControllable
│       ├── Feedback/                           # Layer 4：战斗日志、Bark、VFX 与本地化
│       │   ├── CombatFeedback.cs               # CombatLogMessage 彩色输出 + UIAccess.Bark 节流 + 原版 VFX 触发
│       │   └── Localization/                   # zh_CN.json（默认）/ en_GB.json
│       └── Settings/                           # UMM OnGUI 面板、配置持久化与帧耗时诊断
│           ├── ModSettings.cs
│           ├── SettingsUI.cs
│           └── PerfDiagnostics.cs
└── tests/
    └── WrathEnemyEvolution.Tests/              # xUnit 离线单元测试工程（直接链入 src/.../Core/*.cs）
```

---

## 3. Layer 0：蓝图提纯与零启动卡顿的延迟注入管线

### 3.1 为什么禁止全量遍历 `BlueprintsCache`
经 `Wrath Tactics` 对 `2.7.0x` `BlueprintsCache.cs` 的 IL 实测验证：`BlueprintsCache.ForEachLoaded` 会遍历约 23.6 万条索引且未加载条目为 `null`，而全量强行 `Load` 耗时约 **79 秒** 且大幅推高常驻内存。

因此本项目采用**两阶段懒加载架构**：

1. **阶段 A（`BlueprintsCache.Init` Postfix，耗时 `< 300ms`）**：
   - 只按明确 GUID 读取少数需要的原版参考蓝图（基类法术、超魔模板、图标与基础 `Consideration`）。
   - 创建并注册本 Mod 自有的蓝图：提纯 `BlueprintAiCastSpell` 动作、自定义 `Consideration` 实例、8 个精英词条 Feature/Buff、Boss 转阶段形态 Buff/Ability，以及独立数值档位 Buff。
2. **阶段 B（`BlueprintsCache.Load(BlueprintGuid)` Postfix，运行时按需单次注入）**：
   - 当游戏或 `RandomReinforcementsPerEncounter` 等 Mod 首次请求某个 `BlueprintUnit` 时拦截返回值。
   - 若该 `BlueprintUnit` 非玩家伙伴（非 `Companion`/玩家可控预设），且尚未在 `HashSet<BlueprintGuid> _injectedUnits` 中处理过：
     - **规则分类器（`ClassificationPolicy`）** 根据单位的 `Experience.CR`、`Class` 列表、`Spellbook`、攻击类型（近战/远程/法系/混合）、`Type`（恶魔/天使/亡灵/构装/龙类）和 `EncounterType` 计算其原型标签。
     - **注入对应战术包**：向其克隆后的专属或共享变体 `BlueprintBrain` 追加匹配的 `BlueprintAiAction`（保留原版 Boss 特色动作，避免暴力覆盖失特色），并按需向单位注入基础法术/超魔特性与独立数值档位载体。
     - **重点 Boss 精确覆写**：若单位 GUID 命中 `BossOverrideRegistry`，则叠加对应的手工阶段触发器与专属技能包。

### 3.2 2.5.0n → 2.7.0x GUID 合法性保障
在 M1 编写代码前，先运行 `scripts/audit-wc-guids.py` 对接本地 `BlueprintsCache`（或导出静态索引）检查从 `WorldCrawl` 借鉴的所有原版法术/AIAction/Buff GUID 在 `2.7.0x` 中是否全部存在，避免运行时 `NullReferenceException`。所有 `ResourcesLibrary.TryGetBlueprint` 调用一律加空值降级保护。

---

## 4. Layer 1：T2 动态机制引擎

### 4.1 精英怪深度生态与动态词条引擎（过时 `ΔCR` 熔断 + 组内职能多样性 + 2 槽收口）
- **过时熔断 + 组内相对梯队与职能多样性选拔（`ElitePromotionController` + `ElitePromotionPolicy`）**：
  - **严禁在 `BlueprintsCache.Load` 阶段把 `Mythic`/`Tough` 硬编码成精英，亦禁止纯按绝对 CR 降序把名额全分给肉盾白板**。蓝图阶段仅读取 `Experience.CR`（缺省回退 `HD + MythicLevel/2`）并挂基础职能战术包。
  - 在每个战斗组（`CombatGroup`）入战时独立计算（**绝不共享全局上限**，防“留残血精英卡下一波”逃课）：
    1. **过时熔断**：若该组 `maxEffectiveCR < LevelBaseline - 2`，整组直接跳过精英化；
    2. **职能多样性配额**：有效组内具名 `MiniBoss` 优先，其余按相对 CR 梯队优先分配 **`1 名壁垒/指挥官前排 + 1 名奥术/破魔核心`**，确保人形大祭司/法系核心不被高 CR 肉盾挤掉；
    3. **张弛节奏与单组硬封顶**：Act 2+ 中型遭遇动态晋升按 **`40%` 概率 + 连续遭遇冷却**（UMM 可调 `0%–100%`）；大型混战与随机增援单组内严格封顶 **`2–3` 名**，其余批发 `Mythic` 怪保持 0 词条/0 放大/0 光环。
  - **2 槽硬上限收口**：每名入选精英最多挂载 **`1 种族特质（内嵌 35% 血线变招）+ 1 通用词条`**，避免右键检视过载。仅入选精英应用 `unit.View.m_OriginalScale`（`1.12x–1.18x`）、轻量原版光环 VFX 与 1 行入战简报。
- **挂载形式、原生增益压制与边界护栏**：
  - 词条与种族特质均以可检视 `BlueprintFeature` 挂接，动态状态以临时 `BlueprintBuff` 呈现。
  - **临时增益压制（`UnitPartBuffSuppress`，已于 `2.7.0x` 代码核实）**：杂兵/精英驱散与【破法专注】挂载一个持续 `12–18s`（2–3 轮）且脱战即失效的定时 `BlueprintBuff` 组件，在其 `OnActivate` 调用 `unit.Ensure<UnitPartBuffSuppress>().PrepareForSuppression(targetBuffBlueprint)` + `ApplyChanges()`，在其 `OnDeactivate`（到期或脱战）调用 `PrepareForRelease(...)` + `ApplyChanges()`——原生自动恢复玩家 24h Buff（且与 `AI Control` 的 `BuffSuppression` 读取器完全兼容！）。
  - **触发边界护栏**：【坚韧护壁】仅在首次跌破 `60% HP` 触发；【受击叠怒】加 `0.8–1.0s` 内置叠层 CD；【元素适应甲壳】加单次/累计 `>= 3%` 最大 HP 阈值 + `3s` 切换 CD；【阵亡余烬】改为 `2.5s` 预警圈 → `6s` 燃烧地面 DOT 池且同场最多同时存在 `1` 个走位红圈；【法术反制者】6s CD。

### 4.2 Boss 动态转阶段状态机与防连跳修正版「阶段命匣」
- **纯逻辑状态机（`BossPhaseMachine`）**：数据驱动配置双轨 16 大重点 Boss（M3a 先做 5 场低/可控 Etude 耦合标杆战；M3b 在完成原版 Etude/变身锁血逆向审计后再推进巴风特/德斯卡里/阿瑞露及剩余 11 场）。每场配置有序 `PhaseDefinition(ThresholdPercent, PhaseId, CleansesSoftCc, ShieldDurationSec, NewBrainOrBonusActions, SummonPackId, BarkKey, FxAssetId)`，支持双 Boss 联动（斯汤顿 + 米娜戈）与正向红利触发（如水元素火伤【蒸汽融甲】）。
- **单次触发与 Etude 安全保护**：
  - 状态按 `(unit.UniqueId, PhaseId)` 记录在 `BossPhaseController`，已触发阶段绝不重入；进入 M3b 前对所有带过场变身/午夜箭矢的 Boss 显式校验原版 Etude 锁血点，确保绝不阻断主线推进。
- **即死技能保护（阶段命匣修正版）**：
  - 绝不向普通杂兵或精英新增多余的心灵/恐惧/即死免疫；
  - 对多阶段 Boss 在“命匣破阶模式（默认）”下拦截非最终阶段的致命/即死结算：直接扣减至下一阶段阈值血量强制破阶，奖励**击碎阶段护盾 + 清空当前 DR + `-4 AC`（2 轮）+ 打断当前施法**（**严禁降低 Boss 豁免！**），并触发 **1 轮（6s）破阶冷却 + 本场后续即死/硬控豁免递进 `+4`** 封堵 1 轮连破三阶漏洞；进入最终阶段或用户切换为“纯粹原版即死模式”时直接放行一发斩杀。

### 4.3 独立数值适配档位、可消耗心智韧性、透明战力诊断与开荒门控
- **冻结防御区 + 高配档「1 层心智韧性」**：`仅机制档` 保持三豁免/SR/接触 AC 额外补正为 `0`；`高配多 Mod 档` 同样不堆豁免墙，改为给高 CR 精英/Boss 附加 **1 层可消耗的【心智韧性】**（首次即死/硬控过豁免命中时消耗该层，降级为精神重创 + 1 轮踉跄），既防 51 Mod 开局 0.5s `Weird` 清屏又保证低 DC 法师能破层。
- **双态队伍战力评估（仅诊断与喂 AI，不做暗调换档）**：`LevelBaseline` 专管过时场次熔断；`PartyPowerSampler` 通过 `ModifiableValue.FilterIsNoTempBuff` 采样无 Buff 面板与人数供 UMM 面板透明展示（由玩家手动选档，砍掉后台自动换档）；`BuffedCombatCR` 仅写入 `SquadBlackboard` 驱动敌方魔力压制/驱散与战术判断。
- **开荒安全门控（`CampaignSafetyGatePolicy`）**：所有 T2/T3 运行时入口统一查询当前玩家等级、区域序章标记与实时有效参战人数（`ActivePartyCount`）：`Lv <= 2` 或序章常规战完全放行原版；`Lv 3–4` 仅温和避开 0 威胁召唤物；`ActivePartyCount < 4` 自动降级多精英与切后配额（支持 UMM 开关覆盖与护盾迷宫水元素独立试炼开关）。

---

## 5. Layer 2 & 3：T3 RTwP 混合决策引擎

### 5.1 为什么采用「双层混合架构」而非完全重写整个 AI？
完全替代全游戏几百种怪物的所有技能选择逻辑（像 `AI Control` 那样写 2.8 万行 `TacticalEngine.cs`）在面对复杂 DLC/Mod 怪和独特 Boss 技能时极易遗漏特性。因此本项目采用最稳健的**双层混合架构**：

```mermaid
sequenceDiagram
    participant Game as "AiBrainController.TickBrain(unit)"
    participant Guard as "TickBrainEnemyPatch"
    participant Dir as "RtwpEnemyDirector (错峰+2.5ms预算)"
    participant Ov as "RtwpTacticalOverrides (撤离/协同/防抖)"
    participant Native as "原版 AiBrainController + 自定义 Consideration"

    Game->>Guard: 每帧调用 TickBrain(unit)
    alt 玩家阵营 / 可控队友 / 己方召唤物
        Guard-->>Game: 直接放行 (return true), 零干预 FACC/WrathTactics
    else 敌方单位 (!IsPlayerFaction && !IsDirectlyControllable)
        Guard->>Dir: 检查相位偏移与当前帧时间预算
        alt 超出 2.5ms 预算 或 未到决策相位
            Dir-->>Game: 入待处理队列 / 保持当前指令 (return false)
        else 进入本轮敌方决策
            Dir->>Ov: 检查 RTwP 安全护栏 (IsGetUp/施法读条未生效/骑乘)
            alt 触发高优战术动作 (如施法者贴脸撤离 / 协同指令)
                Ov->>Game: 走 RunVerified 安全发令并记录冷却 (return false)
            else 常规技能与攻击决策
                Ov->>Native: 放行原版评分管线 (return true)
                Native->>Native: 运行自定义 Consideration + ScoreTarget 增强评分 (带锁敌滞回与黑板修正)
            end
        end
    end
```

### 5.2 RTwP 核心安全护栏与并发控制（吸收 Wrath Tactics 与 FACC 经验）
1. **阵营与控制权绝对隔离**：仅当 `!unit.IsPlayerFaction && !unit.IsDirectlyControllable && unit.IsInCombat` 时接入；玩家队友、宠物、被魅惑友军及己方召唤物一律零干预。
2. **10 相位错峰 + 2.5ms 帧预算**：`RtwpEnemyDirector` 为每个敌方单位计算固定相位偏移（0–0.45s），每次进入敌方决策周期时启用 `Stopwatch`，单帧累计耗时达到 `2.5ms` 后将剩余单位排入轮询队列下一帧继续，彻底杜绝爆兵场景掉帧。
3. **RTwP 动作防打断铁律**：
   - **起身与骑乘保护**：若 `unit.View?.IsGetUp == true` 或属于被骑乘坐骑，跳过当帧决策。
   - **未生效施法保护**：若 `unit.Commands.Raw` 中存在正在执行且尚未生效的 `UnitUseAbility`（`IsStarted && !IsActed`），**绝对禁止**发任何 Move 或新 Standard 指令，否则会因 Move↔Standard 槽位互锁直接吞掉法术。
   - **`RunVerified` 校验**：所有主动干预指令发出后立即检查 `unit.Commands.ContainsOrQueued(cmd)`；若被引擎静默丢弃则不进入冷却。
4. **锁敌滞回防抖与防遛狗（Anti-Jitter & Anti-Kite）**：
   - 在 `AiAction.ScoreTarget` Postfix 中，锁敌保护窗口（3–5 秒）的 `1.35x` 换目标门槛**仅对同距离档位内目标生效**；一旦原锁定目标拉远超出 `8m` 且 `2.5m` 贴身范围内存在可攻击的非炮灰目标，立即解除锁定允许就近转火，彻底防止玩家把追击近战当狗遛。
5. **施法者/远程安全撤离（AoO 死亡风险门控 + 防鬼畜 + 防引怪）**：
   - 触发前先做 **AoO 死亡风险评估**：若周围威胁范围内存在 `>= 2` 名高危近战（如带 `Outflank` 借机暴击链威胁）且自身无位移法术/隐身/高闪避手段，**禁止步行撤离**，改为原地防御施法或近身震退。
   - 风险可控且满足开荒门槛（`Lv >= 5` / 非序章）、未处于撤离冷却（默认 8 秒）和施法读条中，调用改编自 MIT `FleeGeometry` 的 9 向 XZ 扇形候选点，经 `ObstacleAnalyzer.TraceAlongNavmesh` 裁剪，并**过滤朝向 12m 内未入战友军群的方向（防引怪）**；若最优收益 `< 1m` 则放弃撤离。
6. **低 AC 脆皮法系保护阀**：小队黑板对同一低 AC 后排强制设定绕后刺客配额 `<= 1–2` 名，并在 `ScoreTarget` 中扣减穿过玩家前排的借机攻击（AoO）成本；锁定后排时通过 `CombatFeedback` 发出 1–2s 预警。

### 5.3 智力学习与小队共享黑板
- **实战观察者**：订阅 `RuleDealDamage`、`RuleSavingThrow`、`RuleSpellResistanceCheck`、`RuleDispelMagic` 的完成事件，记录每名玩家角色在当前战斗中实际展现的：物理命中难度（连续未命中推高隐含 AC 估计）、各类元素免疫/固定减伤（参考 `DamageObserver` 与 `TargetingPolicy.ObserveWeaponDamage` 思想）、高频豁免强弱项、当前活跃增益数量与平均伤害威胁。
- **智力映射**：参考 MIT `TargetingPolicy.KnowledgeChance(intValue, zeroAt, certainAt)`，低智野兽几乎只按近距与近期受击选目标；中等智力懂得避开高豁免与全免疫；高智施法者/恶魔领主直接共享全小队黑板情报。
- **小队黑板（0.5s 节流）**：按敌方 `CombatGroup` 缓存：
  - 最多同时贴身围攻同一名超远后排的近战人数配额（防止所有近战卡在狭窄走廊追一人）；
  - 标记“急需驱散目标（增益数 ≥ 阈值）”与“优先集火残血核心”，使辅助先手大驱散、后续单位衔接控场或爆发。

---

## 6. 构建、测试与验证方案

### 6.1 编译与工程配置
- **目标框架**：`net481`（`LangVersion=latest`），使用本地游戏 `Wrath_Data\Managed\` 引用及 NuGet 缓存 `E:\Program\Caches\NuGet\packages`。
- **私有成员访问**：优先通过 `BepInEx.AssemblyPublicizer.MSBuild`（与 `Wrath Tactics` 一致）或在局部使用缓存的 `AccessTools` 委托，禁止在热循环中反复反射查找。
- **故障隔离加载**：`Main.Load` 按 Harmony 补丁类逐一注册并包裹 `try/catch`；单个可选特性补丁异常时自动跳过并记录警告，并在 UMM 面板展示当前状态。

### 6.2 离线验证与实机验证体系
1. **xUnit 纯逻辑测试（`tests/WrathEnemyEvolution.Tests`）**：
   - 覆盖全部 `Core/` 模块：层阶/原型分类边界、双态战力评估（`PartyPowerEvaluator` 无 Buff 诊断与带 Buff 读数）、过时 $\Delta\text{CR}$ 熔断与 `CombatGroup` 职能多样性选拔、开荒门控与少人保护、风险与智力学习概率曲线、RTwP 同距锁敌滞回与拉远防遛狗解除、小队黑板配额分配、Move/Standard 槽位冲突矩阵、`FleeGeometry` 墙角死角与 AoO 死亡风险门控、Boss 多阶段与阶段命匣防连跳状态机（1 轮冷却+递进豁免）、精英 2 槽收口、受击/切属性 ICD 阈值与心智韧性。
2. **2.7.0x GUID 审计脚本（`scripts/audit-wc-guids.py`）**：
   - 每次修改提纯蓝图清单后验证所引用的原版 GUID 均真实存在于本地 `2.7.0x` 包内。
3. **实机 RTwP 压测与日志回放**：
   - 配合已装的 `RandomReinforcementsPerEncounter` + 多人高配队伍进行大混战测试；通过 UMM 面板里的 `PerfDiagnostics` 验证平均帧耗时与 P99 峰值耗时是否稳定控制在 `<= 2.5ms` 以内；核查游戏日志零 `Animation ... is done but not acted` 与零每帧异常刷屏。

---

## 7. 分阶段实施路线图（M1 → M3）

| 阶段 | 核心交付物 | 验收标准 |
|---|---|---|
| **M1：基础骨架 + 安全门控 + T2-A 提纯包 + T3-A/B 首版** | 1. `.sln` / `.csproj` / xUnit 测试与构建部署脚本<br>2. `scripts/audit-wc-guids.py` 验证 `2.7.0x` GUID<br>3. `BlueprintsCache.Load` 懒加载注入 + WorldCrawl 提纯敌人超魔/`AIActionSeries`（严守豁免/SR/接触AC 补正=0）<br>4. `CampaignSafetyGatePolicy`（序章休眠、`Lv 3-4` 温和、`<4` 人自适应）+ UMM 双语面板 + `PerfDiagnostics` + `RtwpEnemyDirector`（10 相位 + 2.5ms 预算）<br>5. T3-A（学习索敌 + 滞回防抖 + 低 AC 切后配额保护）与 T3-B（驱散/弱项豁免/聚怪/防重控 `Consideration`） | 启动耗时增加 `< 0.5s`；序章常规怪 0 干预；与 `AI Control`/`TTT`/`RandomReinforcementsPerEncounter` 共存无报错；xUnit 全绿；实机 RTwP 杂兵与法师会主动放新超魔动作、不再原地抽搐切目标或死磕无敌召唤物 |
| **M2：精英怪深度生态 + T3-C/D 协同撤离 + 增益压制与数值档位** | 1. T3-C 小队共享黑板（0.5s 节流、指挥官加成、集火/切后配额、先压制后控制）<br>2. T3-D 施法者带 **AoO 死亡风险门控**的 9 向 Navmesh 防引怪撤离 + 同距防抖防遛狗<br>3. T2-C 过时 `ΔCR` 熔断 + 组内相对梯队与职能多样性选拔 + 40% 概率/冷却头领晋升 + 2 槽硬上限收口（1 种族特质内嵌 35% 变招 + 1 通用词条）+ 视觉锚点<br>4. 原生 `UnitPartBuffSuppress` 临时增益压制（2–3 轮不毁 24h Buff）+ 高配档 1 层「心智韧性」+ 4 档独立数值滑条与透明诊断面板 | 精英右键简洁清晰（最多 2 新增槽）；普通/精英战不永久毁 24h Buff；诡影杀手可正常秒杀或破层；施法者贴脸不送 Outflank 借机链、撤离不引怪；帧耗时均值与 P99 达标 |
| **M3a / M3b：分批 Boss 演出（防 Etude 坏档）+ 10 处名场面精英精修与压测** | 1. **M3a（5 场低/可控 Etude 标杆战 + 修正版阶段命匣）**：护盾迷宫水元素（含火伤蒸汽融甲）、眷泽城召唤恶魔 Blightmaw、黑水百面、午夜荒墟欢愉黑暗、眷泽城斯汤顿&米娜戈双 Boss；阶段命匣（破盾/清 DR/`-4 AC`/打断 + 1 轮冷却 + 递进 `+4` 豁免）<br>2. **M3b（Etude 审计后扩展其余 11 战）**：先做原版过场锁血与变身 Etude 逆向审计，再交付巴风特、德斯卡里、阿瑞露三阶段及杰斯琳/纳巴苏/赞提尔/梅拉兹梅拉/可悲夸塞魔/科尔拉姆扎德/奥德帕什/阿瑞什卡加尔/梅菲斯特<br>3. Act 1–6 10 处名场面精英定向调优 + 6 组黄金验收关卡压测与发布打包脚本 | 5 场 M3a 标杆战零卡剧情、零连跳破阶漏洞；M3b 完整兼容过场变身与午夜箭矢；6 组黄金关卡全覆盖；输出可复现测试报告与首个测试发行包 |
