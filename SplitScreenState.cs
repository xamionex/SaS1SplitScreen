using ProjectTower.character;
using ProjectTower.gamestate;
using ProjectTower.player;

namespace SaS1SplitScreen
{
    internal static class SplitScreenState
    {
        internal static bool AutoDisabled;

        internal static bool ModActive =>
            GlobalSettings.SplitscreenEnabled != null && GlobalSettings.SplitscreenEnabled.Value &&
            GameStateManager.gameState == 1 && GameStateManager.coopPlayerIdx > -1;

        internal static bool SplitActive => ModActive && !AutoDisabled;

        internal static bool IndependentDoorsActive =>
            ModActive && GlobalSettings.IndependentDoors != null && GlobalSettings.IndependentDoors.Value;

        internal static Player MainPlayer => GameStateManager.GetMainPlayer();

        internal static Player CoopPlayer
        {
            get
            {
                int index = GameStateManager.coopPlayerIdx;
                if (PlayerMgr.player == null || index < 0 || index >= PlayerMgr.player.Length)
                    return null;
                return PlayerMgr.player[index];
            }
        }

        internal static Character GetCharacter(Player player)
        {
            if (player == null || CharMgr.character == null ||
                player.charIdx < 0 || player.charIdx >= CharMgr.character.Length)
                return null;

            return CharMgr.character[player.charIdx];
        }

        internal static Character MainCharacter => GetCharacter(MainPlayer);
        internal static Character CoopCharacter => GetCharacter(CoopPlayer);
    }
}
