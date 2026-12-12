using System;
using System.Collections.Generic;
using static WrathEnemyEvolution.Blueprints.VanillaGuids;
using static WrathEnemyEvolution.Core.RaceTraitId;
using static WrathEnemyEvolution.Core.UniversalAffixId;

namespace WrathEnemyEvolution.Core
{
    public static class EliteEncounterCatalog
    {
        public static readonly IReadOnlyDictionary<(Guid Area, Guid Unit), (RaceTraitId RaceTrait, UniversalAffixId Affix)> Entries = Build();

        private static Dictionary<(Guid, Guid), (RaceTraitId, UniversalAffixId)> Build()
        {
            var entries = new Dictionary<(Guid, Guid), (RaceTraitId, UniversalAffixId)>();
            void Add(string area, string unit, RaceTraitId trait, UniversalAffixId affix) =>
                entries.Add((Guid.Parse(area), Guid.Parse(unit)), (trait, affix));

            // The post-tavern market Nabasu has its own boss phases.
            Add(AreaKenabresBurning, UnitMarketNecromancer, FanaticSacrifice, FortifiedBarrier);
            Add(AreaDefendersHeart, UnitTavernArsonist, FanaticSacrifice, FortifiedBarrier);
            Add(AreaDefendersHeart, UnitFiendishMinotaurTwoAxes, ApexTrample, BloodRage);

            Add(AreaLostChapel, UnitNulkinethLostChapel, AbyssalBloodlust, WarCry);
            Add(AreaLostChapel, UnitLostChapelGargoyle, ApexTrample, AdaptiveCarapace);
            Add(AreaDrezenCitadelSecond, UnitChorussinaMiniboss, FanaticSacrifice, FortifiedBarrier);
            Add(AreaDrezenCitadelSecond, UnitChorussinaMinibossLucky, FanaticSacrifice, FortifiedBarrier);
            Add(AreaDrezenCitadelSecond, UnitEustoyriaxMiniboss, AbyssalBloodlust, AdaptiveCarapace);

            Add(AreaKohhDungeon, UnitCyborgKalavakus, OverloadCircuit, FortifiedBarrier);
            Add(AreaKohhDungeon, UnitCyborgCrusaderWorkshopBoss, OverloadCircuit, FortifiedBarrier);
            Add(AreaKohhDungeon, UnitCyborgSalamanderBoss, OverloadCircuit, BloodRage);
            Add(AreaKohhDungeon, UnitCyborgChiefFemaleBoss, OverloadCircuit, BloodRage);
            Add(AreaKohhDungeon, UnitCyborgSuccubusSorc, OverloadCircuit, SpellCounter);
            Add(AreaKohhDungeon, UnitCyborgCrusaderTank, OverloadCircuit, FortifiedBarrier);
            Add(AreaKohhDungeon, UnitCyborgCrusaderCaster, OverloadCircuit, SpellbreakerFocus);
            Add(AreaWintersun, UnitBlightedTreantBoss, ApexTrample, FortifiedBarrier);
            Add(AreaWintersun, UnitWintersunSiabrae, GraveChill, AdaptiveCarapace);
            Add(AreaWintersun, UnitWintersunSpectreDruid, GraveChill, SpellCounter);
            Add(AreaIvorySanctum, UnitEternalGuardian, RunicResonance, FortifiedBarrier);
            Add(AreaIvorySanctum, UnitEternalGuardianNoExp, RunicResonance, FortifiedBarrier);
            Add(AreaIvorySanctum, UnitIvoryIronGolem, RunicResonance, AdaptiveCarapace);

            Add(AreaAlushinyrraMediumCity, UnitCambionSlaverLeader, AbyssalBloodlust, WarCry);
            Add(AreaAlushinyrraMediumCity, UnitFleshmarketGuardCaptain, AbyssalBloodlust, WarCry);
            Add(AreaAlushinyrraMediumCity, UnitFleshmarketThanadaemon, AbyssalBloodlust, AbyssalPainLink);
            Add(AreaAlushinyrraMediumCity, UnitFleshmarketSuccubusCaster, FanaticSacrifice, SpellbreakerFocus);
            Add(AreaAlushinyrraMediumCity, UnitSarzaksisSlaver, AbyssalBloodlust, BloodRage);
            Add(AreaAlushinyrraLowerCity, UnitIncubusSlaverLeader, AbyssalBloodlust, AbyssalPainLink);
            Add(AreaAlushinyrraMediumCity, UnitDemodandMiniboss, AbyssalBloodlust, AbyssalPainLink);
            Add(AreaAlushinyrraMediumCity, UnitDemodandKineticist, AbyssalBloodlust, SpellbreakerFocus);
            Add(AreaAlushinyrraMediumCity, UnitDemodandLeader, AbyssalBloodlust, WarCry);

            Add(AreaIvoryLabyrinth, UnitPrisonDemodand, AbyssalBloodlust, WarCry);
            Add(AreaIvoryLabyrinth, UnitPrisonDemodandKineticist, AbyssalBloodlust, SpellbreakerFocus);
            Add(AreaIvoryLabyrinth, UnitPrisonAdamantineGolem, RunicResonance, FortifiedBarrier);
            Add(AreaIvoryLabyrinth, UnitPrisonMinotaurCaster, ApexTrample, SpellCounter);
            Add(AreaAreshkagalDungeon, UnitAreshkagalMummyMiniBoss, GraveChill, AdaptiveCarapace);
            Add(AreaAreshkagalDungeon, UnitAreshkagalSphinx, RunicResonance, SpellCounter);
            Add(AreaAreshkagalDungeon, UnitAreshkagalSphinxIllusionist, RunicResonance, SpellbreakerFocus);
            Add(AreaAreshkagalDungeon, UnitEnigmaMithralGolem, RunicResonance, AdaptiveCarapace);
            Add(AreaAreshkagalDungeon, UnitEnigmaMinotaur, ApexTrample, BloodRage);
            Add(AreaAreshkagalDungeon, UnitEnigmaCultistLeader, FanaticSacrifice, WarCry);

            Add(AreaThresholdOutdoor, UnitGalluAdvancedCr20, AbyssalBloodlust, SpellbreakerFocus);
            Add(AreaThresholdOutdoor, UnitGalluAdvancedCr21, AbyssalBloodlust, SpellCounter);
            Add(AreaThresholdOutdoor, UnitGalluStormcallerCr27, AbyssalBloodlust, AdaptiveCarapace);
            Add(AreaThresholdIndoor, UnitGalluStormcallerCr27, AbyssalBloodlust, AdaptiveCarapace);
            return entries;
        }
    }
}
