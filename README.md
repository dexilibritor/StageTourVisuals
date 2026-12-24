# Stage Tour Visuals

An unofficial visual mod for STAGE TOUR on Steam (Windows), for five-fret guitar. It adds richer lane colors, glowing frets, reactive edge lights, a clean note-hit effect and a small flame on held sustains. It hooks only display code: timing, input, scoring and hit windows are untouched.

Not affiliated with or endorsed by RedOctane Games. This repository contains no game files.

## Images

<img width="3840" height="2160" alt="20261224081214_2" src="https://github.com/user-attachments/assets/f47e61e0-0195-4496-aa2d-477dd454da0e" />
<img width="3840" height="2160" alt="20261224081214_1" src="https://github.com/user-attachments/assets/4a46b003-21c7-44cf-a2e6-e97efb4173f2" />
<img width="3840" height="2160" alt="20261224081211_1" src="https://github.com/user-attachments/assets/f64d4534-d5c5-4a45-9333-7ae9b87d1a74" />
<img width="3840" height="2160" alt="20261224081210_1" src="https://github.com/user-attachments/assets/5b8dc484-399c-4dd6-a059-a973113ac277" />


## Requirements
- BepInEx 6 IL2CPP (developed against build 793)
- Don't combine it with other note-color or highway-image mods.
- Offline use is recommended. The game has a file-integrity check whose scope is unknown, and this mod does not touch it.

## Install
1. Close the game.
2. Put `StageTourVisuals.dll` in `STAGE TOUR\BepInEx\plugins\StageTourVisuals\`.
3. Start the game through Steam.

**Uninstall:** delete that folder and `BepInEx\config\local.stagetour.visuals.cfg`.

## Settings
Edit `BepInEx\config\local.stagetour.visuals.cfg`, created on first launch. Changes apply from the next song.

| Setting | What it does |
|---|---|
| `Enabled` | Master switch |
| `Preset` | `Subtle`, `Standard` or `Intense` |
| `NoteColors`, `FretColors`, `Fretboard` | Recolored notes, frets and board |
| `EdgeLights`, `FretGlow`, `LaneLight` | Edge lines, fret rings and lane beams |
| `SolidNotes` | Fills the dark patch on notes with solid lane color |
| `NoteSoftness` | How much notes are toned down: `0` = brightest, `1` = default, `2` = softest |
| `DeepFrets` | 3D-rendered frets that pop up on hits and sustains. `false` restores the game's own buttons |
| `FretStyle` | `Rim` (bright rim, darker glass center), `Arcade` (solid glossy button) or `Glass` (see-through tinted center) |
| `HitEffects` | `false` restores the game's original hit effect |
| `HitStyle` | `Pulse` (the button lights up with a pulse inside it) or `Sparks` |
| `SustainThroughFret` | Runs a held sustain's beam through the raised button |
| `SustainFlame` | Small flame in the button while a sustain is held: `Crown` (default), `Smooth`, `Lively` or `Off` |
| `SustainFlameSpeed` | How fast that flame moves, from `0.5` (slowest) to `3` (fastest). Default `2.5`; `1` is the speed in 0.9.8. Affects nothing else |
| `SteadySustains` | Keeps a sustain on screen to its real end when the game counts it complete a little early, and fades out one you let go early. Restart the game after changing it |
| `HideMissedSustains` | Hides the tail of a sustain you missed |
| `Green`, `Red`, `Yellow`, `Blue`, `Orange` | Lane colors as `#RRGGBB` |

## Build
Install the .NET SDK (6 or newer) and run the game once with BepInEx, so the `interop` folder exists. Then:

```
dotnet build -c Release -p:GameDir="E:\SteamLibrary\steamapps\common\STAGE TOUR"
```

The result is `bin\Release\net6.0\StageTourVisuals.dll`. Close the game before copying it into the plugin folder.

## Where things are
| File | Purpose |
|---|---|
| `src/Plugin.cs` | Entry point, version number and the highway hooks |
| `src/Settings.cs` | Config options and default colors |
| `src/Controller.cs` | Finds guitar highways and manages their lifetime |
| `src/SharedLook.cs` | Color table and recolored textures, undone when the highway closes |
| `src/Recolor.cs` | Pixel maths for recoloring |
| `src/FretArt.cs`, `src/frets_*.bin` | Rendered fret images, one set per style |
| `src/Tails.cs`, `src/TailHook.cs` | Decide how sustain tails are drawn, and hook the game's sustain drawing |
| `src/Flame.cs` | The sustain flame |
| `src/Rig.cs` | Fret glow, beams, edge lights and hit effects |
| `tools/` | Renderer and scripts that made the fret images |

For a new version, update the number in `src/Plugin.cs` and add an entry to `CHANGELOG.md`.

## Known limits
- The game was built without bloom shaders, so glow is drawn with light sprites.
- Open notes and the large "Kaboom" effect keep the game's own look.
- Lane colors are shared, so other instruments on screen also change color.
