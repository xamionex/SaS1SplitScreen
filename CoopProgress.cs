using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using HarmonyLib;
using MapEdit;
using Microsoft.Xna.Framework;
using ProjectTower;
using ProjectTower.character;
using ProjectTower.gamestate;
using ProjectTower.map;
using ProjectTower.player;
using ProjectTower.sanctuary;
using ProjectTower.storage;

namespace SaS1SplitScreen
{
    internal enum CoopProgressMode
    {
        Vanilla,
        Merge,
        Replace,
    }

    internal enum CoopLootMode
    {
        Vanilla,
        Shared,
        Personal,
    }

    internal enum CoopSanctuaryMode
    {
        Vanilla,
        Merge,
        Replace,
    }

    internal enum CoopLeaveMode
    {
        Off,
        Player1,
        Player2,
        Both,
    }

    /// <summary>
    /// Keeps Player 2's character save current during local co-op. Player 2 plays in Player 1's world,
    /// so the save copy gets Player 1's checkpoint and selected world progress without changing the live players.
    /// </summary>
    internal static class CoopProgress
    {
        private static readonly AccessTools.FieldRef<StorageJob, Player> StoragePlayer =
            AccessTools.FieldRefAccess<StorageJob, Player>("storagePlayer");

        private static bool _loggedSave;
        private static bool _loggedAdapt;
        private static bool _leaveSaves;

        internal static bool LocalCoopActive =>
            GameStateManager.gameState == 1 &&
            GameStateManager.coopPlayerIdx > -1 &&
            GameStateManager.coopPlayerIdx != GameStateManager.mainPlayerIdx &&
            PlayerMgr.player != null;

        internal static Player MainPlayer => MenuCoopJoin.PlayerById(GameStateManager.mainPlayerIdx);
        internal static Player CoopPlayer => MenuCoopJoin.PlayerById(GameStateManager.coopPlayerIdx);
        internal static Character MainCharacter => GameRefs.CharacterOf(MainPlayer);
        internal static Character CoopCharacter => GameRefs.CharacterOf(CoopPlayer);

        internal static CoopProgressMode ProgressMode => ParseProgress(GlobalSettings.SyncProgress != null ? GlobalSettings.SyncProgress.Value : null);
        internal static CoopLootMode LootMode => ParseLoot(GlobalSettings.LootType != null ? GlobalSettings.LootType.Value : null);
        internal static CoopSanctuaryMode SanctuaryMode => ParseSanctuary(GlobalSettings.SanctuarySync != null ? GlobalSettings.SanctuarySync.Value : null);
        // The setting lives in SaS1Tweaks, which is optional, so it is read by reflection. Without it nothing is saved on leave.
        internal static CoopLeaveMode LeaveMode
        {
            get
            {
                Type settings = AccessTools.TypeByName("SaS1Tweaks.GlobalSettings");
                var entry = settings == null ? null
                    : AccessTools.Field(settings, "SaveOnLeave")?.GetValue(null) as ConfigEntry<string>;
                return ParseLeave(entry?.Value);
            }
        }

        internal static CoopProgressMode ParseProgress(string value)
        {
            if (string.Equals(value, GlobalSettings.ModeVanilla, StringComparison.OrdinalIgnoreCase))
                return CoopProgressMode.Vanilla;
            if (string.Equals(value, GlobalSettings.ModeReplace, StringComparison.OrdinalIgnoreCase))
                return CoopProgressMode.Replace;
            return CoopProgressMode.Merge;
        }

        internal static CoopLootMode ParseLoot(string value)
        {
            if (string.Equals(value, GlobalSettings.ModeVanilla, StringComparison.OrdinalIgnoreCase))
                return CoopLootMode.Vanilla;
            if (string.Equals(value, GlobalSettings.ModePersonal, StringComparison.OrdinalIgnoreCase))
                return CoopLootMode.Personal;
            return CoopLootMode.Shared;
        }

