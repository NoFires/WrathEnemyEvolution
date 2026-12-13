using System;

namespace WrathEnemyEvolution.Core
{
    public enum QuasitMischiefPrank
    {
        GigglingShrink = 0,
        FoolsSpark = 1,
        BoastfulTaunt = 2
    }

    public enum ShadowHuntFoilReason
    {
        None = 0,
        AllyGuardWithin3m = 1,
        LineOfSightBroken = 2,
        BossIncapacitated = 3
    }

    public readonly struct QuasitMischiefRoll
    {
        public QuasitMischiefRoll(
            QuasitMischiefPrank prank,
            int waveIndex,
            int energyType,
            int selfAcPenalty,
            float selfExposedSeconds,
            float shrinkDurationSeconds,
            float disorientStaggerSeconds,
            bool halfDamagePop,
            string warningCn,
            string warningEn,
            string resolveBarkCn,
            string resolveBarkEn,
            string logCn,
            string logEn)
        {
            Prank = prank;
            WaveIndex = waveIndex;
            EnergyType = energyType;
            SelfAcPenalty = selfAcPenalty;
            SelfExposedSeconds = selfExposedSeconds;
            ShrinkDurationSeconds = shrinkDurationSeconds;
            DisorientStaggerSeconds = disorientStaggerSeconds;
            HalfDamagePop = halfDamagePop;
            WarningCn = warningCn ?? string.Empty;
            WarningEn = warningEn ?? string.Empty;
            ResolveBarkCn = resolveBarkCn ?? string.Empty;
            ResolveBarkEn = resolveBarkEn ?? string.Empty;
            LogCn = logCn ?? string.Empty;
            LogEn = logEn ?? string.Empty;
        }

        public QuasitMischiefPrank Prank { get; }
        public int WaveIndex { get; }
        public int EnergyType { get; }
        public int SelfAcPenalty { get; }
        public float SelfExposedSeconds { get; }
        public float ShrinkDurationSeconds { get; }
        public float DisorientStaggerSeconds { get; }
        public bool HalfDamagePop { get; }
        public string WarningCn { get; }
        public string WarningEn { get; }
        public string ResolveBarkCn { get; }
        public string ResolveBarkEn { get; }
        public string LogCn { get; }
        public string LogEn { get; }
    }

    public readonly struct ShadowMantleDisruptionResult
    {
        public ShadowMantleDisruptionResult(
            bool triggered,
            ShadowHuntFoilReason reason,
            int acPenalty,
            float durationSeconds,
            string barkCn,
            string barkEn,
            string logCn,
            string logEn,
            string payoffDetailCn,
            string payoffDetailEn)
        {
            Triggered = triggered;
            Reason = reason;
            AcPenalty = acPenalty;
            SavePenalty = 0;
            DurationSeconds = durationSeconds;
            BarkCn = barkCn ?? string.Empty;
            BarkEn = barkEn ?? string.Empty;
            LogCn = logCn ?? string.Empty;
            LogEn = logEn ?? string.Empty;
            PayoffDetailCn = payoffDetailCn ?? string.Empty;
            PayoffDetailEn = payoffDetailEn ?? string.Empty;
        }

        public bool Triggered { get; }
        public ShadowHuntFoilReason Reason { get; }
        public int AcPenalty { get; }
        public int SavePenalty { get; }
        public float DurationSeconds { get; }
        public string BarkCn { get; }
        public string BarkEn { get; }
        public string LogCn { get; }
        public string LogEn { get; }
        public string PayoffDetailCn { get; }
        public string PayoffDetailEn { get; }
    }

    public readonly struct ElementalCounterplayFeedback
    {
        public ElementalCounterplayFeedback(
            BossId bossId,
            bool interruptedActiveAbility,
            int disarmedGuardCount,
            float windowSeconds,
            int acPenalty,
            string barkCn,
            string barkEn,
            string logCn,
            string logEn,
            string payoffDetailCn,
            string payoffDetailEn)
        {
            BossId = bossId;
            InterruptedActiveAbility = interruptedActiveAbility;
            DisarmedGuardCount = disarmedGuardCount;
            WindowSeconds = windowSeconds;
            AcPenalty = acPenalty;
            SavePenalty = 0;
            BarkCn = barkCn ?? string.Empty;
            BarkEn = barkEn ?? string.Empty;
            LogCn = logCn ?? string.Empty;
            LogEn = logEn ?? string.Empty;
            PayoffDetailCn = payoffDetailCn ?? string.Empty;
            PayoffDetailEn = payoffDetailEn ?? string.Empty;
        }

        public BossId BossId { get; }
        public bool InterruptedActiveAbility { get; }
        public int DisarmedGuardCount { get; }
        public float WindowSeconds { get; }
        public int AcPenalty { get; }
        public int SavePenalty { get; }
        public string BarkCn { get; }
        public string BarkEn { get; }
        public string LogCn { get; }
        public string LogEn { get; }
        public string PayoffDetailCn { get; }
        public string PayoffDetailEn { get; }
    }

    public readonly struct XanthirSwarmStepFeedback
    {
        public XanthirSwarmStepFeedback(
            bool dispersed,
            int firstEnergyType,
            int? secondEnergyType,
            int acPenalty,
            float exposedSeconds,
            string barkCn,
            string barkEn,
            string logCn,
            string logEn,
            string payoffDetailCn,
            string payoffDetailEn)
        {
            Dispersed = dispersed;
            FirstEnergyType = firstEnergyType;
            SecondEnergyType = secondEnergyType;
            AcPenalty = acPenalty;
            SavePenalty = 0;
            ExposedSeconds = exposedSeconds;
            BarkCn = barkCn ?? string.Empty;
            BarkEn = barkEn ?? string.Empty;
            LogCn = logCn ?? string.Empty;
            LogEn = logEn ?? string.Empty;
            PayoffDetailCn = payoffDetailCn ?? string.Empty;
            PayoffDetailEn = payoffDetailEn ?? string.Empty;
        }

        public bool Dispersed { get; }
        public int FirstEnergyType { get; }
        public int? SecondEnergyType { get; }
        public int AcPenalty { get; }
        public int SavePenalty { get; }
        public float ExposedSeconds { get; }
        public string BarkCn { get; }
        public string BarkEn { get; }
        public string LogCn { get; }
        public string LogEn { get; }
        public string PayoffDetailCn { get; }
        public string PayoffDetailEn { get; }
    }

