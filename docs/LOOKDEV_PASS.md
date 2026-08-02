# Look-dev — how the picture is made

Everything here is authored in code and shaders; the project ships no image, mesh
or audio assets. If a value looks arbitrary, this is where it is explained.

## The one rule

**`TimeOfDay` owns the light.** Sky shader, sun, moon, sky-fill, fog, glow, grade,
ridge haze, every emissive material and every street light read from one
interpolated keyframe. Nothing else is allowed to set those values, which is why
the sky and the fog can never disagree about what time it is.

Keys live in `src/World/TimeOfDay.cs` at 04:42, 06:21, 10:00, 16:42, **18:09
(hero)**, 19:06, 20:00 and 22:30. Sampling smoothsteps between adjacent keys and
wraps through midnight.

## Grade

| Stage | Setting | Why |
|---|---|---|
| Tonemap | AgX, exposure `0.88`, white `8.0` | Holds the sun disc and the konbini fascia without going chalky |
| Ambient | Sky source, **sky contribution `0.38`** | At the Godot default the warm sky tinted every surface orange and the authored cool ambient had no effect |
| Colour correction | 1D split-tone ramp (`AtmosphereFactory.SplitToneRamp`) | Cool shadows, warm highlights — what makes it read as golden hour rather than "everything is orange" |
| Glow | **Additive**, threshold `3.2`, weight on levels 1–2 | Bloom is for light sources only. Wide lobes on a Screen blend smeared canopy pink across the whole frame and flattened the sky — the worst artefact of the first pass |
| SSIL | intensity `0.32`, radius `2.0` | At `0.9` the canopy bounced pink onto every wall |
| Depth fog | begins `55 m`, aerial perspective `0.22` | Enough to separate the ridges, not enough to milk the street |
| Volumetric fog | density `0.006–0.011`, length `42 m` | Sun shafts through the canopy, low mist at the shrine |
| DOF | far only, `65 m` / `55 m` transition, amount `0.035` | Near blur in first person mostly just smears the pavement at your feet |

Cool shadows are not a filter: the sky-fill directional runs at `0.55–0.80`
energy in a saturated blue while the sun stays warm. The contrast between the
two is the effect.

## Sky (`shaders/sky_town.gdshader`)

Zenith → mid → horizon gradient (`horizon_falloff 6.5` keeps the blue high),
two domain-warped fbm cumulus decks with sun-gradient self-shadowing and a
silver-lining rim, high cirrus, a real sun disc with Mie glow, and a star field
that fades in with `night_blend`. Sun direction comes from C#, never from
`LIGHT0_DIRECTION`, so the sky and the DirectionalLight cannot drift apart.

Gotcha: `return` is illegal inside a Godot `sky()` function — it fails to
compile and the background silently goes black.

## Trees (`src/World/Gen/TreeBuilder.cs`, `shaders/sakura_blossom.gdshader`)

A recursive branch skeleton swept into tube meshes, then **620–980 blossom
cross-cards** per tree as a MultiMesh. Card size is ~0.5 m: the first pass used
1 m cards and the trees read as pink beach balls on sticks.

Per-instance data:

- instance **colour** — rgb cluster tint, alpha = how close to the canopy surface
- instance **custom** — xyz canopy volume normal (encoded), w wind phase

The shader blends the geometric normal heavily toward that volume normal, so a
flat card lights like part of a soft mass. Wrap diffuse + back-scatter +
view-dependent translucency give the backlit glow. Canopies cast shadows — the
dappled light on the road is worth the cost.

The cluster alpha texture is painted at load in `TextureFactory`: 30 five-lobed
blossoms scattered within 80 % of the card, so nothing touches the card edge and
gets clipped into a visible rectangle.

## Ground

`ground_asphalt` — worley aggregate, repair patches, crack network, polished tire
paths, gutter wetness, and a normal derived from the height field by finite
difference so raking sun catches the texture.

`ground_concrete` — world-space slab grid with per-slab tone variation, chipped
seams, rain staining, joint moss, plus tactile-paving modes (dots and bars) for
the 点字ブロック strips.

## Facades

One shader, six modes (plaster, ceramic tile, wood siding, corrugated steel,
poured concrete, painted panel), projecting wall-space coordinates per face so
untextured box geometry gains material identity. On top: rain streaks under
sills, splash grime rising off the pavement, broad soiling patches, sun bleaching
on sky-facing surfaces.

Plaster crazing is gated behind a low-frequency mask — ungated, a whole wall of
hairline cracks reads as crocodile skin.

## Windows

`window_interior` ray-marches the view direction against a virtual room box
behind each pane (interior mapping), so a flat quad shows walls, floor, ceiling,
a back shelf and a lamp. Per-pane seed / lit level / curtain amount ride in the
vertex colour. Glass adds fresnel sky reflection and edge grime on top.

## Signage

Sign panels and cloth carry **abstract stroke glyphs** arranged in CJK-style
columns — deliberately non-representational marks that read as signage at street
distance without pretending to be real text.

## Audio

Nothing is sampled. `ProceduralAudio` synthesises 16-bit PCM at load: footsteps
are impact transients plus surface-specific resonance and scuff (dry leaves get
individual crackles), wind is two decorrelated pink-noise layers on a slow swell,
the furin chime is a struck bar with inharmonic partials, birds are swept sine
pairs, and the konbini door plays a falling major third.

## Performance notes

- One material per surface type; each building merges into 4–6 meshes.
- Blossoms are MultiMesh — one draw call per tree.
- Sky radiance is `Incremental` at 128 px, so the fbm never runs at full rate.
- Petals are three layers (drift, gust burst, settled MultiMesh) that follow the
  camera on a 4 m grid rather than blanketing the town.
