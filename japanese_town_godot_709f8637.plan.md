---
name: Japanese Town Godot
overview: Build a scenic early-spring Japanese town exploration game in the existing Godot 4.7 C# project (`smol-project`), starting with a playable vertical slice (controller + central crossing atmosphere) then expanding into the modular street layout, stylized materials, sakura VFX, and post-processing look.
todos:
  - id: phase-0-bootstrap
    content: Switch to Forward+, folder structure, Input Map, WindGlobals autoload, DESIGN_SPEC.md, confirm C# project builds
    status: completed
  - id: phase-1-controller
    content: Build Player.tscn + C# motor/look/bob/interactor/footsteps + ReticleHUD + settings Resources
    status: completed
  - id: phase-2-vertical-slice
    content: "Build VerticalSlice.tscn: crossing, shops, konbini, vending, poles, sakura proxies, surfaces, bench"
    status: completed
  - id: phase-3-lookdev
    content: Golden-hour Environment, asphalt/foliage/petal shaders, GPUParticles sakura + ground settle, wind integration
    status: completed
  - id: phase-4-modules
    content: Author M1–M8 packed scenes and assemble Town.tscn on 2m grid spine
    status: completed
  - id: phase-5-interactables
    content: Polish door/vending/inspect/bench interactions and feel-gate pass
    status: completed
isProject: false
---

# Japanese Spring Town — Godot 4.7 C# Build Plan

## Current state

- Project: [smol-project/project.godot](smol-project/project.godot) — Godot **4.7**, C# assembly `SmolProject`, Jolt Physics, essentially empty (icon only).
- Renderer is **GL Compatibility** today. The Shinkai-adjacent look (glow, soft DOF, better PBR, fog) requires **Forward+**. We will switch `renderer/rendering_method` to `forward_plus` and retarget display/stretch for 3D before any scene work.

## Locked decisions

| Decision | Choice |
|---|---|
| Engine | Godot 4.7 + C# only (no GDScript gameplay systems) |
| Renderer | Forward+ |
| Physics | Keep Jolt |
| First milestone | Vertical slice: Central Crossing + sakura canopy + konbini door + vending + bench |
| Geometry | CSG/primitives + modular `PackedScene` kits (no external asset pack dependency for v1) |
| Look | Golden-hour Environment + custom asphalt/foliage shaders + GPUParticles3D petals |
| Player | `CharacterBody3D` exploration controller (walk-only, weighted look, head-bob, soft reticle) |

## Architecture

```mermaid
flowchart TB
  subgraph player [Player]
    Motor[PlayerMotor]
    Look[PlayerLook]
    Bob[PlayerHeadBob]
    Interact[PlayerInteractor]
    Steps[PlayerFootsteps]
  end

  subgraph world [World]
    Town[TownRoot]
    Modules[StreetModules M1-M8]
    Interactables[IInteractable nodes]
    Surfaces[SurfaceType zones]
    Sakura[SakuraEmitters]
  end

  subgraph lookDev [LookDev]
    Env[WorldEnvironment]
    Mats[StylizedMaterials]
    Post[Glow Grade Fog DOF]
  end

  Motor --> Steps
  Look --> Bob
  Interact --> Interactables
  Steps --> Surfaces
  Town --> Modules
  Modules --> Sakura
  Env --> Post
  Mats --> Modules
```

### Folder layout to create

