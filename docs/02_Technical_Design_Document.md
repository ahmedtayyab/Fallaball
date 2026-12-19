# Fallaball — Technical Design Document (TDD)
*v0.1 · 2026-12-16 · Engine: Unity 6.3 LTS (6000.3.5f2)*

## 1. Technology choices
| Area | Choice | Alternatives considered | Why |
|---|---|---|---|
| Engine | Unity 6.3 LTS, C# | Godot | Your Unity background; portfolio relevance |
| Pipeline | **URP (3D Renderer), Forward, single directional light, no real-time shadows**, baked-look shaders | URP 2D Renderer w/ mesh mixing; Built-in | Mixed 3D+sprite in 2D renderer is supported in 6.3 but unmeasured on mobile; 3D renderer with ortho camera is the proven path for lit 2.5D. **Decision gate M1: benchmark both on device.** |
| Camera | Orthographic, portrait, fixed height | Perspective | Predictable 2D readability; parallax faked by layer speed |
| Gameplay physics | **Kinematic custom movement + trigger overlap checks (Physics2D or analytic AABB/circle tests)** | Rigidbody2D dynamics | Ball motion is scripted (constant fall + steering); we need determinism & no tunnelling at Overdrive speeds. Swept circle-vs-shape tests avoid fast-body misses. |
| Input | Unity Input System (EnhancedTouch) | Legacy Input | Modern, per-finger deltas, testable via simulated devices |
| UI | uGUI + TextMeshPro, Canvas split (static/dynamic) | UI Toolkit | Mature animation/tooling for game HUD; UITK revisited later |
| Config | ScriptableObjects | JSON | Editor-friendly, designer-editable |
| Events | C# events / SO event channels, no global singletons | Zenject/VContainer | Avoid over-engineering |
| Save | JSON, versioned, atomic write (tmp + replace), backup copy, checksum | PlayerPrefs, SQLite | Corruption-safe, migratable |
| Tests | Unity Test Framework (EditMode for logic, PlayMode for flows) | — | Required by brief |
| Profiling | Unity Profiler (USB), Frame Timing Manager, Memory Profiler (optional) | — | Physical-device evidence |

Not used: ECS/DOTS, Addressables (MVP only; biomes loaded via scene-additive/prefab references first, revisit at 3+ biomes), DI frameworks.

## 2. Architecture overview
```
                ┌────────────── Bootstrap (scene) ──────────────┐
                │ SaveService  SettingsService  AudioService    │
                └──────┬──────────────────────────┬─────────────┘
                       │ injected (constructor/Init)
   ┌──────────┐   ┌────▼─────┐   ┌───────────────┐   ┌──────────┐
   │ Input    ├──►│ Run      │◄──┤ World         │   │ UI       │
   │ (touch)  │   │ Controller│   │ Generator     │   │ Screens  │
   └──────────┘   │ (state m.)│   │ (chunks/pool) │   └────▲─────┘
                  └──┬────┬───┘   └───────────────┘        │ events
        ┌────────────▼┐  ┌▼───────────┐  ┌─────────────┐   │
        │ Ball        │  │ PowerUp    │  │ Atmosphere  ├───┘
        │ Controller  │  │ System     │  │ (biome/wx/  │
        │ + Collision │  │            │  │  time)      │
        └─────────────┘  └────────────┘  └─────────────┘
          Progression (XP/coins/missions) ◄─ RunResult ─ SaveService
```
Rules: gameplay code never references UI or save implementations directly (interfaces: `ISaveStore`, `IRunEvents`). Pure-C# logic classes (generation validator, economy, power-up rules, difficulty curve) live in a **runtime assembly without UnityEngine dependencies where practical** → fast EditMode tests.

## 3. Assemblies & folder layout
```
Assets/_Fallaball/
  Scripts/ Core | Gameplay | Player | World | PowerUps | Atmosphere | Progression | Save | UI | Audio | Debug(Editor+DEVELOPMENT_BUILD) 
  Data/    Balls | Biomes | Weather | PowerUps | Patterns | Economy | Difficulty | Achievements
  Prefabs/ Scenes/ (Bootstrap, Menu, Game) Art/ Audio/ Shaders/ UI/ Tests/(EditMode, PlayMode) Editor/
```
Assembly definitions: `Fallaball.Core` (pure), `Fallaball.Gameplay`, `Fallaball.UI`, `Fallaball.Editor`, `Fallaball.Tests.*`.

