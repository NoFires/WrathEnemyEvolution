using System;
using System.Linq;
using WrathEnemyEvolution.Core;
using Xunit;
using static WrathEnemyEvolution.Blueprints.VanillaGuids;

namespace WrathEnemyEvolution.Tests
{
    public sealed class EliteEncounterCatalogTests
    {
        [Fact]
        public void CuratedPairs_AreAreaScopedAndExcludeBosses()
        {
            var entries = EliteEncounterCatalog.Entries;
            Assert.True(entries.Keys.Select(k => k.Area).Distinct().Count() >= 10);
            foreach (var key in entries.Keys)
            {
                Assert.NotEqual(Guid.Empty, key.Area);
                Assert.NotEqual(Guid.Empty, key.Unit);
                Assert.NotEqual(Guid.Parse(UnitMarketNabasu), key.Unit);
                Assert.NotEqual(Guid.Parse(UnitBlightmawDrezenOptional), key.Unit);
            }
            Assert.False(entries.ContainsKey((Guid.Parse(AreaPrologueLabyrinth), Guid.Parse(UnitNabasuStandard))));
            Assert.False(entries.ContainsKey((Guid.Parse(AreaAlushinyrraMediumCity), Guid.Parse(UnitGalluStormcallerCr27))));
        }

        [Theory]
        [InlineData(AreaKenabresBurning, UnitMarketNecromancer, RaceTraitId.FanaticSacrifice)]
        [InlineData(AreaDefendersHeart, UnitTavernArsonist, RaceTraitId.FanaticSacrifice)]
        [InlineData(AreaLostChapel, UnitLostChapelGargoyle, RaceTraitId.ApexTrample)]
        [InlineData(AreaDrezenCitadelSecond, UnitChorussinaMiniboss, RaceTraitId.FanaticSacrifice)]
        [InlineData(AreaKohhDungeon, UnitCyborgCrusaderTank, RaceTraitId.OverloadCircuit)]
        [InlineData(AreaWintersun, UnitWintersunSiabrae, RaceTraitId.GraveChill)]
        [InlineData(AreaIvorySanctum, UnitEternalGuardian, RaceTraitId.RunicResonance)]
        [InlineData(AreaIvorySanctum, UnitEternalGuardianNoExp, RaceTraitId.RunicResonance)]
        [InlineData(AreaAlushinyrraMediumCity, UnitFleshmarketGuardCaptain, RaceTraitId.AbyssalBloodlust)]
        [InlineData(AreaAlushinyrraMediumCity, UnitDemodandMiniboss, RaceTraitId.AbyssalBloodlust)]
        [InlineData(AreaIvoryLabyrinth, UnitPrisonDemodand, RaceTraitId.AbyssalBloodlust)]
        [InlineData(AreaAreshkagalDungeon, UnitEnigmaMithralGolem, RaceTraitId.RunicResonance)]
        [InlineData(AreaThresholdOutdoor, UnitGalluStormcallerCr27, RaceTraitId.AbyssalBloodlust)]
        [InlineData(AreaThresholdIndoor, UnitGalluStormcallerCr27, RaceTraitId.AbyssalBloodlust)]
        public void CuratedEncounters_MatchVerifiedUnitsInTheirOwnAreas(string area, string unit, RaceTraitId expected)
        {
            Assert.True(EliteEncounterCatalog.Entries.TryGetValue((Guid.Parse(area), Guid.Parse(unit)), out var loadout));
            Assert.Equal(expected, loadout.RaceTrait);
        }
    }
}
