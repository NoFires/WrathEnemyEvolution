namespace WrathEnemyEvolution.Blueprints
{
    /// <summary>
    /// Curated vanilla 2.7.0x BlueprintGuid constants verified against local blueprints-pack.bbp
    /// via scripts/audit-wc-guids.py.
    /// </summary>
    public static class VanillaGuids
    {
        // --- Vanilla BlueprintAiCastSpell templates ---
        public const string TemplateMagicMissile = "4a8948284c4b89d47ae850fa577b36bd";
        public const string TemplateFireball = "5e0eed8f9d2f49e08bfc5b165d9c0b91";
        public const string TemplateLightningBolt = "7a9077d83d7e5a64dbb475adfc0a1943";
        public const string TemplateChainLightning = "53f6309044cf4dd38208dc0e77e29541";
        public const string TemplateHoldMonster = "993800b2b77bfb841a1f0389475c6645";
        public const string TemplateOverwhelmingPresence = "3b9d051586e891d45a330930c4c3baf8";
        public const string TemplateDispelMagic = "873cd6ce7d006bc4f9877dd7ac579853";
        public const string TemplateHeal = "2c6e0bbe1bbeb88458eaa6bc0b3764a6";
        public const string TemplateHealMass = "45d9571982824a2b85c347e110109411";
        public const string TemplateCommandGreaterFall = "c51b4d7b7b2e8454ea990a7f3de16c27";
        public const string TemplateFlameStrike = "9225aa9293ec4214b4b7421093f4150e";
        public const string TemplateVitalStrike = "3fdefa4ed6a1289448cbc507c2aa9f72";
        public const string TemplateHellfireRay = "1ff6bb23e3e55c0438fe0bf6a8547b79";

        // --- Vanilla Arcane Controller abilities ---
        public const string SpellMirrorImage = "3e4ab69ada402d145a5e0ad3ad4b8564";
        public const string BuffMirrorImage = "98dc7e7cc6ef59f4abe20c65708ac623";
        public const string SpellHaste = "486eaff58293f6441a5c2759c4872f98";
        public const string SpellMagicMissile = "4ac47ddb9fa1eaf43a1b6809980cfbd2";
        public const string SpellSnowball = "9f10909f0be1f5141bf1c102041f93d9";
        public const string SpellFireball = "2d81362af43aeac4387a3d4fced489c3";
        public const string SpellLightningBolt = "d2cff9243a7ee804cb6d5be47af30c73";
        public const string SpellDeepSlumber = "7658b74f626c56a49939d9c20580885e";
        public const string SpellFear = "d2aeac47450c76347aebbc02e4f463e0";
        public const string SpellHoldPerson = "c7104f7526c4c524f91474614054547e";
        public const string SpellHoldMonster = "41e8a952da7a5c247b3ec1c2dbb73018";
        public const string SpellHoldMonsterMass = "7f4b66a2b1fdab142904a263c7866d46";
        public const string SpellIcyPrison = "65e8d23aef5e7784dbeb27b1fca40931";
        public const string SpellChainLightning = "645558d63604747428d55f0dd3a4cb58";
        public const string SpellStormbolts = "7cfbefe0931257344b2cb7ddc4cdff6f";
        public const string SpellOverwhelmingPresence = "41cf93453b027b94886901dbfc680cb9";
        public const string SpellDisintegrate = "4aa7942c3e62a164387a73184bca3fc1";
        public const string SpellPowerWordStun = "f958ef62eea5050418fb92dfa944c631";

        // --- Vanilla Divine Support abilities ---
        public const string SpellRemoveParalysis = "f8bce986adfc88544a42bf4ab7ae75b2";
        public const string SpellCureSeriousWoundsCast = "3361c5df793b4c8448756146a88026ad";
        public const string SpellDispelMagicGreater = "f0f761b808dc4b149b08eaf44b99f633";
        public const string SpellDispelMagicGreaterTarget = "6d490c80598f1d34bb277735b52d52c1";
        public const string SpellDispelMagicTarget = "143775c49ae6b7446b805d3b2e702298";
        public const string SpellCommandGreaterFall = "4cffe11248cb2134d98c9e39a827476a";
        public const string SpellUnholyBlight = "a02cf51787df937489ef5d4cf5970335";
        public const string SpellSearingLight = "bf0accce250381a44b857d4af6c8e10d";
        public const string SpellBladeBarrier = "36c8971e91f1745418cc3ffdfac17b74";
        public const string SpellHarmCast = "cc09224ecc9af79449816c45bc5be218";
        public const string SpellHealCast = "5da172c4c89f9eb4cbb614f3a67357d3";
        public const string SpellHealMass = "867524328b54f25488d371214eea0d90";
        public const string SpellCommandGreater = "cb15cc8d7a5480648855a23b3ba3f93d";
        public const string SpellBoneshatter = "f2f1efac32ea2884e84ecaf14657298b";
        public const string SpellFlameStrike = "f9910c76efc34af41b6e43d5d8752f0f";

        // --- Vanilla Martial / Vanguard abilities ---
        public const string SpellSenseVitals = "82962a820ebc0e7408b8582fdc3f4c0c";
        public const string SpellTrueStrike = "2c38da66e5a599347ac95b3294acbe00";
        public const string BuffSenseVitals = "dea0dba1f7bff064987e03f1307bfa84";
        public const string BuffTrueStrike = "a3ce3b226c1817846b0419fa182e6ea0";
        public const string BuffBless = "87b8c6270ea85c743afc734dfe99afee";
        public const string BuffHaste = "03464790f40c3c24aa684b57155f3280";
        public const string BuffHeroism = "87ab2fed7feaaff47b62a3320a57ad8d";
        public const string BuffRage = "a1ffec0ce7c167a40aaea13dc49b757b";
        public const string BuffStoneskin = "37a956d0e7a84ab0bb66baf784767047";
        public const string BuffForesight = "8c385a7610aa409468f3a6c0f904ac92";
        public const string BuffInspireCourageEffect = "6d6d9e06b76f5204a8b7856c78607d5d";
        public const string BuffVampiricShadowShield = "b23eb856f521ba041bccd05a0e472604";
        public const string BuffStudyTarget = "45548967b714e254aa83f23354f174b0";
        public const string BuffSmiteEvil = "b6570b8cbb32eaf4ca8255d0ec3310b0";
        public const string BuffFaerieFire = "cc383a9eaae4d2b45a925d442b367b54";
        public const string AbilityVitalStrikeStandard = "efc60c91b8e64f244b95c66b270dbd7c";
        public const string AbilityVitalStrikeImproved = "c714cd636700ac24a91ca3df43326b00";
        public const string AbilityVitalStrikeGreater = "11f971b6453f74d4594c538e3c88d499";

        // --- Vanilla Considerations ---
        public const string ConsiderationAttackTargetsPriority = "7a2b25dcc09cd244db261ce0a70cca84";
        public const string ConsiderationAoEChooseMoreEnemies = "b2490b137b8b53a4e950c1d79d1c5c1d";
        public const string ConsiderationAoEAvoidFriends = "8e6f34026b34c3d4ba831bb94548904a";
        public const string ConsiderationChaoticBehaviour = "aad346ba597e8aa45bb4b589d9f9d0ea";
        public const string ConsiderationSwiftActionOffCooldown = "c2b7d2f9a5cb8d04d9e1aa4bf3d3c598";
        public const string ConsiderationNoThreateningUnits = "ce325ec9fa497f841a74d79b2002b04b";
        public const string ConsiderationAoEChooseMoreFriends = "5ffa06bb750ad294cbaf4ab3dec09fb5";
        public const string ConsiderationInjuryCritical = "42f6f6935bfe36246b64a4b7a249b602";
        public const string ConsiderationNoBuffHoldPerson = "ab1b492665d856a4c9ac1f79f92e8b6f";
        public const string ConsiderationNoBuffHoldMonster = "e937ffe62a732c04c9bff79276e4de05";
        public const string ConsiderationNoBuffShield = "905abbae3815c5945a216d80d282ef15";

        // --- Vanilla Factions ---
        public const string AreaPrologueCaves = "bad465e5404604346bdf71ef50b3299a";
        public const string AreaPrologueKenabres = "e31ab967a7accd543bdc420fda370e6d";
        public const string AreaPrologueLabyrinth = "944a6947fe8ffa8458c278aa1c0c4226";
        public const string AreaPrologueNeathholm = "61fcf2a352daa394ebae399b1348ba62";
        public const string FactionPlayer = "72f240260881111468db610b6c37c099";
        public const string FactionSummoned = "1b08d9ed04518ec46a9b3e4e23cb5105";
        public const string UnitHellhoundSummoned = "ece348345859351439e1263115f5fdb9";

        // --- Campaign bosses. Names and variants cross-checked in blueprints.zip and enGB.json ---
        public const string SpellPhantasmalKiller = "6717dbaef00c0eb4897a1c908a75dfe5";
        public const string SpellWeird = "870af83be6572594d84d276d7fc583e0";
        public const string UnitWaterElementalLabyrinthBoss = "4518955732be42ecbe41221001163c2a"; // CR5_WaterElementalLarge_LabyrinthBoss
        public const string UnitBlightmawDrezenOptional = "7a5501ce11c3a2f4d8a99e2c71476eee";     // VeryOptionalGlabrezu_Miniboss
        public const string UnitHundredFacesBoss = "b77c75af5cbea5a4db030f3e0331c693";          // CR18_MageWithAHundredFaces_Boss
        public const string UnitHundredFacesBossAlt = "e1214079b6bd4474a273047d68263351";       // CR18_MageWithAHundredFaces_Boss1
        public const string UnitPlayfulDarkness = "a1b06220efb4f0545a870ce52fadd678";           // PlayfulDarknessDeathsnatcher
        public const string UnitStauntonVaneBoss = "88f8535a8db0154488d5e72d74e0e466";          // StauntonVane_Boss
        public const string UnitMinaghoDrezenBoss = "b8d11ced33308874790188d910b71a2f";         // Minagho_DrezenCitadel_Boss
        public const string UnitMarketNabasu = "6ff929eb7d94a0f458275580dc3688d5";             // KenabresBurning/NabasuStandard_MoreExp
        public const string UnitJeslyn = "ddada83b9a60a8e4fbc3bb73ac36f66e";                   // Jeslyn_Boss
        public const string UnitXanthir = "082edd80ca45af84ab602fbe06e53f55";                  // IvorySanctum/Xantir
        public const string UnitXanthirSecondStage = "ebb25e735729b01499186951560eb2aa";       // IvorySanctum/Xantir_SecondStage
        public const string UnitHepzamirah = "bd2a925967b5f5f489f6da0b03236d03";
        public const string UnitBaphomet = "f8007503fe211da4eb027e070eeb3f8c";
        public const string UnitDeskari = "5a75db49bf7aeaf4c9f0264cac3eed5c";
        public const string UnitKhorramzadeh = "c114bf22097668b459767f0b20c995cc";
        public const string UnitAreelu = "92f29ae2c49edb74f8943d30ea788dd0";
        public const string UnitAreeluDemonicForm = "6eac4b763b6504546a580d4f01c63bfa";
        public const string UnitMephisto = "c3dfbb136aa27e74eb7a7b5159395a80";
        public const string UnitMephistoAzata = "a0720bb1db4539f49acb490ff96b5760";
        public const string UnitMelazmera = "85c7a3fd80f93db43a3e588ba5f5f9bc";
        public const string UnitPatheticQuasit = "28966687fe3ceec43857d87a08303854";           // AlushinyrraCasterMiniboss
        public const string UnitPatheticQuasit1 = "4595304a7627fcf40895746e197fde15";
        public const string UnitPatheticQuasit2 = "9dfed67e29a1cdc45900bdde24d66a4e";
        public const string UnitPatheticQuasit3 = "91cd42858e372f845ae2c82554412101";
        public const string UnitAlderpash = "72bc5adfe506b6f4ba419963b036a553";
        public const string UnitAreshkagal = "7a1b0862dd2443b49adaba36b194e5de";

        // --- M3a 10 Iconic Act 1-6 Elite Encounters (verified against 2.7.0x blueprints-pack.bbp) ---
        public const string UnitNabasuStandard = "04a9f9082b5d1e8488088b61fceb2984";            // CR8_NabasuStandard
        public const string UnitNabasuAdvanced = "cda1a4691bf363845b5f1e2d202615c0";            // CR9_NabasuAdvanced
        public const string UnitMinotaurStandard = "eeb29b8b182f23e4a9a34c5520ae8571";          // CR4_Minotaur
        public const string UnitFiendishMinotaurTwoAxes = "cfb498cbb2b2cf442870dfb93ffbd2d4";   // CR6_FiendishMinotaur_TwoAxes
        public const string UnitNulkinethLostChapel = "54d59e06943b6ee46b7586644813c7d9";       // Nulkineth_LostChapel
        public const string UnitGargoyleHalfFiendCleric = "a516e445ae98d164d8a562a6c08b9812";   // CR8_GargoyleHalfFiendCleric
        public const string UnitChorussinaMiniboss = "b0c5fb0d58d211f4f88828deb40eacd0";        // Chorussina_Miniboss
        public const string UnitChorussinaMinibossLucky = "201d1050ed29db94f86413a2d497310e";   // Chorussina_Miniboss_LuckyDices
        public const string UnitEustoyriaxMiniboss = "2c91c5f6c86b7e949b102aa0cdc01298";        // Eustoyriax_Miniboss
        public const string UnitCyborgKalavakus = "e0eccf6669683124a80ddbc34d0c81f8";           // CR13_CyborgGreaterKalavakusAdvanced
        public const string UnitCyborgSalamanderBoss = "1d41c13cb3ac51648b689d3a86d35b92";      // CR17_CyborgSalamander_Boss
        public const string UnitCyborgSuccubusSorc = "0272f1c847ca4e34a86e67ecdc5c3a92";        // CR16_Cyborg_SuccubusSorc
        public const string UnitCyborgChiefFemaleBoss = "4b7ba40dd891acf4bbb0582d65b6f506";     // CyborgChiefFemale_Boss
        public const string UnitCyborgCrusaderWorkshopBoss = "fef36508eb0842e4ba8b95eea191af69";// CR7_CyborgCrusader_WorkshopBoss
        public const string UnitBlightedTreantBoss = "1f71b4ecb229d2d4aa654c5efee8e576";        // BlightedTreantBoss
        public const string UnitWintersunSiabrae = "91e65b4320ecd7a4eb4d06e63bfb846a";          // WintersunSiabrae
        public const string UnitWintersunSpectreDruid = "e2a2fe9fd3d359345b56eb8c3be42790";     // Wintersun_SpectreDruid
        public const string UnitCambionSlaverLeader = "7c50cad36582b244084704b48f994fa2";       // CambionSlaverLeader
        public const string UnitIncubusSlaverLeader = "5b323926871223c42bed02e7b45a9295";       // IncubusSlaverLeader
        public const string UnitFleshmarketGuardCaptain = "28da512049ec4b138d04ef9d94d58764";   // Fleshmarket_CambionGuardCaptain_WithLoot
        public const string UnitFleshmarketSuccubusCaster = "22c166b6b2a72f44cb27f372c8c5eebd"; // FleshmarketGuard_SuccubusCaster15
        public const string UnitSarzaksisSlaver = "95c84a60d369b2b43abc0fe13f076d8a";           // SarzaksisSlaverTrader_Gibrileth
        public const string UnitAreshkagalMummyMiniBoss = "99ceedc7f2ed80a41b4f2c46eac9fb78";   // CR20_Areshkagal_SpellscribedMummyMiniBoss
        public const string UnitAreshkagalSphinx = "4bab54283a7316542945097f7309c990";           // CR20_AreshkagalSphinx
        public const string UnitAreshkagalSphinxIllusionist = "54545a3a330b2d445b9c25c18ea8aac5"; // CR22_AreshkagalSphinxIllusionist
        public const string UnitGalluAdvancedCr20 = "ab3644510a69d0940bd0adaf675c311c";         // CR20_GalluAdvanced
        public const string UnitGalluStormcallerCr27 = "898eee0409e1478cb77f6bb09f109e77";      // CR27_GalluAdvanced

        // Area and unit pairs verified against the shipped mechanics scenes and blueprint pack.
        public const string AreaKenabresBurning = "92180b58582ec5f43a756071cd339f52"; // KenabresBurning
        public const string AreaDefendersHeart = "089e897983fef564d9e15b46ff679d7e"; // DefendersHeart
        public const string AreaLostChapel = "2183cc056a7b5d647ad475c8bc6c2074"; // LostChapel
        public const string AreaDrezenCitadelSecond = "019995543cfe2314793bb2898d8fe66f"; // DrezenCitadel_Level2
        public const string AreaKohhDungeon = "5698ef96a0c9ffc4590a1c6a4399846c"; // KohhDungeon
        public const string AreaWintersun = "0a5654e7dc18f074d9356009d55eb51b"; // WintersunOutdoor
        public const string AreaIvorySanctum = "982abcee3e7b25f459bef22ea22b3ab5"; // IvorySanctum
        public const string AreaAlushinyrraMediumCity = "180cdb4b48d561f4cb4ef9a066727960"; // AlushinyrraMediumCity
        public const string AreaAlushinyrraLowerCity = "4f849f5683145d0489db4077e0d7eccf"; // AlushinyrraLowerCity
        public const string AreaIvoryLabyrinth = "3538511f16d45f44f8249ff710777e2d"; // TheIvoryLabyrinth
        public const string AreaAreshkagalDungeon = "646d29390deeba548b9605329897801f"; // AreshkagalDungeon
        public const string AreaThresholdOutdoor = "10c4b0e2af186ba46ab4d238d00a40a8"; // ThresholdOutdoor
        public const string AreaThresholdIndoor = "22c6a99913fe5bb46b2e6011aaf93368"; // ThresholdIndoor
        public const string UnitMarketNecromancer = "d6301782519486e4aacdca6fa3140452"; // KenabresBurning_Necromancer_Miniboss
        public const string UnitTavernArsonist = "99ab934ef7b38a04e8ee80a2d33dc2ba"; // DH_Cultist_FireRaising
        public const string UnitLostChapelGargoyle = "e779beab8b72a444f864c9ca1b01b855"; // LostChapel_GargoyleMiniboss
        public const string UnitCyborgCrusaderTank = "91ffaba796637df4594f4bb4167c0b65"; // CR14_Cyborg_CrusaderTankLevel12
        public const string UnitCyborgCrusaderCaster = "0f83ec1cf88439541ad14ed7c622ebde"; // CR15_Cyborg_CrusaderCasterLevel13
        public const string UnitEternalGuardian = "1b5fc80bcedff624b805b950a2244165"; // MinotaurGhost_Boss
        public const string UnitEternalGuardianNoExp = "c0dc27a43b555014286d89493e12bc14"; // MinotaurGhost_BossNoExp
        public const string UnitIvoryIronGolem = "64589573eba29d541b5240c7485e1aec"; // CR13_GolemIron
        public const string UnitFleshmarketThanadaemon = "659f096b16f458e47ab413d5621c065c"; // FleshmarketGuard_Thanadaemon15
        public const string UnitDemodandMiniboss = "e67d5e358a59f7c4b8803ed6c54c36c0"; // AlushynirraDemodandMiniboss
        public const string UnitDemodandKineticist = "17c83213a13646e9892d63d5004fd87f"; // AlushynirraDemodandKineticist
        public const string UnitDemodandLeader = "12d74de992a8845458ba8a16ace425a7"; // AngryDemodandLeader
        public const string UnitPrisonDemodand = "6416a982a6745814f86e5e48544e097c"; // IvoryLabyrinthMinibossDemodand20
        public const string UnitPrisonDemodandKineticist = "9985ef20ad8c9024e8a97176938776cd"; // IvoryLabyrinthDemodandKineticist18
        public const string UnitPrisonAdamantineGolem = "0f31ef3f80dc69a4894542074ac38f19"; // CR19_GolemAdamantine
        public const string UnitPrisonMinotaurCaster = "14dc5a53668ee5142a446ea3eef8e7cb"; // IvoryLabyrinthMinotaurCaster19
        public const string UnitEnigmaMithralGolem = "42cdfa00fddc6f445a9ce4d20a621b42"; // CR24_Areshkagal_GolemMithralMiniBoss
        public const string UnitEnigmaCultistLeader = "ea7067d3f26bde048aac60f59520c321"; // CR24_Areshkagal_CultistLeaderMiniBoss
        public const string UnitEnigmaMinotaur = "49b8dace28746904abbbdf375188c408"; // CR22_Areshkagal_MinotaurMiniBoss
        public const string UnitGalluAdvancedCr21 = "6c786c202513e8a458ad0e3b8324291c"; // CR21_GalluAdvanced

        // The spell descriptors alone do not identify the condition on a failed save.
        public const string SpellDoom = "fbdd8c455ac4cde4a9a3e18c84af9485";
        public const string SpellBane = "8bc64d869456b004b9db255cdd1ea734";
        public const string SpellCrushingDespair = "4baf4109145de4345861fe0f2209d903";
        public const string SpellIcyPrisonMass = "1852a9393a23d5741b650a1ea7078abc";
        public const string SpellShout = "f09453607e683784c8fca646eec49162";
        public const string SpellShoutGreater = "fd0d3840c48cafb44bb29e8eb74df204";
    }
}
