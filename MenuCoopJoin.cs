using System;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using MapEdit;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using ProjectTower;
using ProjectTower.character;
using ProjectTower.gamestate;
using ProjectTower.hud;
using ProjectTower.menu;
using ProjectTower.menu.levels;
using ProjectTower.menu.levels.createCharacter;
using ProjectTower.player;
using ProjectTower.player.challenges;
using ProjectTower.steam;
using ProjectTower.storage;
using LootEdit;
using LootEdit.loot;

namespace SaS1SplitScreen
{
    /// <summary>
    /// Salt and Sacrifice style menu co-op. Player 2 gets their own menu on the right side and can load or create a character before the game starts.
    /// Player 1 keeps the left menu and decides the world; Player 2 decides only how they join.
    /// </summary>
    internal static class MenuCoopJoin
    {
        internal enum Flow
        {
            None,
            Load,
            New,
        }

        internal static bool P2InMenu;
        internal static Player P2;
        internal static int P2Pad = -1;

        internal static Flow P1Flow;
        internal static Flow P2Flow;
        internal static int P1DataIdx = -1;
        internal static int P2DataIdx = -1;
        internal static int P1NewSlot = -1;
        internal static int P2NewSlot = -1;
        internal static bool P1Ready;
        internal static bool P2Ready;
        internal static bool Starting;

        private static float _joinGrace;
        private static CharEquipment _p2Stash;
        private static bool _failed;
        private static int _acceptPad = -1;
        private static bool _acceptHeld;
        private static bool _startPending;

        internal static bool Enabled => GlobalSettings.JoinFromMainMenu != null && GlobalSettings.JoinFromMainMenu.Value;

        internal static bool SavesLoading =>
            Game1.charSaveList == null || Game1.charSaveList.charSaveChar == null ||
            StorageJobMgr.busy || StorageJobMgr.jobWorking || StorageJobMgr.GetJobCount() > 0;

        internal static bool MenusDual =>
            P2InMenu && P2 != null && P2.active &&
            (GameStateManager.gameState == 0 || GameStateManager.gameState == 2);

        internal static Player MainPlayer => PlayerById(GameStateManager.mainPlayerIdx);

        internal static Player PlayerById(int id)
        {
            Player[] players = PlayerMgr.player;
            return players != null && id >= 0 && id < players.Length ? players[id] : null;
        }

        internal static bool IsCoopMenuPlayer(Player p)
        {
            return P2InMenu && p != null && (p == MainPlayer || p == P2);
        }

        internal static void OnMenuUpdated(MenuMgr mgr)
        {
            if (_failed)
            {
                return;
            }
            try
            {
                OnMenuUpdatedInner(mgr);
            }
            catch (Exception ex)
            {
                _failed = true;
                Warn("Menu co-op failed and was disabled for this session: " + ex);
                try
                {
                    if (P2InMenu && P2 != null)
                    {
                        P2.Deactivate();
                    }
                }
                catch
                {
                }
                ClearState();
            }
        }

        /// <summary>
        /// The game runs the menu update once more during the Exit to Desktop countdown. Player 2's menu
        /// is still on the Press Start level, so a button press there would restart the game and leave the
        /// split targets behind. Press Start must never act while the game is running, and the quit
        /// countdown does not need menu input.
        /// </summary>
        internal static bool SkipGameplayMenu(MenuMgr mgr)
        {
            return mgr != null && GameStateManager.gameState == 1 &&
                (mgr.curLev == 0 || GameStateManager.quitFrame > 0f);
        }

        /// <summary>
        /// Drops Player 2's input during the first moments after joining, so the button press that joined does not also act inside their menu.
        /// </summary>
        internal static void BeforeMenuUpdate(MenuMgr mgr)
        {
            if (_joinGrace <= 0f || !P2InMenu || P2 == null || mgr == null || mgr != P2.menuMgr)
            {
                return;
            }
            P2.keyAccept = false;
            P2.keyBCancel = false;
            P2.keyUp = false;
            P2.keyDown = false;
            P2.keyLeft = false;
            P2.keyRight = false;
            P2.keyQueueAccept = false;
            P2.keyQueueCancel = false;
            P2.keyXInfo = false;
            P2.keyYToggle = false;
        }

