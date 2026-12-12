using System;
using System.Collections.Generic;
using Kingmaker;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.PubSubSystem;
using WrathEnemyEvolution.Core;

namespace WrathEnemyEvolution.Feedback
{
    public static class CombatFeedback
    {
        internal static readonly CombatJournal Journal = new CombatJournal();
        private static readonly Dictionary<UnitEntityData, (string Text, double At)> s_LastBarks =
            new Dictionary<UnitEntityData, (string, double)>();

        public static void Reset(bool keepJournal)
        {
            s_LastBarks.Clear();
            if (keepJournal)
                Journal.Finish();
            else
                Journal.Clear();
        }

        public static void ShowBark(UnitEntityData unit, string cnText, string enText, float durationSeconds = 3.5f)
        {
            if (unit == null || !Main.IsEnabled || !Main.Settings.EnableBarks)
                return;

            try
            {
                bool zh = Main.Settings == null || Main.Settings.UseChineseUi;
                string text = Localization.Tr(zh, cnText, enText);
                double now = Game.Instance.Player.GameTime.TotalSeconds;
                if (s_LastBarks.TryGetValue(unit, out var last) && last.Text == text && now - last.At < 2.0)
                    return;
                s_LastBarks[unit] = (text, now);
                Game.Instance?.UI?.Bark(unit, text, durationSeconds);
            }
            catch (Exception ex)
            {
                Main.LogDebug($"ShowBark ignored error: {ex.Message}");
            }
        }

        public static void LogBriefing(string cnText, string enText)
        {
            if (!Main.IsEnabled || !Main.Settings.EnableCombatLog)
                return;
            try
            {
                Journal.Add(Main.CombatSeconds, cnText, enText);
                bool zh = Main.Settings == null || Main.Settings.UseChineseUi;
                string text = Localization.Tr(zh, cnText, enText);
                int end = text.IndexOf(']');
                if (text.StartsWith("[", StringComparison.Ordinal) && end > 0)
                {
                    string color = text.Contains("Boss") || text.Contains("首领") || text.Contains("阶段")
                        ? "#FFAD72" : "#74D7DA";
                    text = $"<color={color}>{text.Substring(0, end + 1)}</color>{text.Substring(end + 1)}";
                }
                EventBus.RaiseEvent((ILogMessageUIHandler h) => h.HandleLogMessage(text));
                Main.LogDebug(text);
            }
            catch (Exception ex)
            {
                Main.LogDebug($"LogBriefing ignored error: {ex.Message}");
            }
        }
    }
}
