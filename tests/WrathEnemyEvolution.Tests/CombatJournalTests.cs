using System.Linq;
using WrathEnemyEvolution.Core;
using Xunit;

namespace WrathEnemyEvolution.Tests
{
    public sealed class CombatJournalTests
    {
        [Fact]
        public void KeepsOnlyRecentMessagesInBothLanguages()
        {
            var journal = new CombatJournal();
            for (int i = 0; i < 100; i++)
                journal.Add(i, $"cn{i}", $"en{i}");
            Assert.Equal(16, journal.Entries.Count);
            Assert.Equal(84f, journal.Entries.First().Seconds);
            Assert.Equal("cn99", journal.Entries.Last().Cn);
            Assert.Equal("en99", journal.Entries.Last().En);
        }

        [Fact]
        public void FirstEventCanPrecedePartyJoinWithoutLosingTheOpeningWarning()
        {
            var journal = new CombatJournal();
            journal.Add(2, "before", "before");
            journal.Finish();
            Assert.True(journal.Finished);
            Assert.Single(journal.Entries);
            journal.Add(0, "warning", "warning");
            journal.Begin();
            Assert.False(journal.Finished);
            Assert.Equal("warning", Assert.Single(journal.Entries).En);
        }

        [Fact]
        public void SilentCombatAndAreaChangesDoNotDisplayOldInformation()
        {
            var journal = new CombatJournal();
            journal.Add(3, "before", "before");
            journal.Finish();
            journal.Begin();
            Assert.Empty(journal.Entries);
            journal.Add(8, "after", "after");
            journal.Clear();
            Assert.Empty(journal.Entries);
            Assert.False(journal.Finished);
        }
    }
}
