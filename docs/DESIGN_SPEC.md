# Japanese Spring Town — design spec

A first-person walk through a small town at cherry-blossom time. No combat, no
fail state, no timer. The whole design question is "is it worth standing still
here?" — and the answer has to be yes in a dozen different places.

## Shape of the place

One continuous town, not a set of modules at offsets. The spine runs north–south
along Z; you can walk the whole thing without a loading seam or a dead end.

```
 z = +64   Station                 terminus, hipped tile roof, entrance canopy
 z = +50   Station forecourt       bus shelter, vending bank, bicycle rack, notice board
 z = +45..+19  Shopping street     terraced shopfronts both sides, the blossom tunnel
 z = +41..+15  Back alley (x -15)  sheds, crates, aircon, a machine humming to nobody
 z =  +10..-10 Central crossing    konbini, four-way junction, utility-pole cable web
 z = -22..-42  Canal street        concrete channel, footbridge, weeping cherries
 z = -44..-70  Shrine approach     two torii, stone lanterns, steps, haiden, grove
```

Beyond the playable footprint: a valley floor, four ridge layers receding into
haze, and a silhouetted far townscape. Without them the town sits on a disc in a
void.

## Scale rules

| Thing | Value |
|---|---|
| Carriageway | 4.8 m (one lane each way, tight) |
| Kerb | 160 mm wide, 140 mm high |
| Pavement | 1.9 m, with a 300 mm tactile strip set 420 mm back |
| Shop frontage | 4.4–8 m — narrow plots are what make the street read as Japanese |
| Floor heights | 3.15 m ground, 2.85 m above |
| Eye height | 1.6 m |
| Walk speed | 1.35 m/s; stroll 0.85 m/s |

Cosy beats grand. Nothing in the playable area is more than five storeys, and no
sightline runs longer than ~90 m before something interrupts it.

## What the player does

- **Walk.** Weighted, slightly slow, with a strafe lean and a breathing idle.
- **Find places.** Twelve landmarks, no markers. Walk into one and it is written
  into the journal with a line of text. `J` reads it back; the unfound ones are
  shown as blanks, so you know there is more town without being told where.
- **Interact.** Sliding doors that auto-close, drinks machines that clunk and
  drop a can, benches you can sit on, boards and objects you can read.
- **Photograph.** `F` freezes the world, drops a letterbox, and gives you a
  free-flying camera with focal length, aperture, focus distance, roll and five
  looks. `Space` writes a PNG to `user://photos`.
- **Change the light.** `[` and `]` scrub the time of day, `P` freezes it. The
  same street at 06:20, 18:10 and 22:30 is three different places.

## Interaction contract

Everything interactive is on physics layer 2, implements `IInteractable`, and
answers four questions: can I use it, what does the prompt say, what happens on
focus, what happens on use. Focus is sticky for 0.12 s so the reticle does not
flicker when you pan across an edge.

## Non-goals

Multiplayer. Combat. Inventory. Dialogue trees. NPCs — the town is empty on
purpose; the absence is the mood. Photoreal assets: everything is procedural,
and it should stay that way so the whole look can be re-graded from one file.

## Where things live

```
src/World/TimeOfDay.cs        the light — read this first
src/World/TownBuilder.cs      the layout — what is where
src/World/Gen/               generators: mesh kit, trees, buildings, props, streets
src/World/DistantScenery.cs   everything past the playable footprint
src/UI/                       HUD, journal, photo mode, hotkeys
src/Audio/ProceduralAudio.cs  every sound in the game, synthesised
shaders/                      one shader per material family
src/Dev/CaptureRig.cs         look-dev harness (see README)
```