```
smol-project/
  project.godot
  SmolProject.csproj          # ensure present / regenerate via editor if needed
  docs/
    DESIGN_SPEC.md            # consolidated env + art + controller specs
  src/
    Player/
      PlayerController.cs     # orchestrator
      PlayerMotor.cs
      PlayerLook.cs
      PlayerHeadBob.cs
      PlayerInteractor.cs
      PlayerFootsteps.cs
      PlayerContext.cs
    Interaction/
      IInteractable.cs
      DoorInteractable.cs
      VendingInteractable.cs
      InspectInteractable.cs
      BenchInteractable.cs
    Audio/
      SurfaceType.cs
      SurfaceAudioLibrary.cs  # Resource
    Data/
      PlayerMoveSettings.cs   # Resource
      LookSettings.cs
      HeadBobSettings.cs
      InteractionSettings.cs
      FootstepSettings.cs
    World/
      WindGlobals.cs          # autoload: WindDir, WindStrength
  scenes/
    player/Player.tscn
    ui/ReticleHUD.tscn
    world/VerticalSlice.tscn  # first playable
    world/Town.tscn           # full assembly later
    modules/                  # M1–M8 packed scenes
    props/                    # vending, pole, noren, bench, door
  shaders/
    asphalt_damp.gdshader
    foliage_sakura.gdshader
    petal_unlit.gdshader
  materials/
  audio/footsteps/{asphalt,wood,leaves}/
  textures/                   # simple generated/placeholder maps
```

## Phase 0 — Project bootstrap

1. Switch renderer to **Forward+**; set main scene later to `VerticalSlice.tscn`.
2. Confirm C# builds (`SmolProject.csproj` + `.sln` via Godot .NET).
3. Input Map actions: `move_left/right/forward/back`, `look` (mouse motion via script), `interact`, `slow_walk`, `toggle_mouse_capture`.
4. Autoload `WindGlobals` with shared wind vector/strength for petals, cloth, foliage.
5. Write [docs/DESIGN_SPEC.md](smol-project/docs/DESIGN_SPEC.md) consolidating the three prior specs (layout, tech art, controller) as the implementation source of truth.

## Phase 1 — Exploration controller (vertical-slice blocker)

Scene hierarchy for `Player.tscn`:

```
Player (CharacterBody3D) + PlayerController.cs
├── CollisionShape3D          # capsule ~0.3r × 1.75h
├── FeetProbe (RayCast3D)     # surface detection
├── PivotYaw (Node3D)
│   └── PivotPitch (Node3D)
│       └── BobOffset (Node3D)
│           └── Camera3D      # FOV 72°
└── InteractRay (RayCast3D)   # from camera forward, 2.2m
```

**Implement in C#:**

- **PlayerMotor** — camera-relative XZ move; walk `1.35 m/s`; slow `0.85 m/s`; accel `5`, decel `10`; expose `Speed`, `IsGrounded`.
- **PlayerLook** — capture mouse; exp-smoothed yaw/pitch (`lookSmooth` ~15); pitch clamp −75…+70; sens from `LookSettings`.
- **PlayerHeadBob** — LateUpdate offset from `Speed`; amp ≤2cm; fade in/out; `ReduceMotion` scale.
- **PlayerInteractor** — raycast → `IInteractable`; sticky focus 0.12s; call `OnFocusEnter/Exit`, `Interact` on `interact`.
- **ReticleHUD** — Control with center dot/ring; idle vs active tween (modulate/scale); prompt label.
- **PlayerFootsteps** — distance stride ~0.8m; `FeetProbe` → `SurfaceType`; play from `SurfaceAudioLibrary` (placeholder WAV/OGG ok).

Wire settings as Godot `Resource` `.tres` assets so feel can be tuned in-editor.

## Phase 2 — Vertical slice world (Central Crossing)

Build `VerticalSlice.tscn` as the scenic proof:

| Element | Implementation |
|---|---|
| Road cross | CSG / MeshInstance asphalt plane ~40×40m with faint lane marks |
| Sidewalks + curb | Simple meshes; leaf drift piles at edges |
| Wooden shopfronts | Box kits + dark wood material + noren quad |
| Konbini | White box + glass door (`DoorInteractable`) + emissive canopy strip |
| Vending cluster | Emissive panels (`VendingInteractable`) |
| Utility pole + cables | Cylinder + `Path`/mesh cables for silhouette |
| Sakura canopy | 3–5 tree proxies over crossing + particle volumes |
| Bench | `BenchInteractable` sit/stand camera handoff |
| Surface zones | Area3D or mesh meta: Asphalt / Wood / Leaves |