    public readonly struct DrezenDuoReaction
    {
        public DrezenDuoReaction(
            bool valid,
            BossId reactingBoss,
            bool partnerDefeated,
            int attackBonus,
            int damageBonus,
            int speedBonus,
            int naturalArmorBonus,
            int acPenalty,
            string barkCn,
            string barkEn,
            string logCn,
            string logEn,
            string battleReportCn,
            string battleReportEn)
        {
            Valid = valid;
            ReactingBoss = reactingBoss;
            PartnerDefeated = partnerDefeated;
            AttackBonus = attackBonus;
            DamageBonus = damageBonus;
            SpeedBonus = speedBonus;
            NaturalArmorBonus = naturalArmorBonus;
            AcPenalty = acPenalty;
            SavePenalty = 0;
            SaveBonus = 0;
            BarkCn = barkCn ?? string.Empty;
            BarkEn = barkEn ?? string.Empty;
            LogCn = logCn ?? string.Empty;
            LogEn = logEn ?? string.Empty;
            BattleReportCn = battleReportCn ?? string.Empty;
            BattleReportEn = battleReportEn ?? string.Empty;
        }

        public bool Valid { get; }
        public BossId ReactingBoss { get; }
        public bool PartnerDefeated { get; }
        public int AttackBonus { get; }
        public int DamageBonus { get; }
        public int SpeedBonus { get; }
        public int NaturalArmorBonus { get; }
        public int AcPenalty { get; }
        public int SavePenalty { get; }
        public int SaveBonus { get; }
        public string BarkCn { get; }
        public string BarkEn { get; }
        public string LogCn { get; }
        public string LogEn { get; }
        public string BattleReportCn { get; }
        public string BattleReportEn { get; }
    }

    public readonly struct WaveTelegraphLabel
    {
        public WaveTelegraphLabel(
            int waveNumber,
            int totalWaves,
            int remainingAfterCurrent,
            bool isMultiWave,
            string badgeCn,
            string badgeEn,
            string rhythmHintCn,
            string rhythmHintEn)
        {
            WaveNumber = waveNumber;
            TotalWaves = totalWaves;
            RemainingAfterCurrent = remainingAfterCurrent;
            IsMultiWave = isMultiWave;
            BadgeCn = badgeCn ?? string.Empty;
            BadgeEn = badgeEn ?? string.Empty;
            RhythmHintCn = rhythmHintCn ?? string.Empty;
            RhythmHintEn = rhythmHintEn ?? string.Empty;
        }

        public int WaveNumber { get; }
        public int TotalWaves { get; }
        public int RemainingAfterCurrent { get; }
        public bool IsMultiWave { get; }
        public string BadgeCn { get; }
        public string BadgeEn { get; }
        public string RhythmHintCn { get; }
        public string RhythmHintEn { get; }
    }

    public readonly struct WaveInterruptFeedback
    {
        public WaveInterruptFeedback(
            BossId bossId,
            int interruptedWaveNumber,
            int totalWaves,
            int cancelledFollowUpWaves,
            int cancelledTotalWaves,
            bool isMultiWaveClutch,
            bool appliesQuasitSelfBacklash,
            string barkCn,
            string barkEn,
            string logCn,
            string logEn,
            string payoffDetailCn,
            string payoffDetailEn)
        {
            BossId = bossId;
            InterruptedWaveNumber = interruptedWaveNumber;
            TotalWaves = totalWaves;
            CancelledFollowUpWaves = cancelledFollowUpWaves;
            CancelledTotalWaves = cancelledTotalWaves;
            IsMultiWaveClutch = isMultiWaveClutch;
            AppliesQuasitSelfBacklash = appliesQuasitSelfBacklash;
            BarkCn = barkCn ?? string.Empty;
            BarkEn = barkEn ?? string.Empty;
            LogCn = logCn ?? string.Empty;
            LogEn = logEn ?? string.Empty;
            PayoffDetailCn = payoffDetailCn ?? string.Empty;
            PayoffDetailEn = payoffDetailEn ?? string.Empty;
        }

        public BossId BossId { get; }
        public int InterruptedWaveNumber { get; }
        public int TotalWaves { get; }
        public int CancelledFollowUpWaves { get; }
        public int CancelledTotalWaves { get; }
        public bool IsMultiWaveClutch { get; }
        public bool AppliesQuasitSelfBacklash { get; }
        public string BarkCn { get; }
        public string BarkEn { get; }
        public string LogCn { get; }
        public string LogEn { get; }
        public string PayoffDetailCn { get; }
        public string PayoffDetailEn { get; }
    }

    /// <summary>
    /// Pure, engine-free boss encounter flavor rules, deterministic prank roulette,
    /// elemental/duo counterplay feedback, and multi-wave rhythm messaging.
    /// Enforces Redline A: zero passive Save, SR, or Touch-AC modifiers.
    /// </summary>
    public static class BossFlavorPolicy
    {
        public const int QuasitBoastAcPenalty = -3;
        public const float QuasitBoastExposedSeconds = 6.0f;
        public const float QuasitShrinkDurationSeconds = 6.0f;
        public const float QuasitShrinkStaggerSeconds = 3.0f;
        public const int ShadowMantleDisruptedAcPenalty = -4;
        public const float ShadowMantleDisruptedSeconds = 12.0f;
        public const int XanthirSwarmDispersedAcPenalty = -4;
        public const float XanthirSwarmDispersedSeconds = 12.0f;
        public const int WaterElementalSteamMeltAcPenalty = -4;
        public const int HundredFaceOverloadAcPenalty = -6;
        public const int FallenOathAttackBonus = 2;
        public const int FallenOathDamageBonus = 4;
        public const int FallenOathSpeedBonus = 15;
        public const int FallenOathRecklessAcPenalty = -2;
        public const int AbyssalDespairNaturalArmorBonus = 3;
        public const int AbyssalDespairSpeedBonus = 15;

        public static string FormatEnergyName(int energyType, bool zh)
        {
            return energyType switch
            {
                0 => zh ? "火焰" : "Fire",
                1 => zh ? "寒冷" : "Cold",
                2 => zh ? "音波" : "Sonic",
                3 => zh ? "闪电" : "Electricity",
                4 => zh ? "强酸" : "Acid",
                5 => zh ? "负能量" : "Negative Energy",
                6 => zh ? "正能量" : "Positive Energy",
                7 => zh ? "神圣" : "Holy",
                8 => zh ? "邪恶" : "Unholy",
                9 => zh ? "神力" : "Divine",
                10 => zh ? "魔法" : "Magic",
                _ => zh ? "元素" : "Element"
            };
        }

