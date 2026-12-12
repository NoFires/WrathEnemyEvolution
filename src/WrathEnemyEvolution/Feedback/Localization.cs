using WrathEnemyEvolution.Core;

namespace WrathEnemyEvolution.Feedback
{
    public static class Localization
    {
        public static string Tr(bool zh, string cnText, string enText)
        {
            return zh ? cnText : enText;
        }

        public static string Role(bool zh, RoleArchetype role) => role switch
        {
            RoleArchetype.MeleeVanguard => Tr(zh, "重装前排", "Vanguard"),
            RoleArchetype.SkirmisherAssassin => Tr(zh, "影袭猎手", "Assassin"),
            RoleArchetype.RangedSniper => Tr(zh, "远程狙击", "Sniper"),
            RoleArchetype.ArcaneController => Tr(zh, "奥术控场", "Arcane controller"),
            RoleArchetype.DivineSupport => Tr(zh, "破魔神术", "Divine support"),
            RoleArchetype.CommanderBoss => Tr(zh, "战阵指挥", "Commander"),
            _ => role.ToString()
        };
    }
}
