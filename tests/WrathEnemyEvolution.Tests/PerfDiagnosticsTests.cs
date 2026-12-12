using WrathEnemyEvolution.Feedback;
using Xunit;

namespace WrathEnemyEvolution.Tests
{
    public sealed class PerfDiagnosticsTests
    {
        [Fact]
        public void OnlyLastHundredValidMeasurementsContributeToBudgetReadout()
        {
            PerfDiagnostics.RecordFrameDurationMs(4000);
            for (int i = 1; i <= 100; i++)
                PerfDiagnostics.RecordFrameDurationMs(i / 10.0);
            PerfDiagnostics.RecordFrameDurationMs(double.NaN);
            PerfDiagnostics.RecordFrameDurationMs(double.PositiveInfinity);
            PerfDiagnostics.RecordFrameDurationMs(-1);
            PerfDiagnostics.GetTimingSummary(out var average, out var p99, out var peak, out var count);
            Assert.Equal(100, count);
            Assert.Equal(5.05, average, 5);
            Assert.Equal(9.9, p99);
            Assert.Equal(10.0, peak);
            Assert.Equal(10.0, PerfDiagnostics.LastWorkMs);
        }
    }
}
