using System.Collections.Generic;
using static WrathEnemyEvolution.Core.BossActionEffectKind;

namespace WrathEnemyEvolution.Core
{
    public static class BossCatalog
    {
        public static readonly IReadOnlyDictionary<BossId, BossEncounterDefinition> Encounters = Build();

        // Match the parent BlueprintArea, not a scene or BlueprintAreaPart. Many actors
        // are reused in flashbacks, DLC areas and the secret ending.
        public static bool MatchesArea(BossId bossId, string areaName)
        {
            switch (bossId)
            {
                case BossId.WaterElemental: return areaName == "Prologue_Labyrinth";
                case BossId.MarketNabasu: return areaName == "KenabresBurning";
                case BossId.Jeslyn: return areaName == "GrayGarrison";
                case BossId.Blightmaw:
                case BossId.MinaghoDrezen:
                case BossId.StauntonVane: return areaName == "DrezenCitadel_Level2";
                case BossId.HundredFaces: return areaName == "KohhDungeon";
                case BossId.PlayfulDarkness: return areaName == "MidnightFane";
                case BossId.Xanthir: return areaName == "IvorySanctum";
                case BossId.Melazmera:
                case BossId.Hepzamirah:
                case BossId.Baphomet: return areaName == "ColyphyrDungeon";
                case BossId.PatheticQuasit: return areaName == "AlushinyrraMediumCity";
                case BossId.Deskari: return areaName == "Iz";
                case BossId.Alderpash: return areaName == "TheIvoryLabyrinth";
                case BossId.Areshkagal: return areaName == "AreshkagalDungeon";
                case BossId.Mephistopheles: return areaName == "AzataIsland" || areaName == "BastionOfJustice";
                case BossId.Areelu: return areaName == "ThresholdIndoor" || areaName == "ThresholdIndoor_SecondFloor";
                case BossId.Khorramzadeh: return areaName == "ThresholdOutdoor";
                default: return false;
            }
        }

