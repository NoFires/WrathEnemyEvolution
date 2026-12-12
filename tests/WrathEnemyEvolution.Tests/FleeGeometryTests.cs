using WrathEnemyEvolution.Core;
using Xunit;

namespace WrathEnemyEvolution.Tests
{
    public sealed class FleeGeometryTests
    {
        [Fact]
        public void ClosestFractionClampsToTheTravelledSegment()
        {
            var from = (3f, 4f);
            var to = (7f, 4f);
            Assert.Equal(0f, FleeGeometry.ClosestFraction(from, from, to));
            Assert.Equal(0f, FleeGeometry.ClosestFraction(from, to, (1f, 9f)));
            Assert.Equal(0.5f, FleeGeometry.ClosestFraction(from, to, (5f, 3f)));
            Assert.Equal(1f, FleeGeometry.ClosestFraction(from, to, (8f, 5f)));
        }

        [Fact]
        public void FleePathAvoidsPassingThroughAnIdleGroupEvenWithSafeEndpoint()
        {
            var path = new[] { (7f, 0f) };
            var camp = new[] { (3.5f, 11.8f) };
            Assert.Equal(-1, FleeGeometry.PickSafestDestination((0f, 0f), path, camp, 0f));
        }

        [Fact]
        public void FleePathCanLeaveAnIdleGroupWithoutMovingCloser()
        {
            var path = new[] { (7f, 0f) };
            var camp = new[] { (-4f, 0f) };
            Assert.Equal(0, FleeGeometry.PickSafestDestination((0f, 0f), path, camp, 0f));
        }

        [Fact]
        public void EqualSafetyKeepsDirectRouteInsteadOfLastSidewaysCandidate()
        {
            var positions = new[] { (7f, 0f), (0f, 7f) };
            Assert.Equal(0, FleeGeometry.PickSafestDestination((0f, 0f), positions, null, 1f));
        }

        [Fact]
        public void NearestAttackerMattersMoreThanCentroid()
        {
            var threats = new[] { (-3f, 0f), (3f, 0f) };
            var candidates = new[] { (6f, 0f), (0f, 5f) };
            Assert.Equal(1, FleeGeometry.PickSafestDestination((0f, 0f), candidates, null, 3f, threats: threats));
        }

        [Fact]
        public void InvalidNavmeshHitIsRejected()
        {
            var invalid = new[] { (float.PositiveInfinity, 0f), (0f, float.NaN) };
            Assert.Equal(-1, FleeGeometry.PickSafestDestination((0f, 0f), invalid, null, 2f));
        }

        [Fact]
        public void EvaluateAoOFleeRisk_BlocksWalkingFleeWhenTwoPlusMeleeAdjacentWithoutDefense()
        {
            Assert.True(FleeGeometry.EvaluateAoOFleeRisk(adjacentThreateningMeleeCount: 2, hasEscapeOrHighDefense: false));
            Assert.True(FleeGeometry.EvaluateAoOFleeRisk(adjacentThreateningMeleeCount: 3, hasEscapeOrHighDefense: false));
            Assert.False(FleeGeometry.EvaluateAoOFleeRisk(adjacentThreateningMeleeCount: 2, hasEscapeOrHighDefense: true));
            Assert.False(FleeGeometry.EvaluateAoOFleeRisk(adjacentThreateningMeleeCount: 1, hasEscapeOrHighDefense: false));
        }

        [Fact]
        public void GenerateCandidates_ProducesNineDirections()
        {
            var away = FleeGeometry.ComputeAwayDirection((5f, 0f), (0f, 0f), (1f, 0f));
            var candidates = FleeGeometry.GenerateCandidates((5f, 0f), away, 7.0f);

            Assert.Equal(9, candidates.Count);
            Assert.True(candidates[0].x > 10f);
        }

        [Fact]
        public void PickSafestDestination_RejectsUnengagedAllyDirectionAndSelectsSafeAlternative()
        {
            var anchor = (0f, 0f);
            var clamped = new[]
            {
                (12f, 0f),  // Straight back — right next to unengaged ally camp (1.4m <= 12m)!
                (2f, 16f)   // Angled away — safe from unengaged allies (18.6m > 12m)
            };
            var unengagedAllies = new[] { (13f, 1f) };

            int picked = FleeGeometry.PickSafestDestination(anchor, clamped, unengagedAllies, currentDistanceToAnchor: 2.0f);
            Assert.Equal(1, picked);
        }

        [Fact]
        public void PickSafestDestination_CorneredUnitReturnsMinusOne()
        {
            var anchor = (0f, 0f);
            var clamped = new[] { (2.5f, 0f), (2.2f, 0.5f) }; // gain < 1.5m from currentDistance 2.0m
            int picked = FleeGeometry.PickSafestDestination(anchor, clamped, new (float, float)[0], currentDistanceToAnchor: 2.0f);

            Assert.Equal(-1, picked);
        }
    }
}