## 4. Major components
| Component | Responsibility |
|---|---|
| `BallController` | Applies steering + fall velocity in `FixedUpdate`-independent fixed-timestep accumulator; clamps to bounds; exposes state |
| `TouchSteering` | Converts finger delta → target x; smoothing (critically damped), sensitivity from settings |
| `CameraFollow` | Smooth-damp Y with look-ahead offset; FOV/ortho-size punch on Overdrive; reduced-motion aware |
| `RunController` | State machine: Ready → Running → Reviving → Dead → Results; owns run stats |
| `WorldGenerator` | Chooses chunk definitions by weight + difficulty, places via pooled instances, enforces bounded active chunk count (~5) |
| `ChunkValidator` | Pure logic: verifies reachable safe corridor between consecutive chunk exits (see §6) |
| `ObjectPool<T>` | Generic prefab pool; pre-warmed; no Instantiate/Destroy in run |
| `PowerUpSystem` | Category-based active-effect registry, timers, resolution order (see GDD §6) |
| `AtmosphereDirector` | Interpolates `BiomeDefinition`, `WeatherDefinition`, `TimeOfDayDefinition` into a shared `AtmosphereState` consumed by renderers, particles, audio |
| `EconomyService` / `ProgressionService` | Pure calculation of coins/XP/level from `RunResult` + SO config |
| `SaveService` | Versioned JSON, atomic writes, migration chain |
| `AudioService` | Mixer groups, pooled one-shots, music layers driven by intensity |
| `DebugConsole` | `#if UNITY_EDITOR || DEVELOPMENT_BUILD` only |

## 5. Run state machine
`Boot → Menu → Ready (countdown-free) → Running ⇄ Paused → (Reviving → Running) → Dead → Results → (Ready | Menu)`. Pause/background: `OnApplicationPause` auto-pauses with 3-2-1 resume.

## 6. Procedural world generation
- **Chunk** = vertical slice (height H = 12 units) authored as prefab with: entry/exit corridor descriptors (x-interval of guaranteed free space), hazard spawn slots, coin lines, optional power-up slot, tags (difficulty range, biome, relaxed/intense).
- **Selection:** weighted random from `ChunkPool` filtered by biome + current `DifficultyProfile` band; no chunk repeated within last N=3; seeded `System.Random` (xorshift wrapper) for Daily Challenge/replay.
- **Fairness validator:** each chunk exposes `exitCorridor` and `entryCorridor`; two chunks connect if corridors overlap by ≥ `minPassWidth` (= ball diameter × 2.4). Additional **time-to-reach check**: required lateral travel ≤ `maxLateralSpeed × (verticalGap / fallSpeed) × 0.7` (30% safety margin). Dynamic hazards (movers, gates) validated by sampling their motion at 8 phase points. Failure → reroll (max 5), else fallback "safe chunk".
- **Float precision:** world is *recycled in place*: the generator keeps a **floating origin**. When the ball's Y exceeds 5,000 units, everything shifts by −5,000 (a single transform offset applied to active objects only), while `depthMetres` is stored separately as `double`. Run length is therefore unbounded without precision loss.
- **Recycling:** chunks leaving the top of view (> 1 screen above) return to pool; background parallax layers use texture-offset/tiling, not endless geometry.
- **Biome transition:** transition chunks blend atmosphere over 8 s while hazards are kept to the previous biome's kit until the camera passes the seam.

## 7. Collision
Analytic checks in `CollisionSystem` (circle vs. AABB/rotated-rect/capsule) iterated over only the hazards in the 2–3 nearest chunks (spatial bucket by chunk). Swept test uses previous→current ball position segment (prevents tunnelling at Overdrive). Hitboxes defined per hazard prefab as small data components; forgiveness shrink factor global (SO). Using Unity Physics2D triggers is the fallback if profiling shows custom code costs more than ~0.3 ms.