        internal static CoopSanctuaryMode ParseSanctuary(string value)
        {
            if (string.Equals(value, GlobalSettings.ModeVanilla, StringComparison.OrdinalIgnoreCase))
                return CoopSanctuaryMode.Vanilla;
            if (string.Equals(value, GlobalSettings.ModeReplace, StringComparison.OrdinalIgnoreCase))
                return CoopSanctuaryMode.Replace;
            return CoopSanctuaryMode.Merge;
        }

        internal static CoopLeaveMode ParseLeave(string value)
        {
            if (string.Equals(value, "Only Player 1", StringComparison.OrdinalIgnoreCase))
                return CoopLeaveMode.Player1;
            if (string.Equals(value, "Only Player 2", StringComparison.OrdinalIgnoreCase))
                return CoopLeaveMode.Player2;
            if (string.Equals(value, "Both Players", StringComparison.OrdinalIgnoreCase))
                return CoopLeaveMode.Both;
            return CoopLeaveMode.Off;
        }

        /// <summary>Player 1 saved at a normal save point. Write Player 2's character alongside it.</summary>
        internal static void OnMainSaved(Player p)
        {
            try
            {
                if (ProgressMode == CoopProgressMode.Vanilla || p == null || !LocalCoopActive || p != MainPlayer)
                {
                    return;
                }
                if (GameStateManager.quitFrame > 0f || GameStateManager.quitGameFrame > 0f)
                {
                    // The quit flows already write both characters.
                    return;
                }
                if (p.menuMgr != null && (p.menuMgr.curLev == 18 || p.menuMgr.curLev == 42))
                {
                    // End Game and Quit to Desktop write both characters themselves.
                    return;
                }
                Player coop = CoopPlayer;
                Character c = CoopCharacter;
                if (coop == null || c == null || !coop.active || coop.dataIdx < 0)
                {
                    return;
                }
                GameRefs.WriteCharSave?.Invoke(coop, c);
                if (!_loggedSave)
                {
                    _loggedSave = true;
                    Info("Player 2's save now follows the host's co-op checkpoints.");
                }
            }
            catch (Exception ex)
            {
                Warn("Could not save Player 2 alongside the host: " + ex.Message);
            }
        }

        /// <summary>Player 2 is leaving an in-game session. Save the characters selected by the leave setting.</summary>
        internal static void OnCoopDeactivating(Player p)
        {
            try
            {
                if (p == null || !LocalCoopActive || p != CoopPlayer)
                {
                    return;
                }
                if (GameStateManager.quitFrame > 0f || GameStateManager.quitGameFrame > 0f)
                {
                    return;
                }
                CoopLeaveMode mode = LeaveMode;
                if (mode == CoopLeaveMode.Off)
                {
                    return;
                }
                if (mode == CoopLeaveMode.Player1 || mode == CoopLeaveMode.Both)
                {
                    _leaveSaves = true;
                    try
                    {
                        SaveCharacter(MainPlayer, MainCharacter);
                    }
                    finally
                    {
                        _leaveSaves = false;
                    }
                }
                if (mode == CoopLeaveMode.Player2 || mode == CoopLeaveMode.Both)
                {
                    _leaveSaves = true;
                    try
                    {
                        SaveCharacter(p, CoopCharacter);
                    }
                    finally
                    {
                        _leaveSaves = false;
                    }
                }
                Info("Saved characters on co-op leave: " + mode + ".");
            }
            catch (Exception ex)
            {
                Warn("Could not save characters when Player 2 left: " + ex.Message);
            }
        }

        private static void SaveCharacter(Player p, Character c)
        {
            if (p == null || c == null || p.dataIdx < 0)
            {
                return;
            }
            GameRefs.WriteCharSave?.Invoke(p, c);
        }

