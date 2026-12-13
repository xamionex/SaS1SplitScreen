using System;
using System.Collections.Generic;
using HarmonyLib;
using LootEdit;
using LootEdit.loot;
using ProjectTower.game;
using ProjectTower.gamestate;
using ProjectTower.map.pickups;
using ProjectTower.player;

namespace SaS1SplitScreen
{
    /// <summary>
    /// Local co-op pickup rules. Shared gives both players the real item; Personal gives the picker
    /// the real item and leaves shared progress items (keys, brands, materials) available to both.
    /// Vanilla keeps the game's sellsword salt/shard replacement.
    /// </summary>
    [HarmonyPatch]
    internal static class CoopLootSync
    {
        private static readonly HashSet<Pickup> HandledThisFrame = new HashSet<Pickup>();
        private static bool _loggedLoot;

        [HarmonyPatch(typeof(GameUpdate), "Update")]
        [HarmonyPrefix]
        private static void GameUpdate_Prefix()
        {
            HandledThisFrame.Clear();
        }

        [HarmonyPatch(typeof(Pickup), "AddToInv")]
        [HarmonyPrefix]
        private static bool AddToInv_Prefix(Pickup __instance, Player p, ref bool __state)
        {
            __state = false;
            try
            {
                if (__instance == null || p == null || !CoopProgress.LocalCoopActive)
                {
                    return true;
                }
                CoopLootMode mode = CoopProgress.LootMode;
                if (mode == CoopLootMode.Vanilla)
                {
                    return true;
                }

                // Character-specific pickups must reach the right player even when they are the
                // second call. Leave the ineligible call unmarked so it does not consume the pickup.
                if (__instance.flag == "#chp#" && p.ID != GameStateManager.coopPlayerIdx)
                {
                    return true;
                }
                if (__instance.flag == "#mhp#" && p.ID != GameStateManager.mainPlayerIdx)
                {
                    return true;
                }

                if (!_loggedLoot)
                {
                    _loggedLoot = true;
                    SaS1SplitScreen.Instance?.Log.LogInfo("[Co-op Loot] " + mode + " loot active for local co-op.");
                }

                bool first = HandledThisFrame.Add(__instance);
                bool shared = IsSharedPickup(__instance);
                if (!first && mode == CoopLootMode.Personal && !shared)
                {
                    // The picker already received this item. Do not hand it to the other player.
                    return false;
                }

                if (first && mode == CoopLootMode.Personal && !shared && __instance.flag != null
                    && __instance.flag != "#mhp#" && __instance.flag != "#chp#")
                {
                    // The world state still records the pickup for both players, so nothing respawns.
                    AddPickedFlag(CoopProgress.MainPlayer, __instance.flag);
                    AddPickedFlag(CoopProgress.CoopPlayer, __instance.flag);
                }

                if (p.ID == GameStateManager.coopPlayerIdx && !__instance.isSharedDrop)
                {
                    // Treat the coop player's copy as shared for this call only, so the game gives
                    // the real item instead of salt or a health shard.
                    __instance.isSharedDrop = true;
                    __state = true;
                }
                return true;
            }
            catch (Exception ex)
            {
                SaS1SplitScreen.Instance?.Log.LogWarning("[Co-op Loot] Pickup handling failed: " + ex.Message);
                return true;
            }
        }

        [HarmonyPatch(typeof(Pickup), "AddToInv")]
        [HarmonyPostfix]
        private static void AddToInv_Postfix(Pickup __instance, bool __state)
        {
            if (__state && __instance != null)
            {
                __instance.isSharedDrop = false;
            }
        }

        [HarmonyPatch(typeof(Pickup), "CheckIsShared")]
        [HarmonyPostfix]
        private static void CheckIsShared_Postfix(Pickup __instance)
        {
            try
            {
                if (__instance == null || __instance.loot == null || __instance.isSharedDrop)
                {
                    return;
                }
                if (!CoopProgress.LocalCoopActive || CoopProgress.LootMode == CoopLootMode.Vanilla)
                {
                    return;
                }
                InvLoot[] loot = __instance.loot;
                for (int i = 0; i < loot.Length; i++)
                {
                    InvLoot item = loot[i];
                    if (item == null || item.category != LootCatalog.CATEGORY_RING)
                    {
                        continue;
                    }
                    LootCategory category = LootCatalog.category != null && item.category < LootCatalog.category.Length
                        ? LootCatalog.category[item.category]
                        : null;
                    if (category == null || category.loot == null || item.catalogIdx < 0 || item.catalogIdx >= category.loot.Length)
                    {
                        continue;
                    }
                    LootDef def = category.loot[item.catalogIdx];
                    if (def != null && def.type == 2)
                    {
                        // Brands and runes unlock traversal and must reach both local players.
                        __instance.isSharedDrop = true;
                        return;
                    }
                }
            }
            catch (Exception ex)
            {
                SaS1SplitScreen.Instance?.Log.LogWarning("[Co-op Loot] Brand sharing check failed: " + ex.Message);
            }
        }

        private static void AddPickedFlag(Player p, string flag)
        {
            if (p == null || p.flags == null || flag == null)
            {
                return;
            }
            string picked = flag + "_pkp";
            if (!p.flags.Contains(picked))
            {
                p.flags.Add(picked);
            }
        }

        private static bool IsSharedPickup(Pickup pickup)
        {
            if (pickup == null)
            {
                return false;
            }
            if (pickup.isSharedDrop)
            {
                return true;
            }
            InvLoot[] loot = pickup.loot;
            if (loot == null)
            {
                return false;
            }
            for (int i = 0; i < loot.Length; i++)
            {
                InvLoot item = loot[i];
                if (item == null || item.category != LootCatalog.CATEGORY_RING)
                {
                    continue;
                }
                LootCategory category = LootCatalog.category != null && item.category < LootCatalog.category.Length
                    ? LootCatalog.category[item.category]
                    : null;
                if (category == null || category.loot == null || item.catalogIdx < 0 || item.catalogIdx >= category.loot.Length)
                {
                    continue;
                }
                LootDef def = category.loot[item.catalogIdx];
                if (def != null && def.type == 2)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