        private static Dictionary<BossId, BossEncounterDefinition> Build()
        {
            var bosses = new Dictionary<BossId, BossEncounterDefinition>();

            BossEncounterDefinition Register(BossId id, string cn, string en, params BossPhaseDefinition[] phases)
            {
                var def = new BossEncounterDefinition
                {
                    BossId = id, DisplayNameCn = cn, DisplayNameEn = en, Phases = phases
                };
                bosses.Add(id, def);
                return def;
            }

            var water = Register(BossId.WaterElemental, "大型水元素", "Large Water Elemental",
                Phase(50, FrostTideTelegraph, "极寒潮汐，火焰可打断", "Frost Tide, interrupt with fire", radius: 4.5f));
            water.AllowDifficultyStatScaling = false;
            water.AllowInPrologueWithToggle = true;
            water.CounterplayKind = BossCounterplayKind.SteamArmorMeltOnFire;

            Register(BossId.MarketNabasu, "纳巴苏", "Nabasu",
                Phase(50, SoulDrain, "灵魂贪噬，远离负能量波", "Soul Hunger, avoid the negative energy wave", radius: 4f));
            Register(BossId.Jeslyn, "杰斯琳", "Jeslyn",
                Phase(45, Swarm, "蝗虫呼唤，离开虫群", "Locust Call, escape the swarm", shield: 6f, radius: 3f));
            Register(BossId.Blightmaw, "凋零巨口", "Blightmaw",
                Phase(55, DevourMawTelegraph, "巨口吞噬，远离阴影", "Devouring Maw, leave the shadows", shield: 6f, radius: 5f, cleanse: true));
            Register(BossId.StauntonVane, "斯汤顿·瓦恩", "Staunton Vhane",
                Phase(50, FallenOathSurge, "堕落圣誓，强攻加速", "Fallen Oath, empowered attacks and speed", bonus: Tactic.DivineSearingLight)).PartnerBossId = BossId.MinaghoDrezen;
            Register(BossId.MinaghoDrezen, "米娜戈", "Minagho",
                Phase(50, AbyssalDespairSurge, "深渊绝望，幻盾加速", "Abyssal Despair, veil and speed", bonus: Tactic.ArcaneHoldPerson)).PartnerBossId = BossId.StauntonVane;

            Register(BossId.Xanthir, "赞提尔·旺", "Xanthir Vang",
                Phase(60, Swarm, "虫群解构，蓄力时用两种元素驱散", "Swarm Dispersal, hit with two elements during the warning", radius: 4f, delay: 6f)).StorySensitive = true;
            var core = Register(BossId.HundredFaces, "百面法师", "Hundred-Face",
                Phase(55, ArcaneCoreChargeShield, "核心放电，闪电伤害可打断并解除护卫强化", "Core Discharge, deal electricity damage to interrupt and disarm guards", shield: 12f, radius: 6f, bonus: Tactic.ArcaneChainLightning));
            core.CounterplayKind = BossCounterplayKind.CoreOverloadOnElectricity;
            core.CounterplayIcdSeconds = 10f;
            Register(BossId.PlayfulDarkness, "欢愉黑暗", "Playful Darkness",
                Phase(55, ShadowHuntPounce, "暗影狩猎，优先追击受伤的后排，2 秒内队友靠近至 3 米可阻止", "Shadow Hunt favors wounded backliners. Move an ally within 3 m in 2s to protect the mark")).AllowDifficultyStatScaling = false;

            Register(BossId.Hepzamirah, "赫普扎米拉", "Hepzamirah",
                Phase(50, WarCry, "警戒战吼，护卫奋战", "Rallying Cry, guards empowered")).StorySensitive = true;
            Register(BossId.Baphomet, "巴风特", "Baphomet",
                Phase(65, Labyrinth, "迷宫威压，逃离禁锢", "Labyrinth, escape the binding pulse", radius: 5f),
                Phase(30, Hellfire, "领主震怒，地狱火降临", "Lord's Wrath, incoming hellfire", radius: 4f)).StorySensitive = true;
            Register(BossId.Melazmera, "梅拉兹梅拉", "Melazmera",
                Phase(60, ShadowBreath, "暗影龙息，避开扇区", "Shadow Breath, sidestep the cone", radius: 12f, bonus: Tactic.ArcaneFear)).AllowGraze = true;
            Register(BossId.PatheticQuasit, "可悲夸塞魔", "Pathetic Quasit",
                Phase(60, Mischief, "别小看我！连环恶作剧", "Don't underestimate me! Double mischief", radius: 3f, bonus: Tactic.DivineCommandGreater));

            Register(BossId.Deskari, "德斯卡里", "Deskari",
                Phase(65, Swarm, "蝗灾降临，避开腐蚀", "Locust Plague, avoid the acid", radius: 5f),
                Phase(30, Rift, "裂界狂潮，避开裂隙", "Rending Tide, evade the rift", radius: 5f)).StorySensitive = true;
            Register(BossId.Alderpash, "奥德帕什", "Alderpash",
                Phase(60, RuneSeal, "符文秘库，躲避增益压制", "Runic Vault, evade suppression", shield: 6f, radius: 4f, bonus: Tactic.ArcaneIcyPrison)).AllowGraze = true;
            Register(BossId.Areshkagal, "阿瑞什卡加尔", "Areshkagal",
                Phase(60, Mirage, "真假幻象，远离幻影", "False Reflections, flee the mirage", shield: 6f, radius: 4f),
                Phase(30, RuneSeal, "谜底揭晓，躲避增益压制", "Riddle Solved, evade suppression", radius: 5f, bonus: Tactic.ArcaneHoldMonsterMass)).AllowGraze = true;
            Register(BossId.Mephistopheles, "梅菲斯特", "Mephistopheles",
                Phase(65, Hellfire, "地狱契约，恶魔集结", "Infernal Contract, devils rally", radius: 4.5f, bonus: Tactic.ArcaneFireball)).AllowGraze = true;
            Register(BossId.Khorramzadeh, "科尔拉姆扎德", "Khorramzadeh",
                Phase(60, Storm, "风暴雷域，分散躲开三次落雷", "Storm Front, spread out to dodge three lightning strikes", radius: 3.5f, bonus: Tactic.ArcaneChainLightning)).AllowGraze = true;
            Register(BossId.Areelu, "阿瑞露", "Areelu",
                Phase(65, Rift, "裂隙过载，增益最多者引开裂隙", "Rift Overload, the most heavily buffed ally can lure the rift away", radius: 4.5f),
                Phase(30, FinalTide, "终焉之潮，依次躲避冰、火、雷", "Final Tide, dodge frost, fire and lightning in sequence", radius: 5f)).StorySensitive = true;

            foreach (var boss in bosses.Values)
            {
                if (boss.StorySensitive || boss.PartnerBossId != BossId.None)
                    boss.AllowDifficultyStatScaling = false;
            }
            return bosses;
        }

        private static BossPhaseDefinition Phase(int hp, BossActionEffectKind effect, string cn, string en,
            float shield = 0f, float radius = 0f, bool cleanse = false, Tactic? bonus = null, float delay = 2.5f)
        {
            return new BossPhaseDefinition
            {
                PhaseId = effect.ToString(), ThresholdPercent = hp, EffectKind = effect,
                ShieldDurationSeconds = shield, TelegraphRadiusMeters = radius, TelegraphDelaySeconds = delay, CleansesSoftCc = cleanse,
                BarkCn = cn, BarkEn = en, BonusTactic = bonus
            };
        }
    }
}
