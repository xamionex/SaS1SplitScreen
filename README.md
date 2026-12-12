# SaS1SplitScreen

Note: AI was used for writing some of the code in this mod

Enables the split-screen co-op render path that already exists in Salt and Sanctuary. The path
was present in the decompile but never enabled by the game.

This mod is part of the Salt and Sacrifice mod port for Salt and Sanctuary. It requires
[SaltedBepInEx](https://github.com/xamionex/SaltedBepInEx).

## Features

- Horizontal split for local co-op.
- Reuses the vanilla render targets, viewport and camera setup.
- Auto-disable near shared views, when the game takes over the camera, or when the setting is
  turned off.
- Independent layer doors, per-half camera takeover, split-aware 3D sound (P2 layer audio,
  centralized or per-half panning) and per-half HUD fixes.
- Settings live in Mod Options under the Split Screen tab, or in the BepInEx config file.

## Install

1. Install SaltedBepInEx and check that the game starts through `run_bepinex.sh`.
2. Copy `amione.SaS1SplitScreen.dll` into `BepInEx/plugins`.
3. Start a local co-op game. Disable the setting in Mods to return to the shared screen.

## Notes

- This enables an unfinished vanilla path. Expect rough edges in menus, dialogs, HUD elements
  and boss effects.
- Only horizontal split is supported.
- Steam remote co-op is unchanged. This is for local co-op.
- Auto-disable and independent doors are new behavior and still need in-game verification.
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

## Build

The `lib/` folder must contain the game and BepInEx assemblies and is ignored by git.

    mkdir -p lib
    GAME="/path/to/Salt and Sanctuary"
    cp "$GAME/Salt.exe" "$GAME/FNA.dll" "$GAME/Steamworks.NET.dll" lib/
    cp "$GAME/BepInEx/core/"*.dll lib/
    cp ../SaS1ModOptions/SaS1ModOptions/plugins/amione.SaS1ModOptions.dll lib/
    dotnet build -c Release

The release is written to `SaS1SplitScreen.zip`.