        public static QuasitMischiefRoll RollQuasitMischief(string encounterSeed, int waveIndex)
        {
            uint hash = ComputeFnv1a32(encounterSeed ?? string.Empty);
            int safeWaveIndex = waveIndex < 0 ? 0 : waveIndex;
            int first = (int)(hash % 3u);
            int step = (int)(1u + ((hash >> 8) % 2u));
            var prank = (QuasitMischiefPrank)((first + (safeWaveIndex % 3) * step) % 3);

            switch (prank)
            {
                case QuasitMischiefPrank.GigglingShrink:
                    return new QuasitMischiefRoll(
                        prank: QuasitMischiefPrank.GigglingShrink,
                        waveIndex: safeWaveIndex,
                        energyType: -1,
                        selfAcPenalty: 0,
                        selfExposedSeconds: 0f,
                        shrinkDurationSeconds: QuasitShrinkDurationSeconds,
                        disorientStaggerSeconds: QuasitShrinkStaggerSeconds,
                        halfDamagePop: false,
                        warningCn: "嘿嘿，把你们全变小踩扁！",
                        warningEn: "Hehehe, shrink down to my size!",
                        resolveBarkCn: "哈哈！看你缩成小豆丁还怎么打！",
                        resolveBarkEn: "Haha! Try swinging now, tiny mortal!",
                        logCn: "可悲夸塞魔施展「咯咯缩小术」：范围内目标踉跄 3 秒，且非骑乘目标体型缩小 1 级持续 6 秒！",
                        logEn: "Pathetic Quasit triggers Giggling Shrink: targets in range are Staggered for 3s and unmounted targets shrink 1 size category for 6s!");

                case QuasitMischiefPrank.FoolsSpark:
                {
                    int sparkEnergy = (int)(((hash >> 16) + (uint)safeWaveIndex) % 4u);
                    string elemCn = FormatEnergyName(sparkEnergy, zh: true);
                    string elemEn = FormatEnergyName(sparkEnergy, zh: false);
                    return new QuasitMischiefRoll(
                        prank: QuasitMischiefPrank.FoolsSpark,
                        waveIndex: safeWaveIndex,
                        energyType: sparkEnergy,
                        selfAcPenalty: 0,
                        selfExposedSeconds: 0f,
                        shrinkDurationSeconds: 0f,
                        disorientStaggerSeconds: 0f,
                        halfDamagePop: false,
                        warningCn: $"猜猜这是哪张牌？{elemCn}火花来咯！",
                        warningEn: $"Guess which spark I picked? {elemEn} Spark incoming!",
                        resolveBarkCn: $"砰！吃我一发乱炖{elemCn}火花！",
                        resolveBarkEn: $"Boom! Catch my wild {elemEn} spark!",
                        logCn: $"可悲夸塞魔掷出「愚人火花（{elemCn}）」：在预警区引爆随机{elemCn}元素爆炸！",
                        logEn: $"Pathetic Quasit triggers Fool's Spark ({elemEn}): detonating a chaotic {elemEn} blast in the telegraph!");
                }

                default:
                    return new QuasitMischiefRoll(
                        prank: QuasitMischiefPrank.BoastfulTaunt,
                        waveIndex: safeWaveIndex,
                        energyType: 2,
                        selfAcPenalty: QuasitBoastAcPenalty,
                        selfExposedSeconds: QuasitBoastExposedSeconds,
                        shrinkDurationSeconds: 0f,
                        disorientStaggerSeconds: 0f,
                        halfDamagePop: true,
                        warningCn: "看好了！伟大夸塞魔的终极绝招——先摆个帅气姿势！",
                        warningEn: "Behold the Mighty Quasit's ultimate move—first, strike a pose!",
                        resolveBarkCn: "本大爷天下无敌——哎呀，别趁我摆姿势打我！",
                        resolveBarkEn: "I am invincible—hey, stop hitting me while I gloat!",
                        logCn: $"可悲夸塞魔发动「得意忘形嘲讽」：仅造成半额音波震荡，因炫耀露出破绽（自身 AC {QuasitBoastAcPenalty}，持续 6 秒，趁机集火可触发破局奖励）！",
                        logEn: $"Pathetic Quasit triggers Boastful Taunt: deals only a half-damage sonic pop and leaves itself wide open ({QuasitBoastAcPenalty} AC for 6s — punish it for a counterplay payoff)!");
            }
        }

        public static (string BarkCn, string BarkEn, string DetailCn, string DetailEn) GetQuasitBoastPunishFeedback()
        {
            return (
                "哎哟！话还没说完怎么就打脸！",
                "Ow! You hit me right in the middle of my monologue!",
                "打断夸塞魔得意炫耀，趁其露出破绽狠狠教训！",
                "Punished the Pathetic Quasit mid-boast during its exposed window!"
            );
        }