        private static void OnMenuUpdatedInner(MenuMgr mgr)
        {
            if (gameStateChanged())
            {
                return;
            }
            Player main = MainPlayer;
            if (mgr == null || main == null || Owner(mgr) != main)
            {
                return;
            }
            if (!Enabled)
            {
                if (P2InMenu)
                {
                    LeaveP2("the menu join setting is off");
                }
                return;
            }
            if (GameStateManager.gameState != 0 && GameStateManager.gameState != 2)
            {
                return;
            }
            if (main.menuMgr.curLev == 0)
            {
                if (P2InMenu)
                {
                    LeaveP2("back at the Press Start screen");
                }
                return;
            }
            if (!P2InMenu)
            {
                TryJoinFromPad();
                return;
            }
            if (_joinGrace > 0f)
            {
                _joinGrace -= ProjectTower.Game1.frameTime;
            }
            GamePadState pad = GamePad.GetState((PlayerIndex)P2Pad);
            if (P2Pad > -1 && !pad.IsConnected)
            {
                LeaveP2("the controller disconnected");
                return;
            }
            // P2 can abandon a new character from the root of the creator with B.
            if (P2.menuMgr.curLev == 3 && P2.keyBCancel && P2.menuMgr.transMode == 0)
            {
                LeaveP2("Player 2 left the creator");
            }
        }

        private static bool gameStateChanged()
        {
            if (GameStateManager.gameState == 1 && P2InMenu)
            {
                // The game started; the start pipeline clears the menu state itself.
                return true;
            }
            return false;
        }

        private static void TryJoinFromPad()
        {
            if (!GameStateManager.activeFocus || GameRefs.GetAcceptGamepadIdx == null)
            {
                return;
            }
            int pad = GameRefs.GetAcceptGamepadIdx(false);
            if (pad < 0)
            {
                _acceptPad = -1;
                _acceptHeld = false;
                return;
            }
            if (pad == _acceptPad && _acceptHeld)
            {
                // The button that closed Player 2's menu must be released before it can join again.
                return;
            }
            Player main = MainPlayer;
            if (main == null || main.gamepadIdx == pad)
            {
                return;
            }
            Player player = GameRefs.GetPlayerFromGamepad != null ? GameRefs.GetPlayerFromGamepad(pad) : null;
            if (player == null || player == main)
            {
                return;
            }
            _acceptPad = pad;
            _acceptHeld = true;
            P2 = player;
            P2Pad = pad;
            P2InMenu = true;
            P2.Activate(pad);
            ResetMenuToMain(P2);
            ResetPlayerFlow(P2);
            AdoptExistingP1Flow(main);
            _joinGrace = 0.35f;
            // The vanilla Press Start menu accepts through MenuLevel.PlayConfirm, which plays the accept cue.
            GameRefs.PlayAccept?.Invoke();
            Info("Player 2 joined from the main menu (controller " + pad + ").");
        }

        /// <summary>
        /// Player 1 may already be inside the creator when Player 2 joins. Track that flow so Player 1 is not left waiting on a start that never happens.
        /// The vanilla keyboard name screen is moved into the creator so both players get the on-screen name entry.
        /// </summary>
        private static void AdoptExistingP1Flow(Player p1)
        {
            if (P1Flow != Flow.None || p1 == null || p1.menuMgr == null)
            {
                return;
            }
            if (p1.menuMgr.curLev == 16)
            {
                ConvertNameScreenToCreator(p1);
                return;
            }
            if (!IsCreatorLevel(p1.menuMgr))
            {
                return;
            }
            int slot = p1.dataIdx >= 0 ? p1.dataIdx : AllocSlot(p1);
            if (slot < 0)
            {
                return;
            }
            p1.dataIdx = slot;
            P1Flow = Flow.New;
            P1NewSlot = slot;
            P1DataIdx = slot;
            Info("Player 1 was already creating a character in slot " + slot + ".");
        }

