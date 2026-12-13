using System;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ProjectTower.character;
using ProjectTower.map;
using ProjectTower.menu;
using ProjectTower.player;
using ProjectTower.player.challenges;

namespace SaS1SplitScreen
{
    /// <summary>
    /// Typed delegates for the game's internal members. The CLR enforces member visibility across assemblies, so these are bound once through reflection.
    /// </summary>
    internal static class GameRefs
    {
        public static readonly Func<bool, int> GetAcceptGamepadIdx =
            AccessTools.MethodDelegate<Func<bool, int>>(AccessTools.Method(typeof(PlayerMgr), "GetAcceptGamepadIdx", new[] { typeof(bool) }));

        public static readonly Func<int, Player> GetPlayerFromGamepad =
            AccessTools.MethodDelegate<Func<int, Player>>(AccessTools.Method(typeof(PlayerMgr), "GetPlayerFromGamepad", new[] { typeof(int) }));

        public static readonly Func<string, Vector2, int, int, int, int> AddCharacter =
            AccessTools.MethodDelegate<Func<string, Vector2, int, int, int, int>>(AccessTools.Method(typeof(CharMgr), "AddCharacter",
                new[] { typeof(string), typeof(Vector2), typeof(int), typeof(int), typeof(int) }));

        public static readonly Action<Character, int> SetPlayerIdx =
            AccessTools.MethodDelegate<Action<Character, int>>(AccessTools.Method(typeof(Character), "SetPlayerIdx", new[] { typeof(int) }));

        public static readonly Action<CharEquipment, CharEquipment> CopyEquipment =
            AccessTools.MethodDelegate<Action<CharEquipment, CharEquipment>>(AccessTools.Method(typeof(CharEquipment), "CopyFrom", new[] { typeof(CharEquipment) }));

        public static readonly Func<PlayerInv, string, bool> HasInvItem =
            AccessTools.MethodDelegate<Func<PlayerInv, string, bool>>(AccessTools.Method(typeof(PlayerInv), "HasInvItem", new[] { typeof(string) }));

        public static readonly Func<PlayerInv, InvLoot, bool, int, int> AddInvLoot =
            AccessTools.MethodDelegate<Func<PlayerInv, InvLoot, bool, int, int>>(AccessTools.Method(typeof(PlayerInv), "Add",
                new[] { typeof(InvLoot), typeof(bool), typeof(int) }));

        public static readonly Action<Character, Player> CheckSafeSanctuary =
            AccessTools.MethodDelegate<Action<Character, Player>>(AccessTools.Method(typeof(MapMgr), "CheckSafeSanctuary", new[] { typeof(Character), typeof(Player) }));

        public static readonly Action<MenuMgr, float, Rectangle> MenuDraw =
            AccessTools.MethodDelegate<Action<MenuMgr, float, Rectangle>>(AccessTools.Method(typeof(MenuMgr), "Draw", new[] { typeof(float), typeof(Rectangle) }));

        public static readonly Action<MenuMgr, Player, GraphicsDevice> PrepareCreateCharacter =
            AccessTools.MethodDelegate<Action<MenuMgr, Player, GraphicsDevice>>(AccessTools.Method(typeof(MenuMgr), "PrepareCreateCharacter", new[] { typeof(Player), typeof(GraphicsDevice) }));

        public static readonly Func<PlayerChallenges, bool> CanCoop =
            AccessTools.MethodDelegate<Func<PlayerChallenges, bool>>(AccessTools.Method(typeof(PlayerChallenges), "CanCoop"));

        public static readonly Action PlaySelect = AccessTools.MethodDelegate<Action>(AccessTools.Method(typeof(ProjectTower.audio.Sound), "PlaySelect"));
        public static readonly Action PlayCancel = AccessTools.MethodDelegate<Action>(AccessTools.Method(typeof(ProjectTower.audio.Sound), "PlayCancel"));
        public static readonly Action PlayAccept = AccessTools.MethodDelegate<Action>(AccessTools.Method(typeof(ProjectTower.audio.Sound), "PlayAccept"));

        public static readonly Action<Player, Character> WriteCharSave =
            AccessTools.MethodDelegate<Action<Player, Character>>(AccessTools.Method(typeof(Player), "WriteCharSave", new[] { typeof(Character) }));

        public static Character CharacterOf(Player p)
        {
            return p != null && p.charIdx >= 0 && CharMgr.character != null && p.charIdx < CharMgr.character.Length
                ? CharMgr.character[p.charIdx]
                : null;
        }
    }
}