## 8. Rendering & performance strategy
- Budget per frame (16.67 ms @60): CPU gameplay ≤ 3 ms, rendering CPU ≤ 5 ms, GPU ≤ 12 ms on target device class (Snapdragon 6xx/7xx, 4 GB RAM).
- Draw calls target ≤ 120, SetPass ≤ 25; SRP Batcher on; shared materials per biome; GPU instancing for repeated props; **texture atlases** + ASTC compression; max texture 1024 for props, 2048 backgrounds.
- No real-time shadows; fake contact shadow via blob decal. One main light + baked-look ambient gradient (shader-based).
- Shaders: Shader Graph lit-simple with rim light, vertex-colour palette tint; avoid transparent overdraw (particles use few large, additive-limited quads).
- Particles: global budget (Low 150 / High 400 live); pooled systems; Overdrive speed lines are a single mesh scrolled in shader.
- Post-processing: High tier only (cheap bloom, Dual/Kawase filter); Low tier none.
- **Graphics tiers:** Auto (benchmarks first 10 s after launch + monitors frame-time p95, steps down/up with hysteresis), Low, High. 30 FPS fallback; optional 120 Hz only if `Screen.currentResolution.refreshRateRatio` ≥ 120 *and* sustained p95 frame time ≤ 7.5 ms.
- GC: no allocations in steady state (pooled lists, struct events, avoid LINQ/boxing/string concat in Update); verified in Profiler (target 0 B/frame in Running).
- Android: IL2CPP, ARM64, Vulkan with GLES3 fallback (compare on device), `Application.targetFrameRate` + Frame Timing for measurement, Adaptive Performance **not** used unless needed (device-specific).

## 9. Data models (ScriptableObjects)
`BallDefinition` (id, mesh/material, price, unlock rule, trail, sfx) · `BiomeDefinition` (palette, chunk pool, props, ambient clip, weights) · `WeatherDefinition` · `TimeOfDayDefinition` (gradients, light, curves) · `PowerUpDefinition` (category, duration, params, spawn weight) · `ChunkDefinition` · `DifficultyProfile` (AnimationCurves: speed, hazard density, mover speed, gap multiplier) · `EconomyConfig` (formulas, prices) · `AchievementDefinition` · `MissionDefinition`.

## 10. Save system
`SaveData { int version; PlayerProfile profile; Inventory; Settings; Stats; DailyProgress }` → `JsonUtility`/System.Text.Json → write `save.tmp`, flush, `File.Replace(save.json, save.json.bak)`. Load order: json → bak → fresh profile. SHA-256 of payload for corruption detection (not anti-cheat). Migrations: `IMigration` chain `v1→v2…`. Storage behind `ISaveStore` (file today, cloud adapter later). Cloud/accounts: **future**, evaluate free tiers (e.g. Google Play Games Services saved games, Firebase Spark) when needed; competitive scores require server-side seed+input replay verification — client scores are untrusted.

## 11. Input
`EnhancedTouch` primary finger: relative drag; dead-zone 2 px; sensitivity 0.5–2.0; smoothing time 0.05 s; frame-rate independent via `deltaTime`-scaled damping. Alternative schemes behind `ISteeringScheme`; chosen by a playtest in M1 (plan: 3 schemes, 5 testers, record completion & preference).

## 12. Debug & tooling
Editor windows (Window/Fallaball): **Chunk Previewer/Validator**, **Balance Sheet** (economy simulation), **Atmosphere Preview**. Runtime debug overlay (dev builds): grant coins, trigger power-ups, force biome/weather/time, speed multiplier, force death/revive, FPS/GC readout. Stripped via scripting define.

## 13. Known technical risks
| ID | Risk | Mitigation |
|---|---|---|
| R-01 | Android module missing / C: space | Approval step; external SDK on D: |
| R-02 | 2.5D look vs. fill-rate on mid-range GPU | Early on-device benchmark; tiering |
| R-03 | Fast-body collision at Overdrive | Swept tests + unit tests |
| R-04 | Generator produces unfair combos | Validator + fuzz test of 100k seeds |
| R-05 | 2D Renderer mesh mixing cost | Decision gate M1 |
| R-06 | Thermal throttling in 30-min runs | Tiers, measured soak test |
| R-07 | Scope creep (biomes/VFX) | Strict MVP tiers |
| R-08 | No test phone connected | Need device before M1 |