        private static bool IsCreatorLevel(MenuMgr mgr)
        {
            if (mgr.curLev == 3)
            {
                return true;
            }
            if (mgr.curLev >= 0 && mgr.curLev < mgr.menuLevel.Length && mgr.menuLevel[mgr.curLev] != null)
            {
                return mgr.menuLevel[mgr.curLev].showParent == 3;
            }
            return false;
        }

        private static void ConvertNameScreenToCreator(Player p)
        {
            CreateCharacter cc = (CreateCharacter)p.menuMgr.menuLevel[3];
            cc.Init(p);
            string typed = NameCharacter.NameBuffer != null ? NameCharacter.NameBuffer.ToString() : null;
            if (!string.IsNullOrEmpty(typed))
            {
                cc.name = typed;
            }
            else if (string.IsNullOrEmpty(cc.name))
            {
                cc.name = DefaultName(p);
            }
            cc.name = SanitizeName(cc.name);
            cc.nameStr = new StringBuilder(cc.name);
            cc.selected = 0;
            int slot = p.dataIdx >= 0 ? p.dataIdx : AllocSlot(p);
            if (slot >= 0)
            {
                p.dataIdx = slot;
                P1Flow = Flow.New;
                P1NewSlot = slot;
                P1DataIdx = slot;
            }
            OnScreenNameEntry.Reset(p);
            ResetMenuToCreator(p);
            Info("Player 1 moved from the name screen into the co-op creator.");
        }

        internal static void LeaveP2(string reason)
        {
            if (!P2InMenu || P2 == null)
            {
                ClearState();
                return;
            }
            Player p2 = P2;
            P2InMenu = false;
            try
            {
                p2.menuMgr.curLev = 0;
                p2.menuMgr.transMode = 0;
                p2.menuMgr.transFrame = 0f;
                p2.Deactivate();
                p2.gamepadIdx = -1;
            }
            catch (Exception ex)
            {
                Warn("Could not close Player 2's menu: " + ex.Message);
            }
            ClearState();
            Info("Player 2 left the menu (" + reason + ").");
        }

        internal static void ResetForPressStart()
        {
            if (P2InMenu)
            {
                LeaveP2("a new Player 1 started");
            }
            else
            {
                ClearState();
            }
        }

        private static void ClearState()
        {
            P2InMenu = false;
            P2 = null;
            P2Pad = -1;
            P1Flow = Flow.None;
            P2Flow = Flow.None;
            P1DataIdx = -1;
            P2DataIdx = -1;
            P1NewSlot = -1;
            P2NewSlot = -1;
            P1Ready = false;
            P2Ready = false;
            _p2Stash = null;
            _joinGrace = 0f;
            Starting = false;
            _startPending = false;
        }

        internal static void BeginLoadFlow(Player p)
        {
            ResetPlayerFlow(p);
            if (p == MainPlayer)
            {
                P1Flow = Flow.Load;
            }
            else if (p == P2)
            {
                P2Flow = Flow.Load;
            }
        }

        /// <summary>Starts the co-op creator for one player. Returns false when the vanilla New Game path must be skipped.</summary>
        internal static bool BeginNewFlow(Player p)
        {
            if (SavesLoading)
            {
                HUD.AddModalDialog(p.ID, "Character saves are still loading", "Wait a moment and try again.");
                return false;
            }
            int slot = AllocSlot(p);
            if (slot < 0)
            {
                HUD.AddModalDialog(p.ID, "No free character slot", "Free a character slot and try again.");
                SoundCancel();
                return false;
            }
            ResetPlayerFlow(p);
            if (p == MainPlayer)
            {
                P1Flow = Flow.New;
                P1NewSlot = slot;
                P1DataIdx = slot;
            }
            else if (p == P2)
            {
                P2Flow = Flow.New;
                P2NewSlot = slot;
                P2DataIdx = slot;
            }
            else
            {
                return false;
            }
            p.dataIdx = slot;
            CreateCharacter cc = (CreateCharacter)p.menuMgr.menuLevel[3];
            cc.Init(p);
            cc.name = DefaultName(p);
            cc.nameStr = new StringBuilder(cc.name);
            NameCharacter.NameBuffer = new StringBuilder(cc.name);
            cc.selected = 0;
            OnScreenNameEntry.Reset(p);
            ResetMenuToCreator(p);
            // The button that picked New Game must not also open the name screen in the same menu update.
            p.keyAccept = false;
            p.keyQueueAccept = false;
            Info((p == MainPlayer ? "Player 1" : "Player 2") + " is creating a character in slot " + slot + ".");
            return true;
        }

