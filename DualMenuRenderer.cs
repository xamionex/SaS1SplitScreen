using System;
using System.Text;
using MapEdit;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ProjectTower;
using ProjectTower.gamestate;
using ProjectTower.hud;
using ProjectTower.menu;
using ProjectTower.player;

namespace SaS1SplitScreen
{
    /// <summary>
    /// Draws both players' menus side by side while Player 2 is in the pre-game menu. Player 1 is on the left, Player 2 is on the right.
    /// Each menu is drawn into its own half-screen viewport, so the game's animated menu background is preserved.
    /// </summary>
    internal static class DualMenuRenderer
    {
        private static bool _rendering;

        internal static bool Active => MenuCoopJoin.MenusDual && GameRefs.MenuDraw != null;

        /// <summary>True when the game's normal single-menu draw must be skipped for this menu manager.</summary>
        internal static bool Suppress(MenuMgr mgr)
        {
            if (!Active || _rendering || mgr == null)
            {
                return false;
            }
            Player main = MenuCoopJoin.MainPlayer;
            return main != null && mgr == main.menuMgr;
        }

        /// <summary>
        /// Renders Player 2's character creator preview before the game paints the menu background. Player 1's preview is prepared by the game itself.
        /// </summary>
        internal static void PrepareCoopCreator(GraphicsDevice device)
        {
            if (!Active || device == null)
            {
                return;
            }
            Player p2 = MenuCoopJoin.P2;
            if (p2 == null || p2.menuMgr == null)
            {
                return;
            }
            try
            {
                PrepareCreator(p2, device);
            }
            catch (Exception ex)
            {
                SaS1SplitScreen.Instance?.Log.LogError("[Menu Co-op] Preparing Player 2's creator failed: " + ex);
            }
        }

        internal static void Draw(GraphicsDevice device)
        {
            if (!Active || device == null)
            {
                return;
            }
            Player p1 = MenuCoopJoin.MainPlayer;
            Player p2 = MenuCoopJoin.P2;
            if (p1 == null || p2 == null)
            {
                return;
            }
            Vector2 total = ScrollManager.totalScreenSize;
            if (total.X <= 1f || total.Y <= 1f)
            {
                total = ScrollManager.screenSize;
            }
            if (total.X <= 1f || total.Y <= 1f)
            {
                return;
            }
            int halfWidth = (int)(total.X / 2f);
            int height = (int)total.Y;
            RenderTargetBinding[] savedTargets = device.GetRenderTargets();
            Viewport savedViewport = device.Viewport;
            Vector2 savedScreen = ScrollManager.screenSize;
            Vector2 savedTl = ScrollManager.tL;
            Vector2 savedBr = ScrollManager.bR;
            try
            {
                DrawBackdrop(total, halfWidth);
                DrawPlayerMenu(device, p1, 0, halfWidth, height);
                DrawPlayerMenu(device, p2, halfWidth, halfWidth, height);
            }
            finally
            {
                device.Viewport = savedViewport;
                ScrollManager.screenSize = savedScreen;
                ScrollManager.tL = savedTl;
                ScrollManager.bR = savedBr;
                ScrollManager.UpdateCannedValues();
                device.SetRenderTargets(savedTargets);
            }
            DrawOverlays(total, halfWidth);
        }

        private static void DrawBackdrop(Vector2 total, int halfWidth)
        {
            try
            {
                SpriteTools.BeginAlpha();
                try
                {
                    SpriteTools.sprite.Draw(Game1.nullTex, new Rectangle(0, 0, (int)total.X, (int)total.Y), new Color(0f, 0f, 0f, 0.35f));
                    SpriteTools.sprite.Draw(Game1.nullTex, new Rectangle(halfWidth - 1, 0, 2, (int)total.Y), new Color(1f, 1f, 1f, 0.12f));
                }
                finally
                {
                    SpriteTools.End();
                }
            }
            catch (Exception ex)
            {
                SaS1SplitScreen.Instance?.Log.LogError("[Menu Co-op] Backdrop failed: " + ex);
            }
        }

        private static void DrawPlayerMenu(GraphicsDevice device, Player p, int x, int width, int height)
        {
            device.Viewport = new Viewport(x, 0, width, height);
            ScrollManager.screenSize = new Vector2(width, height);
            ScrollManager.UpdateCannedValues();
            try
            {
                SpriteTools.BeginAlpha();
                try
                {
                    _rendering = true;
                    try
                    {
                        GameRefs.MenuDraw(p.menuMgr, 1f, default(Rectangle));
                    }
                    finally
                    {
                        _rendering = false;
                    }
                }
                finally
                {
                    SpriteTools.End();
                }
            }
            catch (Exception ex)
            {
                SaS1SplitScreen.Instance?.Log.LogError("[Menu Co-op] Drawing the menu for " + p.ID + " failed: " + ex);
            }
        }