**Sightline target:** from spawn, see cable X + konbini glow + sakura tunnel toward a shrine stub.

Scale caps from spec: cozy widths (road ~4m), landmark within 30–40m.

## Phase 3 — Atmosphere, materials, particles, post

### WorldEnvironment (golden hour)

- ProceduralSky / Sky: vibrant blue, warm horizon.
- DirectionalLight3D: low angle, color `(1.0, 0.78, 0.55)`, soft shadows.
- Fog: light aerial fog from ~40m, warm sun tint.
- Glow: enabled, low intensity, warm tint; threshold so vending + sky bloom.
- Adjustments: warm peach midtones, slight magenta bias; cool shadows.
- DOF: very light far blur (Environment DOF), near blur off.

### Shaders

- `asphalt_damp.gdshader` — roughness variation + wet mask lerp + soft env sheen (no mirror puddles).
- `foliage_sakura.gdshader` — blended volume normals, wrap lighting, pink/green SSS/transmission; shared wind vertex offset from `WindGlobals`.
- `petal_unlit.gdshader` — soft tinted unlit/alpha petals.

### Sakura GPUParticles3D

- Airfall: rate 40–80/s per volume, lifetime 6–12s, sway via particle shader/turbulence, tumble.
- Ground settle: on collide / lifetime end → short-lived sticky quads; ring buffer cap ~300 (script-managed secondary particles or MultiMesh fade).
- LOD: reduce rate by distance from player camera.

### Wind

- `WindGlobals` drives particle accel, foliage vertex, future noren `AnimatableBody`/shader sway.

## Phase 4 — Full modular town assembly

After the slice feels right, add module packed scenes and assemble `Town.tscn`:

1. **M1** Arrival / station plaza  
2. **M2** A-Street shop promenade (sakura tunnel)  
3. **M3** B-Street residential  
4. **M4** Central Crossing (promote vertical slice)  
5. **M5** C-Street riverside  
6. **M6** Alley pack (路地)  
7. **M7** Park / shrine cap  
8. **M8** Edge softeners + mountain impostor  

Snap on a **2m grid**; keep playable footprint ~180×140m. Spine: M1 → M4 → M7.

## Phase 5 — Interaction content pass

Prototype interactables in slice, then reuse across modules:

- Konbini door open/close + interior blockout  
- Vending button press → SFX + optional item feedback  
- Shelf `InspectInteractable` → short inspect overlay / camera ease  
- Bench sit → disable motor, ease camera to seat, stand to restore  

## Implementation order (build sequence)

```mermaid
flowchart LR
  P0[Phase0 Bootstrap] --> P1[Phase1 Controller]
  P1 --> P2[Phase2 VerticalSlice]
  P2 --> P3[Phase3 LookDev VFX]
  P3 --> P4[Phase4 Town Modules]
  P4 --> P5[Phase5 Interactions Polish]
```

Feel-gate before expanding town: walk the crossing under sakura, see soft bloom on vending, footsteps change asphalt→leaves, reticle activates on door/vending/bench, camera bob stays subtle at FOV 72°.

## Godot-specific notes

- Use `_PhysicsProcess` for motor; `_Process` for look; apply bob in `_Process` after look so the camera is stable.
- Prefer `PhysicsRayQueryParameters3D` from camera for interaction if ray node parenting gets awkward; keep a single collide mask `Interactable`.
- Placeholder audio: generate silence-beep replacements only if needed; otherwise ship mute-safe null checks until real soles are added.
- Avoid Compatibility-only assumptions; Forward+ is mandatory for this look.

## Out of scope for first build pass

- Multiplayer, combat, inventory meta-game  
- Photoreal scanned assets  
- Full town population / dialogue systems  
- VR