        public static ShadowMantleDisruptionResult EvaluateShadowHuntFoil(
            ShadowHuntFoilReason reason,
            bool bossFighting,
            bool markAlive)
        {
            bool validReason = reason >= ShadowHuntFoilReason.AllyGuardWithin3m
                && reason <= ShadowHuntFoilReason.BossIncapacitated;
            if (!bossFighting || !markAlive || !validReason)
            {
                return new ShadowMantleDisruptionResult(
                    triggered: false,
                    reason: reason,
                    acPenalty: 0,
                    durationSeconds: 0f,
                    barkCn: string.Empty,
                    barkEn: string.Empty,
                    logCn: string.Empty,
                    logEn: string.Empty,
                    payoffDetailCn: string.Empty,
                    payoffDetailEn: string.Empty);
            }

            switch (reason)
            {
                case ShadowHuntFoilReason.AllyGuardWithin3m:
                    return new ShadowMantleDisruptionResult(
                        triggered: true,
                        reason: reason,
                        acPenalty: ShadowMantleDisruptedAcPenalty,
                        durationSeconds: ShadowMantleDisruptedSeconds,
                        barkCn: $"队友驰援！猎手失势（AC {ShadowMantleDisruptedAcPenalty}）",
                        barkEn: $"Ally guard held! Shadow Mantle Disrupted ({ShadowMantleDisruptedAcPenalty} AC)",
                        logCn: $"欢愉黑暗的暗影狩猎被 3 米内队友护卫挫败！猎手失势：暗影斗篷动摇，AC {ShadowMantleDisruptedAcPenalty}，持续 12 秒（三豁免不变）。",
                        logEn: $"Playful Darkness's Shadow Hunt was foiled by an ally guarding within 3m! Shadow Mantle Disrupted: {ShadowMantleDisruptedAcPenalty} AC for 12s (saves unchanged).",
                        payoffDetailCn: $"队友 3 米内成功护卫猎物，猎手失势（AC {ShadowMantleDisruptedAcPenalty}，12 秒）",
                        payoffDetailEn: $"Ally guarded the mark within 3m — Shadow Mantle Disrupted ({ShadowMantleDisruptedAcPenalty} AC, 12s)");

                case ShadowHuntFoilReason.LineOfSightBroken:
                    return new ShadowMantleDisruptionResult(
                        triggered: true,
                        reason: reason,
                        acPenalty: ShadowMantleDisruptedAcPenalty,
                        durationSeconds: ShadowMantleDisruptedSeconds,
                        barkCn: $"切断视线！猎手失势（AC {ShadowMantleDisruptedAcPenalty}）",
                        barkEn: $"Sight broken! Shadow Mantle Disrupted ({ShadowMantleDisruptedAcPenalty} AC)",
                        logCn: $"猎物成功脱离欢愉黑暗视线，暗影狩猎落空！猎手失势：暗影斗篷动摇，AC {ShadowMantleDisruptedAcPenalty}，持续 12 秒（三豁免不变）。",
                        logEn: $"The marked target broke line of sight, foiling Shadow Hunt! Shadow Mantle Disrupted: {ShadowMantleDisruptedAcPenalty} AC for 12s (saves unchanged).",
                        payoffDetailCn: $"切断暗影猎手视线，猎手失势（AC {ShadowMantleDisruptedAcPenalty}，12 秒）",
                        payoffDetailEn: $"Broke line of sight on Shadow Hunt — Shadow Mantle Disrupted ({ShadowMantleDisruptedAcPenalty} AC, 12s)");

                default:
                    return new ShadowMantleDisruptionResult(
                        triggered: true,
                        reason: reason,
                        acPenalty: ShadowMantleDisruptedAcPenalty,
                        durationSeconds: ShadowMantleDisruptedSeconds,
                        barkCn: $"强控阻猎！猎手失势（AC {ShadowMantleDisruptedAcPenalty}）",
                        barkEn: $"Hunter disabled! Shadow Mantle Disrupted ({ShadowMantleDisruptedAcPenalty} AC)",
                        logCn: $"欢愉黑暗在追猎期间被控制打断！猎手失势：暗影斗篷动摇，AC {ShadowMantleDisruptedAcPenalty}，持续 12 秒（三豁免不变）。",
                        logEn: $"Playful Darkness was incapacitated mid-hunt! Shadow Mantle Disrupted: {ShadowMantleDisruptedAcPenalty} AC for 12s (saves unchanged).",
                        payoffDetailCn: $"控制打断暗影狩猎，猎手失势（AC {ShadowMantleDisruptedAcPenalty}，12 秒）",
                        payoffDetailEn: $"Incapacitated Playful Darkness mid-hunt — Shadow Mantle Disrupted ({ShadowMantleDisruptedAcPenalty} AC, 12s)");
            }
        }

        public static ElementalCounterplayFeedback BuildWaterElementalSteamFeedback(
            bool interruptedActiveTide,
            float windowSeconds)
        {
            float safeWindow = SanitizePositiveFloat(windowSeconds, 12f);
            string secText = FormatSeconds(safeWindow);

            if (interruptedActiveTide)
            {
                return new ElementalCounterplayFeedback(
                    bossId: BossId.WaterElemental,
                    interruptedActiveAbility: true,
                    disarmedGuardCount: 0,
                    windowSeconds: safeWindow,
                    acPenalty: WaterElementalSteamMeltAcPenalty,
                    barkCn: $"炽焰蒸干极寒潮汐！蒸汽融甲（AC {WaterElementalSteamMeltAcPenalty}）",
                    barkEn: $"Fire vaporized Frost Tide! Steam Armor Melt ({WaterElementalSteamMeltAcPenalty} AC)",
                    logCn: $"火焰伤害直接蒸发大型水元素的极寒潮汐蓄力！蒸汽融甲生效：AC {WaterElementalSteamMeltAcPenalty}，持续 {secText} 秒（三豁免不变）。",
                    logEn: $"Fire damage vaporized Large Water Elemental's active Frost Tide! Steam Armor Melt active: {WaterElementalSteamMeltAcPenalty} AC for {secText}s (saves unchanged).",
                    payoffDetailCn: $"火焰蒸发极寒潮汐，蒸汽融甲 AC {WaterElementalSteamMeltAcPenalty}（{secText} 秒）",
                    payoffDetailEn: $"Fire vaporized Frost Tide — Steam Armor Melt {WaterElementalSteamMeltAcPenalty} AC ({secText}s)");
            }

            return new ElementalCounterplayFeedback(
                bossId: BossId.WaterElemental,
                interruptedActiveAbility: false,
                disarmedGuardCount: 0,
                windowSeconds: safeWindow,
                acPenalty: WaterElementalSteamMeltAcPenalty,
                barkCn: $"蒸汽融甲！冰壳剥离并压制潮汐（AC {WaterElementalSteamMeltAcPenalty}）",
                barkEn: $"Steam Armor Melt! Ice shell stripped & tide suppressed ({WaterElementalSteamMeltAcPenalty} AC)",
                logCn: $"火焰提前融化大型水元素的冰霜护甲并压制极寒潮汐！蒸汽融甲生效：AC {WaterElementalSteamMeltAcPenalty}，持续 {secText} 秒（三豁免不变）。",
                logEn: $"Fire melted Large Water Elemental's icy shell early and suppressed Frost Tide! Steam Armor Melt active: {WaterElementalSteamMeltAcPenalty} AC for {secText}s (saves unchanged).",
                payoffDetailCn: $"提前火焰融甲并压制潮汐，AC {WaterElementalSteamMeltAcPenalty}（{secText} 秒）",
                payoffDetailEn: $"Early fire melt stripped armor & suppressed Frost Tide ({WaterElementalSteamMeltAcPenalty} AC, {secText}s)");
        }