        private static void PrepareCreator(Player p, GraphicsDevice device)
        {
            MenuMgr menu = p.menuMgr;
            if (menu == null || GameRefs.PrepareCreateCharacter == null)
            {
                return;
            }
            bool creator = menu.curLev == 3;
            if (!creator && menu.curLev >= 0 && menu.curLev < menu.menuLevel.Length && menu.menuLevel[menu.curLev] != null)
            {
                creator = menu.menuLevel[menu.curLev].showParent == 3;
            }
            if (creator)
            {
                GameRefs.PrepareCreateCharacter(menu, p, device);
            }
        }

        private static void DrawOverlays(Vector2 total, float halfWidth)
        {
            try
            {
                Player p1 = MenuCoopJoin.MainPlayer;
                Player p2 = MenuCoopJoin.P2;
                if (p1 == null || !MenuCoopJoin.P2InMenu)
                {
                    return;
                }
                StringBuilder line = new StringBuilder(96);
                SpriteTools.BeginAlpha();
                try
                {
                    line.Clear().Append("Player 1");
                    Text.DrawText(line, new Vector2(halfWidth / 2f, 24f), new Color(0.85f, 0.9f, 1f, 0.8f), 0.38f, 1);
                    if (p2 != null)
                    {
                        line.Clear().Append("Player 2");
                        Text.DrawText(line, new Vector2(halfWidth + halfWidth / 2f, 24f), new Color(0.85f, 0.9f, 1f, 0.8f), 0.38f, 1);
                    }
                    if (MenuCoopJoin.P1Ready && !MenuCoopJoin.P2Ready)
                    {
                        DrawWaiting(line, halfWidth / 2f, total.Y - 42f, "READY - waiting for Player 2", p1);
                    }
                    else if (MenuCoopJoin.P2Ready && !MenuCoopJoin.P1Ready)
                    {
                        DrawWaiting(line, halfWidth + halfWidth / 2f, total.Y - 42f, "READY - waiting for Player 1", p2 ?? p1);
                    }
                }
                finally
                {
                    SpriteTools.End();
                }
            }
            catch (Exception ex)
            {
                SaS1SplitScreen.Instance?.Log.LogError("[Menu Co-op] Overlay failed: " + ex);
            }
        }

        internal static void DrawJoinHint()
        {
            if (!MenuCoopJoin.Enabled || MenuCoopJoin.P2InMenu)
            {
                return;
            }
            if (GameStateManager.gameState != 0 && GameStateManager.gameState != 2)
            {
                return;
            }
            Player main = MenuCoopJoin.MainPlayer;
            if (main == null || main.menuMgr == null)
            {
                return;
            }
            if (main.menuMgr.curLev != 1 && main.menuMgr.curLev != 15)
            {
                return;
            }
            if (main.menuMgr.transMode != 0 || !SecondPadConnected(main))
            {
                return;
            }
            Vector2 total = ScrollManager.totalScreenSize;
            if (total.X <= 1f || total.Y <= 1f)
            {
                total = ScrollManager.screenSize;
            }
            try
            {
                StringBuilder line = new StringBuilder(96).Append("[a]/Start on controller 2: Player 2 joins");
                SpriteTools.BeginAlpha();
                try
                {
                    Text.DrawText(line, new Vector2(total.X / 2f, total.Y - 42f), new Color(0.8f, 0.9f, 1f, 0.9f), 0.45f, 1, main, 1);
                }
                finally
                {
                    SpriteTools.End();
                }
            }
            catch (Exception ex)
            {
                SaS1SplitScreen.Instance?.Log.LogError("[Menu Co-op] Join hint failed: " + ex);
            }
        }

        private static void DrawWaiting(StringBuilder line, float x, float y, string text, Player p)
        {
            line.Clear().Append(text);
            Text.DrawText(line, new Vector2(x, y), new Color(1f, 0.9f, 0.6f, 1f), 0.45f, 1, p, 1);
        }

        private static bool SecondPadConnected(Player main)
        {
            for (int i = 0; i < 4; i++)
            {
                if (main != null && main.gamepadIdx == i)
                {
                    continue;
                }
                if (GamePad.GetState((PlayerIndex)i).IsConnected)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
