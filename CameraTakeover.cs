using System;
using HarmonyLib;
using ProjectTower.character;
using ProjectTower.director;
using ProjectTower.gamestate;
using ProjectTower.map;
using ProjectTower.player;

namespace SaS1SplitScreen
{
    [HarmonyPatch]
    internal static class CameraTakeover
    {
        private static readonly string[] FinisherAnims =
        {
            "takehead", "iexecute", "bexecute", "bgexecute", "shieldstomp"
        };

        internal static string GetReason()
        {
            try
            {
                if (BossToast.active)
                    return "boss intro";

                if (GameStateManager.uberDeadFrame > 0f)
                    return "wipe screen";

                string reason = PlayerTakeoverReason(SplitScreenState.MainPlayer);
                if (reason != null)
                    return reason;

                return PlayerTakeoverReason(SplitScreenState.CoopPlayer);
            }
            catch (Exception ex)
            {
                Warn("Camera takeover check failed: " + ex.Message);
                return null;
            }
        }

        private static string PlayerTakeoverReason(Player p)
        {
            if (p == null)
                return null;
            if (p.levelupFrame > 0f)
                return "level-up message";
            if (p.runeGetFrame > 0f)
                return "rune message";
            if (p.respawnFrame > 0f)
                return "respawn";
            if (p.dialog != null && p.dialog.active)
                return "dialog focus";
            if (p.camMgr != null && p.camMgr.latestArenaIdx > -1)
                return "arena";

            Character c = SplitScreenState.GetCharacter(p);
            if (c != null)
            {
                if (IsFinisher(c))
                    return "finisher";
                if (InSanctuary(c))
                    return "resting";
            }

            return null;
        }

        internal static bool IsFinisher(Character c)
        {
            if (c == null || c.anim == null)
                return false;

            string anim = c.anim.animName;
            foreach (string name in FinisherAnims)
                if (anim == name)
                    return true;

            return false;
        }

        private static bool InSanctuary(Character c)
        {
            if (MapMgr.sanctuaryMgr?.sanctuaries == null)
                return false;

            int x = (int)(c.loc.X / 64f);
            int y = (int)(c.loc.Y / 32f);
            foreach (var sanctuary in MapMgr.sanctuaryMgr.sanctuaries)
            {
                if (sanctuary == null)
                    continue;
                if (x >= sanctuary.left && x <= sanctuary.right && y >= sanctuary.top &&
                    y <= sanctuary.bottom + 1)
                    return true;
            }

            return false;
        }

        [HarmonyPatch(typeof(PlayerMgr), "Update")]
        [HarmonyPostfix]
        private static void PlayerMgr_Update_Postfix()
        {
            if (!SplitScreenState.SplitActive || GetReason() == null)
                return;

            try
            {
                Player p1 = SplitScreenState.MainPlayer;
                Player p2 = SplitScreenState.CoopPlayer;
                if (p1?.camMgr == null || p2?.camMgr == null)
                    return;

                CamMgr source = p1.camMgr;
                if (PlayerHasDirectTakeover(p2) && !PlayerHasDirectTakeover(p1))
                    source = p2.camMgr;
                else if (p2.camMgr.latestArenaIdx > -1 && p1.camMgr.latestArenaIdx < 0)
                    source = p2.camMgr;

                p1.camMgr.zoom = source.zoom;
                p2.camMgr.zoom = source.zoom;
            }
            catch (Exception ex)
            {
                Warn("Shared takeover zoom failed: " + ex.Message);
            }
        }

        private static bool PlayerHasDirectTakeover(Player p)
        {
            if (p == null)
                return false;
            if (p.levelupFrame > 0f || p.runeGetFrame > 0f || p.respawnFrame > 0f)
                return true;
            if (p.dialog != null && p.dialog.active)
                return true;

            Character c = SplitScreenState.GetCharacter(p);
            return c != null && IsFinisher(c);
        }

        private static void Warn(string message)
        {
            SaS1SplitScreen.Instance?.Log.LogWarning("[Split Screen] " + message);
        }
    }
}