        public static ElementalCounterplayFeedback BuildHundredFaceOverloadFeedback(
            bool interruptedCoreDischarge,
            int disarmedGuardBuffCount,
            float lockedWindowSeconds)
        {
            int safeGuards = disarmedGuardBuffCount < 0 ? 0 : disarmedGuardBuffCount;
            float safeWindow = SanitizePositiveFloat(lockedWindowSeconds, 10f);
            string secText = FormatSeconds(safeWindow);
            string guardBarkCn = safeGuards > 0 ? $" · 解除 {safeGuards} 护卫强化" : string.Empty;
            string guardBarkEn = safeGuards > 0 ? $" · {safeGuards} guard(s) disarmed" : string.Empty;
            string guardLogCn = safeGuards > 0 ? $"并解除 {safeGuards} 名护卫战吼强化，" : string.Empty;
            string guardLogEn = safeGuards > 0 ? $" and disarmed {safeGuards} guard buff(s)," : string.Empty;

            if (interruptedCoreDischarge)
            {
                return new ElementalCounterplayFeedback(
                    bossId: BossId.HundredFaces,
                    interruptedActiveAbility: true,
                    disarmedGuardCount: safeGuards,
                    windowSeconds: safeWindow,
                    acPenalty: HundredFaceOverloadAcPenalty,
                    barkCn: $"核心放电短路！AC {HundredFaceOverloadAcPenalty} · 链闪封锁 {secText} 秒{guardBarkCn}",
                    barkEn: $"Core Discharge shorted! {HundredFaceOverloadAcPenalty} AC · Chain Lightning locked {secText}s{guardBarkEn}",
                    logCn: $"闪电过载直接打断百面法师的核心放电，{guardLogCn}核心瘫痪（AC {HundredFaceOverloadAcPenalty}），链状闪电封锁 {secText} 秒（三豁免不变）。",
                    logEn: $"Electricity overloaded and interrupted Hundred-Face's Core Discharge{guardLogEn} exposing the core ({HundredFaceOverloadAcPenalty} AC) and locking Chain Lightning for {secText}s (saves unchanged).",
                    payoffDetailCn: safeGuards > 0
                        ? $"打断核心放电并解除 {safeGuards} 名护卫强化，链状闪电封锁 {secText} 秒（AC {HundredFaceOverloadAcPenalty}）"
                        : $"打断核心放电，链状闪电封锁 {secText} 秒（AC {HundredFaceOverloadAcPenalty}）",
                    payoffDetailEn: safeGuards > 0
                        ? $"Interrupted Core Discharge, disarmed {safeGuards} guard buff(s), Chain Lightning locked {secText}s ({HundredFaceOverloadAcPenalty} AC)"
                        : $"Interrupted Core Discharge, Chain Lightning locked {secText}s ({HundredFaceOverloadAcPenalty} AC)");
            }

            return new ElementalCounterplayFeedback(
                bossId: BossId.HundredFaces,
                interruptedActiveAbility: false,
                disarmedGuardCount: safeGuards,
                windowSeconds: safeWindow,
                acPenalty: HundredFaceOverloadAcPenalty,
                barkCn: $"奥术核心过载！AC {HundredFaceOverloadAcPenalty} · 链闪封锁 {secText} 秒{guardBarkCn}",
                barkEn: $"Arcane Core Overloaded! {HundredFaceOverloadAcPenalty} AC · Chain Lightning locked {secText}s{guardBarkEn}",
                logCn: $"闪电击穿百面法师的奥术核心，{guardLogCn}核心过载（AC {HundredFaceOverloadAcPenalty}），链状闪电封锁 {secText} 秒（三豁免不变）。",
                logEn: $"Electricity overloaded Hundred-Face's arcane core{guardLogEn} exposing it ({HundredFaceOverloadAcPenalty} AC) and locking Chain Lightning for {secText}s (saves unchanged).",
                payoffDetailCn: safeGuards > 0
                    ? $"核心过载并解除 {safeGuards} 名护卫强化，链状闪电封锁 {secText} 秒（AC {HundredFaceOverloadAcPenalty}）"
                    : $"核心过载，链状闪电封锁 {secText} 秒（AC {HundredFaceOverloadAcPenalty}）",
                payoffDetailEn: safeGuards > 0
                    ? $"Overloaded core, disarmed {safeGuards} guard buff(s), Chain Lightning locked {secText}s ({HundredFaceOverloadAcPenalty} AC)"
                    : $"Overloaded core, Chain Lightning locked {secText}s ({HundredFaceOverloadAcPenalty} AC)");
        }

        public static XanthirSwarmStepFeedback BuildXanthirSwarmStepFeedback(
            int firstEnergyType,
            int? secondEnergyType)
        {
            string elem1Cn = FormatEnergyName(firstEnergyType, zh: true);
            string elem1En = FormatEnergyName(firstEnergyType, zh: false);

            if (!secondEnergyType.HasValue || secondEnergyType.Value == firstEnergyType)
            {
                return new XanthirSwarmStepFeedback(
                    dispersed: false,
                    firstEnergyType: firstEnergyType,
                    secondEnergyType: null,
                    acPenalty: 0,
                    exposedSeconds: 0f,
                    barkCn: $"虫群解构 1/2：已记录{elem1Cn}，再补一种其他元素！",
                    barkEn: $"Swarm Disruption 1/2: {elem1En} logged — hit with a second element!",
                    logCn: $"赞提尔·旺虫群解构进度 1/2：已记录{elem1Cn}伤害，预警结束前补击任意第二种不同元素即可驱散虫群！",
                    logEn: $"Xanthir Vang Swarm Disruption 1/2: {elem1En} damage logged — strike with any different second element before the warning ends to disperse the swarm!",
                    payoffDetailCn: string.Empty,
                    payoffDetailEn: string.Empty);
            }

            string elem2Cn = FormatEnergyName(secondEnergyType.Value, zh: true);
            string elem2En = FormatEnergyName(secondEnergyType.Value, zh: false);

            return new XanthirSwarmStepFeedback(
                dispersed: true,
                firstEnergyType: firstEnergyType,
                secondEnergyType: secondEnergyType,
                acPenalty: XanthirSwarmDispersedAcPenalty,
                exposedSeconds: XanthirSwarmDispersedSeconds,
                barkCn: $"{elem1Cn}+{elem2Cn}双元素破群！本体暴露（AC {XanthirSwarmDispersedAcPenalty}）",
                barkEn: $"{elem1En} + {elem2En} dispersed the swarm! Host exposed ({XanthirSwarmDispersedAcPenalty} AC)",
                logCn: $"双元素冲击（{elem1Cn} + {elem2Cn}）彻底驱散赞提尔·旺的虫群！本体暴露：AC {XanthirSwarmDispersedAcPenalty}，持续 12 秒（三豁免不变）。",
                logEn: $"Dual-element combo ({elem1En} + {elem2En}) dispersed Xanthir Vang's swarm! Host exposed: {XanthirSwarmDispersedAcPenalty} AC for 12s (saves unchanged).",
                payoffDetailCn: $"{elem1Cn} + {elem2Cn} 双元素驱散虫群，本体暴露（AC {XanthirSwarmDispersedAcPenalty}，12 秒）",
                payoffDetailEn: $"{elem1En} + {elem2En} dispersed Xanthir's swarm — exposed ({XanthirSwarmDispersedAcPenalty} AC, 12s)");
        }