        /// <summary>
        /// The save job copies the player when it is queued. Adapting that copy keeps the live co-op
        /// player untouched while the written save gets the host's checkpoint and progress.
        /// </summary>
        internal static void AdaptSaveCopy(StorageJob job, int jobType, Player player)
        {
            try
            {
                if (jobType != 0 || job == null || player == null || !LocalCoopActive)
                {
                    return;
                }
                Player coop = CoopPlayer;
                Player main = MainPlayer;
                if (coop == null || main == null || player != coop)
                {
                    if (_leaveSaves && player == main)
                    {
                        Player mainCopy = StoragePlayer(job);
                        if (mainCopy != null)
                        {
                            ApplyLastSanctuarySpawn(mainCopy, mainCopy.lastSanctuaryIdx, "Player 1");
                        }
                    }
                    return;
                }
                Player copy = StoragePlayer(job);
                if (copy == null)
                {
                    return;
                }

                CoopProgressMode progress = ProgressMode;
                if (_leaveSaves)
                {
                    // A leave save should put each character back at a sanctuary, never at the
                    // spot where the co-op session ended. Merge keeps Player 2's own checkpoint;
                    // Replace still follows the host's checkpoint, normalized to its sanctuary.
                    if (progress == CoopProgressMode.Replace)
                    {
                        copy.lastSanctuaryIdx = main.lastSanctuaryIdx;
                        ApplyWorldFlags(copy, main, progress);
                    }
                    else if (progress == CoopProgressMode.Merge)
                    {
                        ApplyWorldFlags(copy, main, progress);
                    }

                    CoopSanctuaryMode leaveSanctuary = SanctuaryMode;
                    if (leaveSanctuary != CoopSanctuaryMode.Vanilla)
                    {
                        ApplySanctuaries(copy, main, leaveSanctuary);
                    }

                    ApplyLastSanctuarySpawn(copy, copy.lastSanctuaryIdx, "Player 2");
                    Info("Player 2 leave save: " + progress + " progress, " + leaveSanctuary + " sanctuaries, "
                        + copy.flags.Count + " flags.");
                    return;
                }

                if (progress != CoopProgressMode.Vanilla)
                {
                    copy.respawnLoc = main.respawnLoc;
                    copy.sanctuaryRespawnLoc = main.sanctuaryRespawnLoc;
                    copy.lastSanctuaryIdx = main.lastSanctuaryIdx;
                    ApplyWorldFlags(copy, main, progress);
                }

                CoopSanctuaryMode sanctuary = SanctuaryMode;
                if (sanctuary != CoopSanctuaryMode.Vanilla)
                {
                    ApplySanctuaries(copy, main, sanctuary);
                }

                if (!_loggedAdapt)
                {
                    _loggedAdapt = true;
                    Info("Player 2 save sync: " + progress + " progress, " + sanctuary + " sanctuaries, checkpoint "
                        + copy.respawnLoc.X.ToString("0") + "," + copy.respawnLoc.Y.ToString("0") + ", "
                        + copy.flags.Count + " flags.");
                }
                SaS1SplitScreen.Instance?.Log.LogDebug("Adapted Player 2's save: " + progress + " progress, "
                    + sanctuary + " sanctuaries.");
            }
            catch (Exception ex)
            {
                Warn("Could not adapt Player 2's save copy: " + ex.Message);
            }
        }

        /// <summary>
        /// Puts a leave save back at the sanctuary it last used. The save file spawns at
        /// respawnLoc, so this must be the sanctuary rather than the live character position.
        /// </summary>
        private static void ApplyLastSanctuarySpawn(Player copy, int sanctuaryIdx, string who)
        {
            if (copy == null || sanctuaryIdx < 0)
            {
                return;
            }
            Sanctuary[] sanctuaries = MapMgr.sanctuaryMgr != null ? MapMgr.sanctuaryMgr.sanctuaries : null;
            if (sanctuaries == null || sanctuaryIdx >= sanctuaries.Length)
            {
                return;
            }
            Sanctuary sanctuary = sanctuaries[sanctuaryIdx];
            if (sanctuary == null)
            {
                return;
            }

            Vector2 old = copy.respawnLoc;
            Vector2 loc = sanctuary.loc;
            loc.Y = CharCols.GetGround(loc);
            copy.respawnLoc = loc;
            copy.sanctuaryRespawnLoc = loc;
            Info(who + " leave save spawn: sanctuary " + sanctuaryIdx + " at "
                + loc.X.ToString("0") + "," + loc.Y.ToString("0") + " (was "
                + old.X.ToString("0") + "," + old.Y.ToString("0") + ").");
        }

