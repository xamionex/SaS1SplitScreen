using System;
using System.Text;
using MapEdit;
using Microsoft.Xna.Framework;
using ProjectTower;
using ProjectTower.hud;
using ProjectTower.menu.levels;
using ProjectTower.player;

namespace SaS1SplitScreen
{
    /// <summary>
    /// Controller-driven on-screen name entry used by the co-op character creator. Each player has their own cursor and text.
    /// The game's normal name screen is keyboard-only, which does not work for a couch co-op player.
    /// </summary>
    internal static class OnScreenNameEntry
    {
        private static readonly string[] Cells =
        {
            "A", "B", "C", "D", "E", "F", "G",
            "H", "I", "J", "K", "L", "M", "N",
            "O", "P", "Q", "R", "S", "T", "U",
            "V", "W", "X", "Y", "Z", "0", "1",
            "2", "3", "4", "5", "6", "7", "8",
            "9", " ", "'", "-", "DEL", "DONE", "",
        };

        private const int Columns = 7;

        private sealed class State
        {
            public bool Inited;
            public StringBuilder Text = new StringBuilder(16);
            public int Cursor;
        }

        private static readonly State[] States = { new State(), new State(), new State(), new State() };

        internal static void Update(Player p, CreateCharacter cc)
        {
            if (p == null || cc == null || p.ID < 0 || p.ID >= States.Length)
            {
                return;
            }
            State state = States[p.ID];
            if (!state.Inited)
            {
                state.Inited = true;
                state.Cursor = 0;
                state.Text.Clear();
                string name = cc.nameStr != null ? cc.nameStr.ToString() : cc.name ?? string.Empty;
                state.Text.Append(name);
                Limit(state.Text);
            }
            if (p.menuMgr == null || p.menuMgr.transMode != 0)
            {
                // Ignore the button press that opened this screen while the menu is still fading in.
                return;
            }
            int cursor = state.Cursor;
            if (p.keyUp)
            {
                cursor -= Columns;
            }
            if (p.keyDown)
            {
                cursor += Columns;
            }
            if (p.keyLeft)
            {
                cursor--;
            }
            if (p.keyRight)
            {
                cursor++;
            }
            if (cursor < 0)
            {
                cursor = 0;
            }
            if (cursor >= Cells.Length)
            {
                cursor = Cells.Length - 1;
            }
            if (cursor == 41)
            {
                cursor = 40;
            }
            state.Cursor = cursor;
            if (p.keyAccept)
            {
                if (Cells[cursor] == "DEL")
                {
                    if (state.Text.Length > 0)
                    {
                        state.Text.Remove(state.Text.Length - 1, 1);
                    }
                    GameRefs.PlaySelect?.Invoke();
                }
                else if (Cells[cursor] == "DONE")
                {
                    Commit(p, cc, state);
                    GameRefs.PlayAccept?.Invoke();
                    p.menuMgr.DoLevelTrans(3);
                    return;
                }
                else if (Cells[cursor].Length == 1 && state.Text.Length < 16)
                {
                    state.Text.Append(Cells[cursor]);
                    GameRefs.PlaySelect?.Invoke();
                }
                Commit(p, cc, state);
            }
            if (p.keyBCancel)
            {
                if (state.Text.Length > 0)
                {
                    state.Text.Remove(state.Text.Length - 1, 1);
                    Commit(p, cc, state);
                    GameRefs.PlayCancel?.Invoke();
                }
                else
                {
                    p.menuMgr.DoLevelTrans(3);
                }
            }
        }

        internal static void Draw(Player p, CreateCharacter cc, float alpha, float scale)
        {
            if (p == null || cc == null || p.ID < 0 || p.ID >= States.Length)
            {
                return;
            }
            State state = States[p.ID];
            float hd = ScrollManager.GetHdFactor();
            Vector2 screen = ScrollManager.screenSize;
            int width = (int)(620f * hd);
            int height = (int)(470f * hd);
            Rectangle panel = new Rectangle((int)(screen.X / 2f - width / 2f), (int)(screen.Y / 2f - height / 2f), width, height);
            InterfaceRender.DrawRect(panel, alpha * 0.92f, 4);
            InterfaceRender.DrawRect(new Rectangle(panel.X, panel.Y, panel.Width, (int)(52f * hd)), alpha, 1);
            Text.DrawText(new StringBuilder("Character name"), new Vector2(panel.Center.X, panel.Y + 30f * hd), new Color(1f, 1f, 1f, alpha), 0.55f * hd, 1);
            Text.DrawText(state.Text, new Vector2(panel.Center.X, panel.Y + 78f * hd), new Color(1f, 0.95f, 0.7f, alpha), 0.6f * hd, 1);

            int cellW = (int)(74f * hd);
            int cellH = (int)(46f * hd);
            int gridX = panel.Center.X - (Columns * cellW) / 2;
            int gridY = panel.Y + (int)(120f * hd);
            for (int i = 0; i < Cells.Length; i++)
            {
                if (Cells[i].Length == 0)
                {
                    continue;
                }
                int row = i / Columns;
                int col = i % Columns;
                Rectangle cell = new Rectangle(gridX + col * cellW + (int)(4f * hd), gridY + row * cellH + (int)(4f * hd),
                    cellW - (int)(8f * hd), cellH - (int)(8f * hd));
                bool selected = i == state.Cursor;
                InterfaceRender.DrawRect(cell, alpha * (selected ? 0.9f : 0.35f), selected ? 1 : 0);
                Text.DrawText(new StringBuilder(Cells[i]), new Vector2(cell.Center.X, cell.Center.Y - (int)(10f * hd)),
                    new Color(1f, 1f, 1f, alpha * (selected ? 1f : 0.75f)), (Cells[i].Length > 1 ? 0.34f : 0.5f) * hd, 1);
            }
            Text.DrawText(new StringBuilder("[a] add   [b] delete   A on DONE saves"), new Vector2(panel.Center.X, panel.Bottom - (int)(26f * hd)),
                new Color(0.8f, 0.85f, 0.9f, alpha), 0.4f * hd, 1, p, 1);
        }

        internal static void Reset(Player p)
        {
            if (p != null && p.ID >= 0 && p.ID < States.Length)
            {
                States[p.ID].Inited = false;
                States[p.ID].Text.Clear();
                States[p.ID].Cursor = 0;
            }
        }

        private static void Commit(Player p, CreateCharacter cc, State state)
        {
            string text = Sanitize(state.Text.ToString());
            state.Text.Clear();
            state.Text.Append(text);
            cc.name = text.Length == 0 ? "Player" : text;
            cc.nameStr = new StringBuilder(cc.name);
            NameCharacter.NameBuffer = new StringBuilder(cc.name);
        }

        private static string Sanitize(string text)
        {
            StringBuilder result = new StringBuilder(16);
            foreach (char c in text ?? string.Empty)
            {
                if (result.Length >= 16)
                {
                    break;
                }
                if (char.IsLetterOrDigit(c) || c == ' ' || c == '\'' || c == '-')
                {
                    result.Append(c);
                }
            }
            return result.ToString().Trim();
        }

        private static void Limit(StringBuilder text)
        {
            string clean = Sanitize(text.ToString());
            text.Clear();
            text.Append(clean);
        }
    }
}