        public static DrezenDuoReaction BuildDrezenDuoReaction(BossId reactingBoss, bool partnerDefeated)
        {
            if (reactingBoss == BossId.StauntonVane)
            {
                if (partnerDefeated)
                {
                    return new DrezenDuoReaction(
                        valid: true,
                        reactingBoss: BossId.StauntonVane,
                        partnerDefeated: true,
                        attackBonus: FallenOathAttackBonus,
                        damageBonus: FallenOathDamageBonus,
                        speedBonus: FallenOathSpeedBonus,
                        naturalArmorBonus: 0,
                        acPenalty: FallenOathRecklessAcPenalty,
                        barkCn: $"米娜戈倒下了！堕落圣誓孤注一掷（舍防 AC {FallenOathRecklessAcPenalty}）",
                        barkEn: $"Minagho has fallen! Fallen Oath reckless assault ({FallenOathRecklessAcPenalty} AC)",
                        logCn: $"米娜戈已倒下，斯汤顿·瓦恩燃起「堕落圣誓」全力狂攻：攻击 +{FallenOathAttackBonus}、伤害 +{FallenOathDamageBonus}、移速 +{FallenOathSpeedBonus}，但舍弃防御露出破绽（AC {FallenOathRecklessAcPenalty}，三豁免不变）！",
                        logEn: $"With Minagho defeated, Staunton Vhane unleashes his Fallen Oath: +{FallenOathAttackBonus} AB, +{FallenOathDamageBonus} DMG, +{FallenOathSpeedBonus} Speed, exposing a Reckless Opening ({FallenOathRecklessAcPenalty} AC; saves unchanged)!",
                        battleReportCn: $"堕落圣誓（米娜戈已败）：+{FallenOathAttackBonus} 命中/+{FallenOathDamageBonus} 伤害/+{FallenOathSpeedBonus} 移速，舍防破绽 AC {FallenOathRecklessAcPenalty}，趁机集火击杀。",
                        battleReportEn: $"Fallen Oath (Minagho defeated): +{FallenOathAttackBonus} AB/+{FallenOathDamageBonus} DMG/+{FallenOathSpeedBonus} Speed, Reckless Opening {FallenOathRecklessAcPenalty} AC — focus him down.");
                }

                return new DrezenDuoReaction(
                    valid: true,
                    reactingBoss: BossId.StauntonVane,
                    partnerDefeated: false,
                    attackBonus: FallenOathAttackBonus,
                    damageBonus: FallenOathDamageBonus,
                    speedBonus: FallenOathSpeedBonus,
                    naturalArmorBonus: 0,
                    acPenalty: FallenOathRecklessAcPenalty,
                    barkCn: $"休想动米娜戈！堕落圣誓强攻（舍防 AC {FallenOathRecklessAcPenalty}）",
                    barkEn: $"Hands off Minagho! Fallen Oath reckless surge ({FallenOathRecklessAcPenalty} AC)",
                    logCn: $"米娜戈受压，斯汤顿·瓦恩触发「堕落圣誓」狂攻护花：攻击 +{FallenOathAttackBonus}、伤害 +{FallenOathDamageBonus}、移速 +{FallenOathSpeedBonus}，同时舍防暴露破绽（AC {FallenOathRecklessAcPenalty}，三豁免不变）！",
                    logEn: $"Seeing Minagho pressured, Staunton Vhane triggers Fallen Oath: +{FallenOathAttackBonus} AB, +{FallenOathDamageBonus} DMG, +{FallenOathSpeedBonus} Speed, leaving a Reckless Opening ({FallenOathRecklessAcPenalty} AC; saves unchanged)!",
                    battleReportCn: $"堕落圣誓：+{FallenOathAttackBonus} 命中/+{FallenOathDamageBonus} 伤害/+{FallenOathSpeedBonus} 移速，舍防破绽 AC {FallenOathRecklessAcPenalty}（先压米娜戈已令其露防，可趁机转火）。",
                    battleReportEn: $"Fallen Oath: +{FallenOathAttackBonus} AB/+{FallenOathDamageBonus} DMG/+{FallenOathSpeedBonus} Speed, Reckless Opening {FallenOathRecklessAcPenalty} AC (pressuring Minagho exposed his guard).");
            }

            if (reactingBoss == BossId.MinaghoDrezen)
            {
                if (partnerDefeated)
                {
                    return new DrezenDuoReaction(
                        valid: true,
                        reactingBoss: BossId.MinaghoDrezen,
                        partnerDefeated: true,
                        attackBonus: 0,
                        damageBonus: 0,
                        speedBonus: AbyssalDespairSpeedBonus,
                        naturalArmorBonus: AbyssalDespairNaturalArmorBonus,
                        acPenalty: 0,
                        barkCn: "蠢货斯汤顿死了！深渊绝望幻盾（接触攻击可绕过）",
                        barkEn: "Fool Staunton fell! Abyssal Despair veil (touch attacks bypass)",
                        logCn: $"斯汤顿·瓦恩已倒下，米娜戈展开「深渊绝望」幻象护盾：天生护甲 +{AbyssalDespairNaturalArmorBonus}、移速 +{AbyssalDespairSpeedBonus}（三豁免不变）。反制：用接触攻击绕过幻盾并打断定身他人！",
                        logEn: $"With Staunton Vhane defeated, Minagho raises Abyssal Despair: +{AbyssalDespairNaturalArmorBonus} Natural Armor, +{AbyssalDespairSpeedBonus} Speed (saves unchanged). Counter: bypass her veil with touch attacks and interrupt Hold Person!",
                        battleReportCn: $"深渊绝望（斯汤顿已败）：+{AbyssalDespairNaturalArmorBonus} 天生护甲/+{AbyssalDespairSpeedBonus} 移速；接触攻击绕过幻盾，打断定身他人。",
                        battleReportEn: $"Abyssal Despair (Staunton defeated): +{AbyssalDespairNaturalArmorBonus} Natural Armor/+{AbyssalDespairSpeedBonus} Speed; bypass veil with touch attacks and interrupt Hold Person.");
                }

                return new DrezenDuoReaction(
                    valid: true,
                    reactingBoss: BossId.MinaghoDrezen,
                    partnerDefeated: false,
                    attackBonus: 0,
                    damageBonus: 0,
                    speedBonus: AbyssalDespairSpeedBonus,
                    naturalArmorBonus: AbyssalDespairNaturalArmorBonus,
                    acPenalty: 0,
                    barkCn: "废物撑住！深渊绝望幻盾（接触攻击可绕过）",
                    barkEn: "Hold on, fool! Abyssal Despair veil (touch attacks bypass)",
                    logCn: $"斯汤顿·瓦恩受压，米娜戈展开「深渊绝望」幻象护盾：天生护甲 +{AbyssalDespairNaturalArmorBonus}、移速 +{AbyssalDespairSpeedBonus}（三豁免不变）。反制：用接触攻击绕过幻盾并留意打断定身他人！",
                    logEn: $"Seeing Staunton Vhane pressured, Minagho raises Abyssal Despair: +{AbyssalDespairNaturalArmorBonus} Natural Armor, +{AbyssalDespairSpeedBonus} Speed (saves unchanged). Counter: bypass her veil with touch attacks and interrupt Hold Person!",
                    battleReportCn: $"深渊绝望：+{AbyssalDespairNaturalArmorBonus} 天生护甲/+{AbyssalDespairSpeedBonus} 移速；接触攻击可绕过幻盾，留打断防定身他人。",
                    battleReportEn: $"Abyssal Despair: +{AbyssalDespairNaturalArmorBonus} Natural Armor/+{AbyssalDespairSpeedBonus} Speed; touch attacks bypass the veil, interrupt Hold Person.");
            }

            return new DrezenDuoReaction(
                valid: false,
                reactingBoss: reactingBoss,
                partnerDefeated: partnerDefeated,
                attackBonus: 0,
                damageBonus: 0,
                speedBonus: 0,
                naturalArmorBonus: 0,
                acPenalty: 0,
                barkCn: string.Empty,
                barkEn: string.Empty,
                logCn: string.Empty,
                logEn: string.Empty,
                battleReportCn: string.Empty,
                battleReportEn: string.Empty);
        }