        private static void ApplyWorldFlags(Player copy, Player main, CoopProgressMode mode)
        {
            if (copy.flags == null || main.flags == null)
            {
                return;
            }
            if (mode == CoopProgressMode.Replace)
            {
                copy.flags.RemoveAll(f => !IsCharacterFlag(f));
            }
            for (int i = 0; i < main.flags.Count; i++)
            {
                string flag = main.flags[i];
                if (IsCharacterFlag(flag) || copy.flags.Contains(flag))
                {
                    continue;
                }
                copy.flags.Add(flag);
            }
        }

        private static bool IsCharacterFlag(string flag)
        {
            if (string.IsNullOrEmpty(flag))
            {
                return true;
            }
            if (flag == "___empty___" || flag == "_#_DED4EVAR_#_")
            {
                return true;
            }
            return flag.StartsWith("ch@n_", StringComparison.Ordinal);
        }

        private static void ApplySanctuaries(Player copy, Player main, CoopSanctuaryMode mode)
        {
            if (copy.sanctuaryCreed == null || main.sanctuaryCreed == null || copy.sanctuaryPilgrim == null || main.sanctuaryPilgrim == null)
            {
                return;
            }
            int count = Math.Min(copy.sanctuaryCreed.Length, main.sanctuaryCreed.Length);
            int pilgrims = Math.Min(copy.sanctuaryPilgrim.GetLength(1), main.sanctuaryPilgrim.GetLength(1));
            for (int i = 0; i < count; i++)
            {
                if (mode == CoopSanctuaryMode.Merge && main.sanctuaryCreed[i] < 0)
                {
                    continue;
                }
                copy.sanctuaryCreed[i] = main.sanctuaryCreed[i];
                for (int j = 0; j < pilgrims; j++)
                {
                    copy.sanctuaryPilgrim[i, j] = main.sanctuaryPilgrim[i, j];
                }
                if (i < copy.sanctuaryVisitCount.Length && i < main.sanctuaryVisitCount.Length)
                {
                    copy.sanctuaryVisitCount[i] = mode == CoopSanctuaryMode.Merge
                        ? Math.Max(copy.sanctuaryVisitCount[i], main.sanctuaryVisitCount[i])
                        : main.sanctuaryVisitCount[i];
                }
            }
        }

        private static void Info(string message) => SaS1SplitScreen.Instance?.Log.LogInfo("[Co-op Progress] " + message);
        private static void Warn(string message) => SaS1SplitScreen.Instance?.Log.LogWarning("[Co-op Progress] " + message);
    }

    [HarmonyPatch]
    internal static class CoopProgressPatches
    {
        [HarmonyPatch(typeof(Player), "WriteCharSave")]
        [HarmonyPostfix]
        private static void WriteCharSave_Postfix(Player __instance)
        {
            CoopProgress.OnMainSaved(__instance);
        }

        [HarmonyPatch(typeof(StorageJob), "Init")]
        [HarmonyPostfix]
        private static void Init_Postfix(StorageJob __instance, int job, Player player)
        {
            CoopProgress.AdaptSaveCopy(__instance, job, player);
        }

        [HarmonyPatch(typeof(Player), "Deactivate")]
        [HarmonyPrefix]
        private static void Deactivate_Prefix(Player __instance)
        {
            CoopProgress.OnCoopDeactivating(__instance);
        }
    }
}
