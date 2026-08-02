# Japanese Spring Town

A first-person walk through a small Japanese town at cherry-blossom time.
Godot **4.7** + **C#**, Forward+.

Everything you see and hear is generated at load — no meshes, textures, or audio
files ship with the project. The town, the trees, the signage, the sky, the
footsteps and the wind chimes are all authored in code and shaders.

## Run

1. Open the project in Godot 4.7 (.NET build) with the .NET 8 SDK installed.
2. Main scene is `scenes/world/Town.tscn`.
3. `scenes/world/VerticalSlice.tscn` builds only the central crossing — much
   faster to iterate on.

## Controls

| Input | Action |
|---|---|
| WASD | Walk |
| Shift | Stroll |
| Mouse | Look |
| E / Space | Interact |
| F | Photo mode |
| J | Journal |
| H | Controls card |
| `[` `]` | Scrub time of day |
| P | Pause / resume time |
| Esc | Release the cursor |

In photo mode: WASD+QE fly, mouse look, wheel changes focal length, `[` `]`
focus distance, `,` `.` aperture, `Z` `X` looks, `R` roll, `Space` shutter.
Photos are written to `user://photos`.

## What's in the town

You arrive at the station and walk south: forecourt, then a shopping street
under a tunnel of cherry trees, then the crossing with its konbini and its web
of overhead cables, then the canal, then the shrine steps. A back alley runs
behind the shops. Twelve places are worth finding; the journal keeps count.

## Architecture

```
src/World/TimeOfDay.cs      one interpolated keyframe drives sky, sun, fog,
                            grade, ridge haze, every lamp and every sign
src/World/TownBuilder.cs    the layout: which district contains what
src/World/Gen/              MeshKit, TreeBuilder, BuildingKit, PropKit,
                            StreetKit, TextureFactory, Rng
src/World/DistantScenery.cs valley floor, ridge impostors, far townscape
src/Audio/ProceduralAudio.cs every sound, synthesised into PCM at load
src/UI/                     HUD, journal, photo mode, global hotkeys
src/Player/                 motor, look, head-bob, interactor, footsteps
shaders/                    one shader per material family
```

Two rules keep it coherent:

- **Lighting has one owner.** If it changes with the time of day, it lives in
  `TimeOfDay`. Nothing else sets fog, glow, ambient or sky.
- **Materials come from `MaterialLibrary`.** That is also how `TimeOfDay` finds
  the emissive materials it needs to animate at dusk.

See [docs/LOOKDEV_PASS.md](docs/LOOKDEV_PASS.md) for why the render settings are
what they are, and [docs/DESIGN_SPEC.md](docs/DESIGN_SPEC.md) for the layout and
scale rules.

## Look-dev harness

`src/Dev/CaptureRig.cs` drives the camera through a fixed tour and writes PNGs,
so a lighting change can be checked against ten framings in one run:

```sh
Godot_v4.7.1-stable_mono_win64_console.exe --path . --resolution 1600x900 \
  -- --capture <out_dir> --hour 18.1
```

`--hour` pins the clock so every shot in a run is under identical light. Without
it the day advances during capture. `F9` takes a one-off screenshot during
normal play.
