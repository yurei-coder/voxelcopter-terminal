# VoxelCopter

VoxelCopter is an original helicopter action game that runs entirely in the terminal. The world is drawn with a Comanche-style **Voxel Space** heightfield: columns of terrain are projected front-to-back with a per-column y-buffer, bilinear height and colour sampling, distance fog, and a horizon that pitches and rolls with the aircraft. The view is first-person from the cockpit.

The display path has three layers. A pixel canvas holds two square pixels per terminal cell. Those pixels are blitted with `▀`, using the foreground for the top pixel and the background for the bottom pixel, after the low colour bits are dropped. A screen buffer then diffs the new cells against the console and sends the changed cells in one write. The landscape itself is a large, smooth heightmap with baked sunlight and a five-colour biome palette.

Fly mission rooms from a campaign map, spend credits on upgrades, and keep progress in a local save file. Missions live in JSON, so new rooms can be added without changing code.

## Requirements

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (the .NET 9 SDK can build and run it if the .NET 8 runtime is installed)
- A terminal with 24-bit colour and UTF-8: Windows Terminal (primary), plus common Linux and macOS terminals

## Build and run

```bash
dotnet run --project src/VoxelCopter -c Release
```

From the repository root. Other useful commands:

```bash
dotnet build VoxelCopter.sln -c Release
dotnet test VoxelCopter.sln -c Release
dotnet run --project src/VoxelCopter -c Release -- --self-test
dotnet run --project src/VoxelCopter -c Release -- --screenshot shot.ppm --view play --mission 01-shakedown
```

`--screenshot` writes a binary PPM of the internal framebuffer. Convert with ImageMagick: `convert shot.ppm shot.png`.

## Controls

| Action | Keys |
| --- | --- |
| Lift off (when landed) | `W` or `R` |
| Fly forward / back | `W` `S` or Up / Down |
| Yaw | `A` `D` or Left / Right |
| Strafe | `Q` `E` |
| Collective (climb / descend) | `R` `F` or Page Up / Page Down |
| Guns | Space |
| Rockets | `X` or Tab |
| Winch | `C` |
| Input debug overlay | `I` or F3 |
| Pause | `P` or Esc |
| Help | `H` |
| Menus | Arrows / WASD, Enter, Esc |
| New campaign (title) | `N` |
| Upgrades (map / debrief) | `U` |

On Windows, held keys are read with `GetAsyncKeyState`, so Windows Terminal does not depend on key-repeat. Linux and macOS use `Console.ReadKey` with a hold window that covers the OS repeat delay.

The mission HUD shows an input overlay (`IN[win32]` or `IN[console]`) listing the keys currently detected. If the helicopter does not move, check that overlay first.

Land on the base pad to refuel, rearm, repair, and drop rescued hostages. Land beside crates or hostages, or hover with the winch down, to pick them up.

## Campaign

The overworld map shows linked mission nodes. Completing a mission unlocks its neighbours. Credits from score and mission pay buy armor, fuel, guns, rockets, and engine upgrades between sorties.

Save file:

- Windows: `%LOCALAPPDATA%\VoxelCopter\save.json`
- Linux / macOS: `~/.local/share/VoxelCopter/save.json` (or the platform local-app-data folder)

Override with the `VOXELCOPTER_SAVE` environment variable.

## Adding missions

1. Copy an existing file under `src/VoxelCopter/Content/missions/`.
2. Give it a unique `id` that matches the file name (`08-example.json` → `"id": "08-example"`).
3. Set `world`, `playerStart`, `objectives`, and any `enemies`, `pickups`, `hostages`, or `convoy`.
4. Add a node to `src/VoxelCopter/Content/campaign.json` and list the new id in another node's `unlocks` array.

Objective `type` values: `destroy`, `rescue`, `escort`, `recon`, `defend`.

Enemy `type` values: `turret`, `tank`, `chopper`.

World `biome` values: `temperate`, `coastal`, `desert`, `alpine`, `urban`.

Rebuild or `dotnet run` after adding files; content is copied next to the executable.

## Project layout

```
src/VoxelCopter/
  Rendering/    canvas, screen diff, Voxel Space heightfield, billboards, cockpit
  World/        heightmap terrain, noise, erosion, rivers
  Entities/     helicopter, enemies, projectiles
  Missions/     JSON definitions and runtime
  Campaign/     map progress, saves, upgrades
  UI + Game/    screens, HUD, main loop
  Input/        Win32 held keys, console fallback, debug overlay
  Content/      campaign.json and missions
tests/VoxelCopter.Tests/
```

## Screenshot (text stand-in)

A live frame is a colour half-block cockpit view. A coarse preview:

```
  |  canopy          + reticle          |
  |     rolling hills fade into haze    |
  |  ALT 18  SPD 12  HDG 042            |
  | [fuel] [armor]     radar     [col]  |
```

Run the game in a colour terminal for the real view.

## License

MIT. Copyright (c) 2026 yurei-coder.