        private static int AllocSlot(Player p)
        {
            CharSaveChar[] saves = Game1.charSaveList.charSaveChar;
            if (saves == null)
            {
                return -1;
            }
            int other = p == MainPlayer ? P2NewSlot : P1NewSlot;
            for (int i = 0; i < saves.Length; i++)
            {
                if (i != other && !saves[i].exists)
                {
                    return i;
                }
            }
            return -1;
        }

        private static string DefaultName(Player p)
        {
            string name = SteamServiceMgr.name;
            if (p != MainPlayer)
            {
                if (string.IsNullOrEmpty(name) && MainPlayer != null)
                {
                    name = MainPlayer.name;
                }
                if (string.IsNullOrEmpty(name))
                {
                    name = "Player 1";
                }
                name = name + " II";
            }
            else
            {
                if (string.IsNullOrEmpty(name))
                {
                    name = "Player 1";
                }
            }
            name = SanitizeName(name);
            return name.Length > 16 ? name.Substring(0, 16) : name;
        }

        internal static string SanitizeName(string name)
        {
            StringBuilder text = new StringBuilder(16);
            foreach (char c in name ?? string.Empty)
            {
                if (text.Length >= 16)
                {
                    break;
                }
                if (char.IsLetterOrDigit(c) || c == ' ' || c == '\'' || c == '-')
                {
                    text.Append(c);
                }
            }
            string result = text.ToString().Trim();
            return result.Length == 0 ? "Player 2" : result;
        }

        private static void ResetMenuToMain(Player p)
        {
            p.menuMgr.curLev = 1;
            p.menuMgr.transMode = 0;
            p.menuMgr.transFrame = 0f;
            p.menuMgr.transLevel = 1;
            for (int i = 0; i < p.menuMgr.menuLevel.Length; i++)
            {
                if (p.menuMgr.menuLevel[i] != null)
                {
                    p.menuMgr.menuLevel[i].alpha = i == 1 ? 1f : 0f;
                }
            }
            MenuLevel main = p.menuMgr.menuLevel[1];
            main.selected = 0;
            for (int i = 0; i < main.item.Length; i++)
            {
                main.item[i].sel = i == 0 ? 1f : 0f;
            }
        }

        internal static void ResetMenuToCreator(Player p)
        {
            p.menuMgr.curLev = 3;
            p.menuMgr.transMode = 0;
            p.menuMgr.transFrame = 0f;
            p.menuMgr.transLevel = 3;
            for (int i = 0; i < p.menuMgr.menuLevel.Length; i++)
            {
                if (p.menuMgr.menuLevel[i] != null)
                {
                    p.menuMgr.menuLevel[i].alpha = i == 3 ? 1f : 0f;
                }
            }
            p.menuMgr.menuLevel[3].selected = 0;
        }

        internal static void ResetPlayerFlow(Player p)
        {
            if (p == null)
            {
                return;
            }
            if (p == MainPlayer)
            {
                P1Flow = Flow.None;
                P1DataIdx = -1;
                P1NewSlot = -1;
                P1Ready = false;
            }
            else if (p == P2)
            {
                P2Flow = Flow.None;
                P2DataIdx = -1;
                P2NewSlot = -1;
                P2Ready = false;
            }
        }

