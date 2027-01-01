# VoxelCopter

VoxelCopter is an original helicopter action game that runs entirely in the terminal. A true-colour voxel renderer draws terrain, buildings, trees, water, enemies, and your aircraft with the upper-half-block character (`▀`, U+2580), so each cell shows two stacked pixels.

Fly mission rooms from a campaign map, spend credits on upgrades, and keep progress in a local save file. Missions live in JSON, so new rooms can be added without changing code.

## Requirements

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- A terminal with 24-bit colour and UTF-8: Windows Terminal (primary), plus common Linux and macOS terminals

## Build and run

```bash
dotnet run --project src/VoxelCopter
```

From the repository root. Other useful commands:

```bash
dotnet build VoxelCopter.sln -c Release
dotnet test VoxelCopter.sln -c Release
dotnet run --project src/VoxelCopter -- --self-test
dotnet run --project src/VoxelCopter -- --screenshot shot.ppm --view play --mission 01-shakedown
```

`--screenshot` writes a binary PPM of the internal framebuffer (useful on headless machines). Convert with ImageMagick: `convert shot.ppm shot.png`.

## Controls

| Action | Keys |
| --- | --- |
| Pitch forward / back | `W` `S` or Up / Down |
| Yaw | `A` `D` or Left / Right |
| Strafe | `Q` `E` |
| Collective (climb / descend) | `R` `F` or Page Up / Page Down |
| Guns | Space |
| Rockets | `X` or Tab |
| Winch | `C` |
| Pause | `P` or Esc |
| Help | `H` |
| Menus | Arrows / WASD, Enter, Esc |
| New campaign (title) | `N` |
| Upgrades (map / debrief) | `U` |

Land on the base pad to refuel, rearm, repair, and drop rescued hostages. Land beside crates or hostages, or hover with the winch down, to pick them up.

Hold-to-fly uses key-repeat. If a terminal does not repeat a key, tap it to keep the control active.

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
  Rendering/    half-block framebuffer, raycaster, terminal output
  World/        voxels, terrain generator, models
  Entities/     helicopter, enemies, projectiles
  Missions/     JSON definitions and runtime
  Campaign/     map progress, saves, upgrades
  UI + Game/    screens, HUD, main loop
  Input/        keyboard
  Content/      campaign.json and missions
tests/VoxelCopter.Tests/
```

## Screenshot (text stand-in)

A live frame is a colour half-block image. Until a GIF is recorded from Windows Terminal, a captured PPM converted to a coarse text preview looks like this:

```
        ░░▒▒▓▓ sky ▓▓▒▒░░
     ▄▄████ ridge ████▄▄
   ▄█ trees  ▄▄ pad ▄▄  █▄
  █  ▄▄ heli ▀▀ rotor   █
 ▀▀▀▀▀▀▀▀▀▀▀▀▀▀▀▀▀▀▀▀▀▀▀▀
 FUEL [######--]  ARM [########]
```

Run the game in a colour terminal for the real view.

## License

MIT. Copyright (c) 2026 yurei-coder.