        public static WaveTelegraphLabel BuildWaveTelegraphLabel(
            BossActionEffectKind effectKind,
            int zeroBasedPulseIndex,
            int totalWaves)
        {
            int safeTotal = totalWaves < 1 ? 1 : totalWaves;
            int safeIndex = zeroBasedPulseIndex < 0
                ? 0
                : (zeroBasedPulseIndex >= safeTotal ? safeTotal - 1 : zeroBasedPulseIndex);
            int waveNumber = safeIndex + 1;
            int remaining = safeTotal - waveNumber;
            bool isMultiWave = safeTotal > 1;

            if (!isMultiWave)
            {
                return new WaveTelegraphLabel(
                    waveNumber: waveNumber,
                    totalWaves: safeTotal,
                    remainingAfterCurrent: 0,
                    isMultiWave: false,
                    badgeCn: string.Empty,
                    badgeEn: string.Empty,
                    rhythmHintCn: string.Empty,
                    rhythmHintEn: string.Empty);
            }

            string badgeCn = $"第 {waveNumber}/{safeTotal} 波";
            string badgeEn = $"Wave {waveNumber}/{safeTotal}";
            string hintCn;
            string hintEn;

            switch (effectKind)
            {
                case BossActionEffectKind.FinalTide:
                    if (safeIndex == 0)
                    {
                        hintCn = remaining > 0
                            ? "当前：寒潮 · 下波转烈焰，再转雷暴（打断可取消后续波次）"
                            : "最终波：寒潮";
                        hintEn = remaining > 0
                            ? "Now: Frost — next Fire, then Lightning (interrupt to cancel follow-ups)"
                            : "Final wave: Frost";
                    }
                    else if (safeIndex == 1)
                    {
                        hintCn = remaining > 0
                            ? "当前：烈焰 · 下波转雷暴（打断可取消终波）"
                            : "最终波：烈焰";
                        hintEn = remaining > 0
                            ? "Now: Fire — next Lightning (interrupt to cancel final wave)"
                            : "Final wave: Fire";
                    }
                    else
                    {
                        hintCn = remaining > 0
                            ? $"当前：雷暴 · 后续还有 {remaining} 波终焉之潮"
                            : "最终波：雷暴（熬过本波即可全力反击）";
                        hintEn = remaining > 0
                            ? $"Now: Lightning — {remaining} Final Tide wave(s) remaining"
                            : "Final wave: Lightning (counterattack after this wave)";
                    }
                    break;

                case BossActionEffectKind.Storm:
                    hintCn = remaining > 0
                        ? $"风暴雷域：本波后还有 {remaining} 道落雷，分散走位或直接打断！"
                        : "最终落雷：躲过本波后风暴结束！";
                    hintEn = remaining > 0
                        ? $"Storm salvo: {remaining} more lightning strike(s) queued — spread out or interrupt!"
                        : "Final lightning strike: storm ends after this wave!";
                    break;

                case BossActionEffectKind.Mischief:
                    hintCn = remaining > 0
                        ? $"连环恶作剧：后续还有 {remaining} 轮花招，趁早打断反制！"
                        : "压轴恶作剧：躲开或打断这最后一招！";
                    hintEn = remaining > 0
                        ? $"Double mischief: {remaining} more prank(s) queued — interrupt early!"
                        : "Finale prank: dodge or interrupt the last trick!";
                    break;

                default:
                    hintCn = remaining > 0
                        ? $"多波蓄力：本波后还有 {remaining} 波，打断可一并取消！"
                        : "最终波蓄力：躲过或打断后立即反击！";
                    hintEn = remaining > 0
                        ? $"Multi-wave cast: {remaining} more wave(s) queued — interrupt to cancel all!"
                        : "Final wave incoming — dodge or interrupt to counterattack!";
                    break;
            }

            return new WaveTelegraphLabel(
                waveNumber: waveNumber,
                totalWaves: safeTotal,
                remainingAfterCurrent: remaining,
                isMultiWave: true,
                badgeCn: badgeCn,
                badgeEn: badgeEn,
                rhythmHintCn: hintCn,
                rhythmHintEn: hintEn);
        }