        internal static void ReadyLoad(Player p, int dataIdx)
        {
            CharSaveChar[] saves = Game1.charSaveList.charSaveChar;
            if (saves == null || dataIdx < 0 || dataIdx >= saves.Length || !saves[dataIdx].exists || saves[dataIdx].deadForever)
            {
                HUD.AddModalDialog(p.ID, "Cannot use this character", "Pick a living character from the list.");
                return;
            }
            ResetPlayerFlow(p);
            if (p == MainPlayer)
            {
                P1Flow = Flow.Load;
                P1DataIdx = dataIdx;
                P1Ready = true;
            }
            else if (p == P2)
            {
                P2Flow = Flow.Load;
                P2DataIdx = dataIdx;
                P2Ready = true;
            }
            else
            {
                return;
            }
            p.dataIdx = dataIdx;
            Info((p == MainPlayer ? "Player 1" : "Player 2") + " is ready with character slot " + dataIdx + ".");
            if (P1Ready && P2Ready)
            {
                TryStart();
            }
        }

        internal static void Unready(Player p)
        {
            if (p == MainPlayer)
            {
                P1Ready = false;
            }
            else if (p == P2)
            {
                P2Ready = false;
            }
        }

        internal static void ReadyNew(Player p)
        {
            if (p == MainPlayer && P1Flow == Flow.New)
            {
                P1Ready = true;
            }
            else if (p == P2 && P2Flow == Flow.New)
            {
                P2Ready = true;
            }
            else
            {
                return;
            }
            Info((p == MainPlayer ? "Player 1" : "Player 2") + " is ready with a new character.");
            if (P1Ready && P2Ready)
            {
                TryStart();
            }
        }

        private static void TryStart()
        {
            if (Starting || _startPending)
            {
                return;
            }
            string problem = ValidatePair();
            if (problem != null)
            {
                HUD.AddModalDialog(MainPlayer.ID, "Cannot start together", problem);
                if (P2 != null)
                {
                    P2Ready = false;
                }
                return;
            }
            // Starting inside a player's menu update lets the next player's freshly closed Press Start
            // level consume the same held button and abort the start. Run it after the menu loop instead.
            _startPending = true;
        }

        internal static void RunPendingStart()
        {
            if (!_startPending)
            {
                return;
            }
            _startPending = false;
            if (!P2InMenu || P2 == null || MainPlayer == null)
            {
                return;
            }
            string problem = ValidatePair();
            if (problem != null)
            {
                HUD.AddModalDialog(MainPlayer.ID, "Cannot start together", problem);
                P2Ready = false;
                return;
            }
            Starting = true;
            try
            {
                StartSession();
            }
            catch (Exception ex)
            {
                Warn("Co-op menu start failed: " + ex);
                try
                {
                    GameStateManager.coopPlayerIdx = -1;
                    if (P2 != null)
                    {
                        P2.Deactivate();
                    }
                    Game1.SetCoopTargs();
                }
                catch
                {
                }
                ClearStateAfterStart();
                HUD.AddModalDialog(MainPlayer.ID, "Could not start co-op", "Player 1 can continue alone. Check the log for details.");
            }
            finally
            {
                Starting = false;
            }
        }

        private static string ValidatePair()
        {
            Player p1 = MainPlayer;
            Player p2 = P2;
            if (p1 == null || p2 == null)
            {
                return "Player 1 or Player 2 is missing.";
            }
            CharSaveChar[] saves = Game1.charSaveList.charSaveChar;
            if (saves == null)
            {
                return "Character saves are not loaded.";
            }
            if (P1Flow == Flow.Load)
            {
                if (P1DataIdx < 0 || P1DataIdx >= saves.Length || !saves[P1DataIdx].exists || saves[P1DataIdx].deadForever)
                {
                    return "Pick a valid character for Player 1.";
                }
            }
            else if (P1Flow == Flow.New)
            {
                if (P1NewSlot < 0)
                {
                    return "Player 1 has no free slot for a new character.";
                }
            }
            else
            {
                return "Player 1 has not picked Load Game or New Game.";
            }
            if (P2Flow == Flow.Load)
            {
                if (P2DataIdx < 0 || P2DataIdx >= saves.Length || !saves[P2DataIdx].exists || saves[P2DataIdx].deadForever)
                {
                    return "Pick a valid character for Player 2.";
                }
                if (P1Flow == Flow.Load && P1DataIdx == P2DataIdx)
                {
                    return "Player 1 and Player 2 cannot use the same character.";
                }
                if (!CompatibleWithP1(saves[P2DataIdx]))
                {
                    return "Player 2's character must match Player 1's enhanced/classic mode, seed and challenge.";
                }
            }
            else if (P2Flow == Flow.New)
            {
                if (P2NewSlot < 0 || P2NewSlot == P1NewSlot || P2NewSlot == P1DataIdx)
                {
                    return "Player 2 has no free slot for a new character.";
                }
                PlayerChallenges p1Challenges = EffectiveP1Challenges();
                if (p1Challenges == null || GameRefs.CanCoop == null || !GameRefs.CanCoop(p1Challenges))
                {
                    return "Player 1's challenge run does not allow a second player.";
                }
            }
            else
            {
                return "Player 2 has not picked Load Game or New Game.";
            }
            return null;
        }

