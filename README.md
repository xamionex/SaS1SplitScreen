# SaS1SplitScreen

Note: AI was used for writing some of the code in this mod

Enables the split-screen co-op render path that already exists in Salt and Sanctuary. The path
was present in the decompile but never enabled by the game.

This mod is part of the Salt and Sacrifice mod port for Salt and Sanctuary. It requires
[SaltedBepInEx](https://github.com/xamionex/SaltedBepInEx).

## Features

- Salt and Sacrifice style menu co-op: Player 2 joins from the main menu with a
  controller and gets the right half of the menu. Both players pick Load Game or New Game
  independently, so Load/Load, Load/New, New/Load and New/New all work.
- On-screen character naming for the co-op creators. The keyboard name screen is skipped for
  both players.
- When either player creates a new character, both start at the vanilla new-game start and play
  the intro. A loaded character keeps their gear and progress.
- Co-op characters follow the sellsword hiring rules: same enhanced/classic mode, seed, and
  Random Items and Random Monsters challenges, not dead, and no challenge run.
- Player 2 can leave the menu with Exit or cancel without starting the game. Player 1 can then
  start alone.
- Co-op progress sync: Player 2's save follows the host's checkpoints, and the host's world
  progress and sanctuary claims can be merged or replaced. Player 2's stats, gear, salt and
  inventory stay their own.
- Loot modes: Shared gives both players every pickup, Personal gives each player what they pick
  with keys, brands and materials still shared, and Vanilla keeps the sellsword salt/shard
  replacement.
- With SaS1Tweaks, its Save Characters On Leave setting (default Off) controls whether Player 1,
  Player 2 or both are written when Player 2 leaves an in-game session.
- Boss arenas activate for the co-op player even when Player 1 is far, and completed arenas no
  longer reactivate or pull the camera to a stale target.
- The host camera recovers if a vanquish or arena sequence leaves it at the map origin.
- Left/right split for local co-op.
- Zoom is always shared while split. Player 1's camera sets the zoom for both halves, including
  during boss intros and arena takeovers. There is no per-player zoom setting.
- Reuses the vanilla render targets, viewport and camera setup.
- Auto-disable near shared views, when the game takes over the camera, or when the setting is
  turned off. A boss or camera takeover keeps the shared view until it ends; the merge starts
  only while the players are close.
- Independent layer doors, per-half camera takeover, split-aware 3D sound (P2 layer audio,
  centralized or per-half panning) and per-half HUD fixes.
- Settings live in Mod Options under the Split Screen tab, or in the BepInEx config file.

## Install

1. Install SaltedBepInEx and check that the game starts through `run_bepinex.sh`.
2. Copy `amione.SaS1SplitScreen.dll` into `BepInEx/plugins/SaS1SplitScreen/`.
3. Start a local co-op game. Disable the setting in Mods to return to the shared screen.

## Notes

- This enables an unfinished vanilla path. Expect rough edges in menus, dialogs, HUD elements
  and boss effects.
- Only the left/right split is supported.
- Steam remote co-op is unchanged. This is for local co-op.
- Menu co-op needs Player 2 to use a gamepad. Player 1 can stay on keyboard and mouse. Press A
  or Start on a controller at the main menu to join.
- First Controller Can Be Player 2 (on by default): when Player 1 starts with the keyboard or
  mouse, the first controller can join as Player 2. If it does not join, it controls Player 1
  together with the keyboard once the game starts. Starting with the controller still makes it
  Player 1, and then a second controller is needed. Connect the controller before Player 1 starts.
- Player 2's enhanced/classic mode, seed and challenge settings lock to Player 1's. Class,
  appearance, supplies and name are free.
- Challenge runs (hardcore, loadout, armor, shield or healing challenges) cannot be joined.
  Player 2 can leave and Player 1 can start the run alone.
- Co-op progress settings live in Mod Options under Split Screen, Co-op Progress. Sync Progress
  Merge keeps Player 2's own world progress and adds the host's; Replace overwrites Player 2's
  world progress and checkpoint with the host's; Vanilla leaves the stock sellsword save behavior.
- Sanctuary Sync merges or replaces the host's claimed sanctuaries, pilgrims and visit counts the
  same way. Player 2's creed standing, creed levels and NG+ tier stay personal.
- Player 2's save is written alongside the host's at sanctuary rests, sanctuary claims, fast
  travel, death and end-game transitions. Force-closing the game loses unsaved progress just like
  solo play.
- Saving on co-op leave needs SaS1Tweaks. The game already saves both characters when quitting
  through its own menus.
- Shared loot duplicates chest, map and enemy pickups for both players. Personal keeps first-come
  loot; keys, brands and materials are still shared so neither player is locked out. Vanilla keeps
  the salt/health shard replacement for Player 2.
- If Player 2's saved character has unusable placeholder inventory entries, they are skipped for
  the co-op load so the game's hire check does not crash. The save list itself is left unchanged.
- Auto-disable and independent doors are new behavior. The checks below cover the split behavior,
  the arena handoff and the co-op progress settings.
- Independent doors keep the triggering player on the new layer. The boss arena pull still moves
  the other player into the arena.
- Portal glow lists are kept per player, so indoor and outdoor door glows stay visible in P2's half
  when the players are far apart.
- When the split activates, an uninitialized P2 camera is placed on the co-op character instead of
  starting at the map origin.
- Split audio accepts positional sounds on either player's layer. Centralized Audio is on by
  default and plays all 3D sounds centered for both players. Turn it off to pan each player's
  sounds into their own half, or turn Split Sound Panning off for vanilla midpoint panning. Music,
  UI sounds and other non-positional sounds stay centered and follow the main player's area.
- The render target guard restores the backbuffer after each half. Without it the second half
  leaves splitScreenTarg[1] bound, the composite and HUD draw into that half target, the backbuffer
  stops updating and exiting while split disposes a target that is still bound.
- The SaS2 F11 views and render-pass diagnostics are not ported. This mod has no diagnostics
  setting.

## In-game checks

1. Enable split while P2 is far away. The P2 half must start on P2 with no pan from the map
   origin.
2. A boss intro triggered by P2 starts from P1's camera correctly, the cutscene scroll does not
   double-advance, and fast travel does not auto-merge mid-warp.
3. P2 enters a boss arena while P1 is far and not in another arena. The boss fight must start and
   P1 must be pulled in.
4. Kill a boss with P2 inside the arena and P1 outside. The arena must not keep reactivating after
   the vanquish, and the host camera must stay on P1.
5. Rest at a sanctuary in co-op, then load P2 solo. P2 must start at the same sanctuary with the
   host's world progress and their own gear, level and inventory.
6. In Shared loot, have P2 open a chest; both players must receive the real item. In Personal, only
   P2 receives it while keys and brands still reach both.
7. P2 leaves through the in-game co-op bell. The configured character saves must be written before
   the split closes.
8. P1 sits at a sanctuary and P2 walks to the first tower boss. The boss must spawn and the fight
   must start.
9. With Auto-Disable When Close off, resting at a sanctuary with both players together must keep
   the split view.
10. During a boss takeover, moving the players apart must keep the shared view until the takeover
    ends.

## Build

The `lib/` folder must contain the game and BepInEx assemblies and is ignored by git.

    mkdir -p lib
    GAME="/path/to/Salt and Sanctuary"
    cp "$GAME/Salt.exe" "$GAME/FNA.dll" "$GAME/Steamworks.NET.dll" lib/
    cp "$GAME/BepInEx/core/"*.dll lib/
    cp ../SaS1ModOptions/SaS1ModOptions/plugins/amione.SaS1ModOptions.dll lib/
    dotnet build -c Release

The release is written to `SaS1SplitScreen.zip`.