        public static WaveInterruptFeedback BuildWaveInterruptFeedback(
            BossId bossId,
            string bossDisplayName,
            int interruptedWaveNumber,
            int totalWaves,
            int cancelledFollowUpWaves)
        {
            bool blankName = string.IsNullOrWhiteSpace(bossDisplayName);
            string nameCn = blankName ? "首领" : bossDisplayName.Trim();
            string nameEn = blankName ? "Boss" : bossDisplayName.Trim();

            int safeTotal = totalWaves < 1 ? 1 : totalWaves;
            int safeWave = interruptedWaveNumber < 1
                ? 1
                : (interruptedWaveNumber > safeTotal ? safeTotal : interruptedWaveNumber);
            int safeFollowUp = cancelledFollowUpWaves < 0
                ? 0
                : (cancelledFollowUpWaves > safeTotal - 1 ? safeTotal - 1 : cancelledFollowUpWaves);
            int cancelledTotal = 1 + safeFollowUp;
            bool isMultiWaveClutch = safeTotal > 1 && safeFollowUp > 0;
            bool appliesQuasitSelfBacklash = bossId == BossId.PatheticQuasit;

            if (appliesQuasitSelfBacklash)
            {
                if (isMultiWaveClutch)
                {
                    return new WaveInterruptFeedback(
                        bossId: bossId,
                        interruptedWaveNumber: safeWave,
                        totalWaves: safeTotal,
                        cancelledFollowUpWaves: safeFollowUp,
                        cancelledTotalWaves: cancelledTotal,
                        isMultiWaveClutch: true,
                        appliesQuasitSelfBacklash: true,
                        barkCn: $"恶作剧反噬！第 {safeWave}/{safeTotal} 波被打断，后续 {safeFollowUp} 招泡汤（AC {QuasitBoastAcPenalty}）",
                        barkEn: $"Prank backfired! Wave {safeWave}/{safeTotal} interrupted, {safeFollowUp} follow-up(s) fizzled ({QuasitBoastAcPenalty} AC)",
                        logCn: $"{nameCn} 的恶作剧在第 {safeWave}/{safeTotal} 波被精准打断，后续 {safeFollowUp} 波花招全部取消并反噬自身（AC {QuasitBoastAcPenalty}，持续 6 秒）！",
                        logEn: $"{nameEn}'s mischief was interrupted on Wave {safeWave}/{safeTotal}, cancelling {safeFollowUp} follow-up prank(s) and backfiring on itself ({QuasitBoastAcPenalty} AC for 6s)!",
                        payoffDetailCn: $"打断夸塞魔第 {safeWave}/{safeTotal} 波恶作剧并取消后续 {safeFollowUp} 波（反噬 AC {QuasitBoastAcPenalty}）",
                        payoffDetailEn: $"Interrupted Quasit Wave {safeWave}/{safeTotal} & cancelled {safeFollowUp} follow-up(s) (backlash {QuasitBoastAcPenalty} AC)");
                }

                return new WaveInterruptFeedback(
                    bossId: bossId,
                    interruptedWaveNumber: safeWave,
                    totalWaves: safeTotal,
                    cancelledFollowUpWaves: safeFollowUp,
                    cancelledTotalWaves: cancelledTotal,
                    isMultiWaveClutch: false,
                    appliesQuasitSelfBacklash: true,
                    barkCn: $"恶作剧反噬！夸塞魔手忙脚乱露出破绽（AC {QuasitBoastAcPenalty}）",
                    barkEn: $"Prank backfired! Quasit fumbles wide open ({QuasitBoastAcPenalty} AC)",
                    logCn: $"{nameCn} 的恶作剧被精准打断并反噬自身，露出破绽（AC {QuasitBoastAcPenalty}，持续 6 秒）！",
                    logEn: $"{nameEn}'s prank was interrupted and backfired on itself, leaving it exposed ({QuasitBoastAcPenalty} AC for 6s)!",
                    payoffDetailCn: $"打断夸塞魔恶作剧引发自身反噬（AC {QuasitBoastAcPenalty}）",
                    payoffDetailEn: $"Interrupted Quasit prank triggering self-backlash ({QuasitBoastAcPenalty} AC)");
            }

            if (isMultiWaveClutch)
            {
                return new WaveInterruptFeedback(
                    bossId: bossId,
                    interruptedWaveNumber: safeWave,
                    totalWaves: safeTotal,
                    cancelledFollowUpWaves: safeFollowUp,
                    cancelledTotalWaves: cancelledTotal,
                    isMultiWaveClutch: true,
                    appliesQuasitSelfBacklash: false,
                    barkCn: $"关键打断！第 {safeWave}/{safeTotal} 波中止，取消后续 {safeFollowUp} 波！",
                    barkEn: $"Clutch interrupt! Wave {safeWave}/{safeTotal} stopped — {safeFollowUp} follow-up wave(s) cancelled!",
                    logCn: $"关键打断！{nameCn} 在第 {safeWave}/{safeTotal} 波蓄力时被打断，后续 {safeFollowUp} 波（共 {cancelledTotal} 波）全部取消！",
                    logEn: $"Clutch interrupt! {nameEn} was stopped on Wave {safeWave}/{safeTotal}, cancelling {safeFollowUp} follow-up wave(s) ({cancelledTotal} waves total)!",
                    payoffDetailCn: $"第 {safeWave}/{safeTotal} 波关键打断，取消后续 {safeFollowUp} 波蓄力",
                    payoffDetailEn: $"Clutch Wave {safeWave}/{safeTotal} interrupt — cancelled {safeFollowUp} follow-up wave(s)");
            }

            if (safeTotal > 1)
            {
                return new WaveInterruptFeedback(
                    bossId: bossId,
                    interruptedWaveNumber: safeWave,
                    totalWaves: safeTotal,
                    cancelledFollowUpWaves: safeFollowUp,
                    cancelledTotalWaves: cancelledTotal,
                    isMultiWaveClutch: false,
                    appliesQuasitSelfBacklash: false,
                    barkCn: $"压哨打断！终止第 {safeWave}/{safeTotal} 最终波！",
                    barkEn: $"Final-wave interrupt! Stopped Wave {safeWave}/{safeTotal}!",
                    logCn: $"{nameCn} 的第 {safeWave}/{safeTotal} 最终波蓄力被成功打断！",
                    logEn: $"{nameEn}'s final Wave {safeWave}/{safeTotal} telegraph was interrupted!",
                    payoffDetailCn: $"打断第 {safeWave}/{safeTotal} 最终波蓄力",
                    payoffDetailEn: $"Interrupted final Wave {safeWave}/{safeTotal} telegraph");
            }

            return new WaveInterruptFeedback(
                bossId: bossId,
                interruptedWaveNumber: safeWave,
                totalWaves: safeTotal,
                cancelledFollowUpWaves: safeFollowUp,
                cancelledTotalWaves: cancelledTotal,
                isMultiWaveClutch: false,
                appliesQuasitSelfBacklash: false,
                barkCn: $"蓄力被打断！{nameCn}露出破绽！",
                barkEn: $"Telegraph interrupted! {nameEn} left open!",
                logCn: $"{nameCn} 的蓄力招式被成功打断！",
                logEn: $"{nameEn}'s telegraphed attack was interrupted!",
                payoffDetailCn: $"打断 {nameCn} 蓄力招式",
                payoffDetailEn: $"Interrupted {nameEn}'s telegraphed attack");
        }

        private static uint ComputeFnv1a32(string text)
        {
            const uint offsetBasis = 2166136261u;
            const uint prime = 16777619u;
            uint hash = offsetBasis;
            if (!string.IsNullOrEmpty(text))
            {
                for (int i = 0; i < text.Length; i++)
                {
                    char c = text[i];
                    hash ^= (byte)(c & 0xFF);
                    hash *= prime;
                    hash ^= (byte)(c >> 8);
                    hash *= prime;
                }
            }
            return hash;
        }

        private static float SanitizePositiveFloat(float value, float fallback)
        {
            return float.IsNaN(value) || float.IsInfinity(value) || value <= 0f ? fallback : value;
        }

        private static string FormatSeconds(float seconds)
        {
            return seconds.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