        private static bool CompatibleWithP1(CharSaveChar target)
        {
            Player p1 = MainPlayer;
            if (target == null || p1 == null || !target.exists || target.deadForever)
            {
                return false;
            }
            if (GameRefs.CanCoop == null || !GameRefs.CanCoop(target.p.challenge))
            {
                return false;
            }
            if (P1Flow == Flow.Load)
            {
                CharSaveChar[] saves = Game1.charSaveList.charSaveChar;
                if (P1DataIdx < 0 || P1DataIdx >= saves.Length || !saves[P1DataIdx].exists)
                {
                    return false;
                }
                CharSaveChar p1Save = saves[P1DataIdx];
                return target.p.isEnhanced == p1Save.p.isEnhanced
                    && target.p.seed == p1Save.p.seed
                    && target.p.challenge.category[5].activeChallenge == p1Save.p.challenge.category[5].activeChallenge
                    && target.p.challenge.category[6].activeChallenge == p1Save.p.challenge.category[6].activeChallenge;
            }
            return target.p.isEnhanced == p1.isEnhanced
                && target.p.seed == p1.seed
                && target.p.challenge.category[5].activeChallenge == p1.challenge.category[5].activeChallenge
                && target.p.challenge.category[6].activeChallenge == p1.challenge.category[6].activeChallenge;
        }

        private static PlayerChallenges EffectiveP1Challenges()
        {
            if (P1Flow == Flow.Load)
            {
                CharSaveChar[] saves = Game1.charSaveList.charSaveChar;
                if (saves != null && P1DataIdx >= 0 && P1DataIdx < saves.Length && saves[P1DataIdx].exists)
                {
                    return saves[P1DataIdx].p.challenge;
                }
                return null;
            }
            Player p1 = MainPlayer;
            return p1 != null ? p1.challenge : null;
        }

        /// <summary>
        /// AddCoopCharacter runs HasInvItem on the loaded character, which indexes the loot catalog directly. Some saves carry empty placeholder entries with index -1, so those skip the copy for the duration of the call.
        /// </summary>
        private static int ClearInvalidInventory(InvLoot[] inventory, List<int> cleared, List<InvLoot> saved)
        {
            if (inventory == null || LootCatalog.category == null)
            {
                return 0;
            }
            int skipped = 0;
            for (int i = 0; i < inventory.Length; i++)
            {
                InvLoot item = inventory[i];
                if (item == null || IsValidInventoryItem(item))
                {
                    continue;
                }
                cleared.Add(i);
                saved.Add(item);
                inventory[i] = null;
                skipped++;
            }
            return skipped;
        }

        private static void RestoreInventory(InvLoot[] inventory, List<int> cleared, List<InvLoot> saved)
        {
            if (inventory == null)
            {
                return;
            }
            for (int i = 0; i < cleared.Count; i++)
            {
                inventory[cleared[i]] = saved[i];
            }
        }

        private static bool IsValidInventoryItem(InvLoot item)
        {
            if (item == null || LootCatalog.category == null)
            {
                return false;
            }
            int category = item.category;
            if (category < 0 || category >= LootCatalog.category.Length)
            {
                return false;
            }
            LootDef[] loot = LootCatalog.category[category].loot;
            return loot != null && item.catalogIdx >= 0 && item.catalogIdx < loot.Length;
        }

        private static void StartSession()
        {
            Player p1 = MainPlayer;
            Player p2 = P2;
            int p1Slot = P1Flow == Flow.Load ? P1DataIdx : P1NewSlot;
            int p2Slot = P2Flow == Flow.Load ? P2DataIdx : P2NewSlot;

            // A new Player 2 character is created first, so its save and stats exist before Player 1's start resets the world.
            if (P2Flow == Flow.New)
            {
                CopySettingsToP2();
                p2.dataIdx = p2Slot;
                NewGameManager.NewGame(p2);
                _p2Stash = StashCharacter(p2);
            }

            if (P1Flow == Flow.Load)
            {
                p1.dataIdx = p1Slot;
                NewGameManager.LoadGame(p1, p1Slot);
            }
            else
            {
                p1.dataIdx = p1Slot;
                NewGameManager.NewGame(p1);
            }

            GameStateManager.coopPlayerIdx = p2.ID;
            p2.dataIdx = p2Slot;
            if (P2Flow == Flow.Load)
            {
                CharSaveChar save = Game1.charSaveList.charSaveChar[p2Slot];
                InvLoot[] savedInventory = save != null && save.p != null && save.p.playerInv != null ? save.p.playerInv.inventory : null;
                List<int> cleared = new List<int>();
                List<InvLoot> kept = new List<InvLoot>();
                int skipped = ClearInvalidInventory(savedInventory, cleared, kept);
                if (skipped > 0)
                {
                    Warn("Skipped " + skipped + " unusable inventory entries on Player 2's character.");
                }
                try
                {
                    NewGameManager.AddCoopCharacter(p2, save);
                }
                finally
                {
                    RestoreInventory(savedInventory, cleared, kept);
                }
            }
            else
            {
                ReattachNewP2();
            }

            p2.Activate(P2Pad);
            p1.menuMgr.curLev = 0;
            p1.menuMgr.transMode = 0;
            p2.menuMgr.curLev = 0;
            p2.menuMgr.transMode = 0;
            Game1.SetCoopTargs();

            bool intro = P1Flow == Flow.New || P2Flow == Flow.New;
            if (intro && P1Flow == Flow.Load)
            {
                ApplyFullIntro();
            }

            Info("Co-op started from the menu. Player 1: " + (P1Flow == Flow.Load ? "loaded slot " + p1Slot : "new slot " + p1Slot)
                + ". Player 2: " + (P2Flow == Flow.Load ? "loaded slot " + p2Slot : "new slot " + p2Slot) + ".");
            ClearStateAfterStart();
        }

        private static void CopySettingsToP2()
        {
            Player p1 = MainPlayer;
            Player p2 = P2;
            if (p1 == null || p2 == null)
            {
                return;
            }
            if (P1Flow == Flow.Load)
            {
                CharSaveChar[] saves = Game1.charSaveList.charSaveChar;
                if (P1DataIdx < 0 || P1DataIdx >= saves.Length)
                {
                    return;
                }
                Player saved = saves[P1DataIdx].p;
                p2.isEnhanced = saved.isEnhanced;
                p2.seed = saved.seed;
                for (int i = 0; i < p2.challenge.category.Length && i < saved.challenge.category.Length; i++)
                {
                    p2.challenge.category[i].activeChallenge = saved.challenge.category[i].activeChallenge;
                }
            }
            else
            {
                p2.isEnhanced = p1.isEnhanced;
                p2.seed = p1.seed;
                for (int i = 0; i < p2.challenge.category.Length && i < p1.challenge.category.Length; i++)
                {
                    p2.challenge.category[i].activeChallenge = p1.challenge.category[i].activeChallenge;
                }
            }
        }

        private static CharEquipment StashCharacter(Player p)
        {
            Character c = GameRefs.CharacterOf(p);
            if (c == null)
            {
                throw new InvalidOperationException("Player 2's new character was not created.");
            }
            CharEquipment stash = new CharEquipment(c);
            GameRefs.CopyEquipment(stash, c.equipment);
            return stash;
        }

        private static void ReattachNewP2()
        {
            Player p2 = P2;
            Character p1Char = GameRefs.CharacterOf(MainPlayer);
            if (p1Char == null || _p2Stash == null)
            {
                throw new InvalidOperationException("Player 2's new character data is missing.");
            }
            int idx = GameRefs.AddCharacter("hero", p1Char.loc, 1, p2.ID, 0);
            if (idx < 0)
            {
                throw new InvalidOperationException("No free character slot for Player 2.");
            }
            Character c = CharMgr.character[idx];
            GameRefs.SetPlayerIdx(c, p2.ID);
            GameRefs.CopyEquipment(c.equipment, _p2Stash);
            c.equipment.active = true;
            c.hp = c.stats.GetMaxHP();
            c.mp = c.stats.GetMaxMP();
            c.stamina = c.stats.GetMaxSP();
            c.loc = p1Char.loc;
            c.loc.Y = CharCols.GetGround(c.loc);
            if (GameRefs.CheckSafeSanctuary != null)
            {
                GameRefs.CheckSafeSanctuary(c, p2);
            }
            c.state = 0;
            c.dyingFrame = 0f;
            c.anim.SetAnimation("prayout");
            p2.latestBossStr = "";
            p2.camMgr.scroll = MainPlayer.camMgr.scroll;
            p2.camMgr.zoom = MainPlayer.camMgr.zoom;
            p2.zoneEnter = -1;
            p2.respawnFrame = 0f;
            p2.endGameFrame = 0f;
            p2.namelessEndFrame = 0f;
            p2.playerInv.RefreshEquipped();
            p2.challenge.ReadFlags();
            GiveCoopBell(p2);
        }

        private static void GiveCoopBell(Player p)
        {
            if (GameRefs.HasInvItem != null && GameRefs.HasInvItem(p.playerInv, "coop_bell"))
            {
                return;
            }
            InvLoot bell = new InvLoot();
            bell.InitFromName("coop_bell");
            GameRefs.AddInvLoot?.Invoke(p.playerInv, bell, false, 1);
        }

        private static void ApplyFullIntro()
        {
            Player p1 = MainPlayer;
            Player p2 = P2;
            Vector2 start = new Vector2(3377f, 4951f);
            ApplyIntroTo(p1, start);
            ApplyIntroTo(p2, start);
            ScrollManager.scroll = start;
            if (p1 != null && p1.camMgr != null)
            {
                ScrollManager.zoom = p1.camMgr.zoom;
            }
            ScrollManager.UpdateCannedValues();
            GameStateManager.newGameFrame = 1f;
            GameStateManager.SetWordsMode(0);
        }

        private static void ApplyIntroTo(Player p, Vector2 start)
        {
            Character c = GameRefs.CharacterOf(p);
            if (c == null)
            {
                return;
            }
            c.loc = start;
            c.loc.Y = CharCols.GetGround(c.loc);
            c.state = 0;
            c.dyingFrame = 0f;
            c.anim.SetAnimation("prayout");
            p.camMgr.scroll = c.loc;
            p.respawnFrame = 0f;
            p.zoneEnter = -1;
        }

        private static void ClearStateAfterStart()
        {
            P2InMenu = false;
            P2 = null;
            P2Pad = -1;
            P1Flow = Flow.None;
            P2Flow = Flow.None;
            P1DataIdx = -1;
            P2DataIdx = -1;
            P1NewSlot = -1;
            P2NewSlot = -1;
            P1Ready = false;
            P2Ready = false;
            _p2Stash = null;
            _joinGrace = 0f;
            _startPending = false;
        }

        private static void SoundCancel()
        {
            try
            {
                GameRefs.PlayCancel?.Invoke();
            }
            catch
            {
            }
        }

        private static void Info(string message) => SaS1SplitScreen.Instance?.Log.LogInfo("[Menu Co-op] " + message);
        private static void Warn(string message) => SaS1SplitScreen.Instance?.Log.LogWarning("[Menu Co-op] " + message);

        private static Player Owner(MenuMgr mgr)
        {
            try
            {
                return MenuOwner(mgr);
            }
            catch
            {
                return null;
            }
        }

        private static readonly AccessTools.FieldRef<MenuMgr, Player> MenuOwner =
            AccessTools.FieldRefAccess<MenuMgr, Player>("p");
    }
}
