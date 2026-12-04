# Controls and Combat (Wächter, Grotto Entrance) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** The owner plays the Wächter on the iPhone through the grotto entrance: runs with a touch joystick, turns the camera by swiping, targets enemies by tapping, fights two crab groups and one thug group with auto-attack, four abilities, a dodge roll and a potion, dies and respawns, or clears the beach.

**Architecture:** A three.js-free simulation (`src/sim/`) runs at a fixed 30 Hz and owns all game rules: movement on a navigation grid, combat, enemy AI. Data (abilities, enemies, encounters) lives in `src/data/`. The render side (`src/game/`) maps sim entities to animated figures, interpolates between ticks, and turns touch input into sim commands. The look-dev scene from Plan 1 stays reachable via `?bench=1` and `?shot=N`.

**Tech Stack:** TypeScript 7, Vite 8, three 0.187.0 (WebGPURenderer, TSL), Vitest 5, @playwright/test 1.63.0, Blender bpy 5.3.0 (headless).

**Spec:** `docs/superpowers/specs/2026-12-04-echo-der-tiefe-design.md` — sections 6.2 (Kampf), 6.3 (Wächter row), 6.5 (Grotte step 1), 6.8 (Steuerung), 8.1 (Aufbau), 8.2 (Budget). Follow-ups from Plan 1: `docs/superpowers/plans/2026-12-04-lookdev-followups.md` ("Carry into the gameplay plan").

**Scope decisions (controller, recorded here because the spec leaves them open):**
- Only the Wächter is playable in this plan. It is the only class with a model; the other three classes come with their models in a later plan.
- Encounter is the grotto entrance (spec 6.5 step 1) plus one thug group, so both enemy models fight. XP, levels, loot, camp, sound, save game and the PWA come in later plans.
- One checkpoint (HeroSpawn). On hero death all enemies reset (spec 6.2: "Gegner seitdem setzen sich zurück").

## Global Constraints

- Simulation: fixed tick 30 Hz in `src/sim/`, no import of `three` anywhere under `src/sim/` or `src/data/` (spec 8.1); rendering interpolates between ticks.
- Data as TS data modules, not scattered in code (spec 8.1).
- Global cooldown 1.0 s; potion cooldown 30 s; dodge roll cooldown 6 s (spec 6.2).
- Tapping an enemy targets it; an ability without a target picks the nearest enemy in front of the hero (spec 6.2).
- No threat mechanic: every engaged enemy attacks the hero (spec 6.2).
- Landscape; left floating joystick; right screen half swipe = camera; bottom right six ability slots + dodge roll + potion; top left hero health and resource; safe areas respected; no zoom, no text selection (spec 6.8).
- Budget: ≤ 150 draw calls, ≤ 300 k triangles, ≤ 4 real-time lights, DPR ≤ 2, 60 fps target (spec 8.2).
- UI text in German; fonts Cinzel (headings) and Inter (text); palette `#0A0F1C`, `#3FD6C1`, `#7A4DFF`, `#9FD3FF`, `#F0A24A`, `#5E8C3A` (spec 7, 11).
- Public repo: only CC0 or own assets; Blender work by script only.
- Existing gates stay green: `npm test`, `npx playwright test tests/e2e --trace off`, `npm run build`.

## Review Focus

1. A finger leaves the screen without `touchend` (iOS `touchcancel` from a system gesture, notification, or app switch): the joystick must release and the hero must stop. → Task 7 test `touchcancel releases the joystick`.
2. The tab is backgrounded mid-fight: on return, the sim must not fast-forward through seconds of combat. → Task 4 test `clamps catch-up after a long frame`.
3. An ability is pressed with no enemy in range, or without enough Wut: no Wut spent, no cooldown or GCD started, a short German hint appears. → Task 5 tests `no target spends nothing` and `not enough rage spends nothing`.
4. The target dies, or the hero dies while a shield throw is in flight: target clears, auto-attack stops, the projectile does nothing to a dead or reset entity. → Task 5 test `projectile ignores dead or reset target`; Task 6 test `hero death resets enemies and clears target`.
5. Running or rolling into rocks, walls or pools never puts the hero or an enemy on an unwalkable cell; chasing enemies route around rocks instead of sticking. → Task 4 test `roll stops at the walkable edge`; Task 6 test `enemy paths around an obstacle`.

---

### Task 1: Scene lifecycle and game clock

Carries Plan 1 follow-up I7. Separates one-time asset preparation from a scene with a lifecycle, so the game scene and the look-dev scene can share loading and rendering.

**Files:**
- Create: `src/scenes/scene.ts`, `src/scenes/grottoWorld.ts`, `src/app/gameClock.ts`
- Modify: `src/scenes/lookdev.ts`, `src/main.ts`, `src/render/backend.ts` (flag `bench`)
- Test: `tests/app/gameClock.test.ts`, `tests/scenes/grottoWorld.test.ts`, `tests/render/backend.test.ts`, `tests/e2e/lookdev.spec.ts`

**Interfaces:**
- Produces:
  - `interface GameScene { scene: Scene; camera: PerspectiveCamera; update(dt: number, alpha: number): void; resize(aspect: number): void; dispose(): void }` in `src/scenes/scene.ts`. `dt` is real seconds since the last frame (clamped), `alpha` the sim interpolation factor in [0, 1) (look-dev passes 0).
  - `prepareAssets(assets: Map<string, GLTF>): PreparedAssets` — applies every one-time material change (lightmap move, sand tint, emissive overrides, env map on metals) exactly once; calling it twice on the same map throws `Error('Assets already prepared')`.
  - `createGrottoWorld(renderer, prepared): GrottoWorld` with `{ root: Group; floor: HeightField; anchors: Anchors; torches: Vector3[]; update(time: number, heroPos: Vector3): void; dispose(): void }`. `update` picks the 3 torch lights nearest to `heroPos` every frame (was: once at spawn). `Anchors` = `{ heroSpawn: {pos: Vec3, yaw: number}; enemySpawns: Vec3[]; cameraShots: {pos: Vec3, quat: [number, number, number, number]}[] }`.
  - `class GameClock { tick(nowMs: number): number /* dt seconds, clamped to 0.1 */; pause(): void; resume(nowMs: number): void; get time(): number /* accumulated game seconds, does not jump after pause */ }`.
  - `readFlags` gains `bench: boolean` (`?bench=1`).
- `createLookdev` becomes a `GameScene` built from `createGrottoWorld`; `?bench=1` and `?shot=N` still produce the Plan 1 benchmark, with identical draw calls and triangles per shot.

- [ ] **Step 1: Failing tests**
  - `gameClock.test.ts`: `tick` returns 0 on first call; returns 0.1 for a 5 s gap; `time` after `pause()`, 10 s wall gap, `resume()` and one 16 ms tick grows by ≈ 0.016, not by 10.
  - `grottoWorld.test.ts`: `prepareAssets` throws `Assets already prepared` on second call (use a fake GLTF map with one mesh).
  - `backend.test.ts`: `readFlags('?bench=1').bench === true`, default `false`.
  - `lookdev.spec.ts`: existing assertions now run with `?webgl=1&shot=1` unchanged, and a new test asserts `?webgl=1&bench=1` reaches `__bench.ready`.
- [ ] **Step 2:** `npm test` → FAIL.
- [ ] **Step 3:** Implement. `main.ts` chooses the scene: `shot` or `bench` → look-dev, otherwise the game scene from Task 9 (until Task 9 lands, otherwise → look-dev). `main.ts` owns `GameClock`; the visibility/portrait pause calls `clock.pause()`/`resume()`. Every scene's `dispose()` frees its geometries, materials it created, render targets, the PMREM target and the height `DataTexture`.
- [ ] **Step 4:** `npm test`, `npx playwright test tests/e2e --trace off`, `npm run build` → PASS; `npm run screenshots` produces byte-identical or visually identical shots (record `docs/lookdev/bench.json` numbers unchanged).
- [ ] **Step 5:** Commit `refactor: scene lifecycle, prepared assets, game clock`.

### Task 2: Navigation grid from the grotto

**Files:**
- Create: `tools/blender/build_grotto_nav.py`, output `src/data/nav/grotto_nav.json`
- Create: `src/sim/navGrid.ts`
- Test: `tests/sim/navGrid.test.ts`, `tools/tests/test_nav_format.py`

**Interfaces:**
- Produces:
  - JSON `{ "version": 1, "originX": number, "originZ": number, "cell": 0.25, "width": number, "height": number, "walkable": string /* base64, 1 bit per cell, row-major from originZ */ }`.
  - `class NavGrid { static fromJson(j: NavJson): NavGrid; walkable(x: number, z: number): boolean; clampMove(from: Vec2, to: Vec2, radius: number): Vec2; findPath(from: Vec2, to: Vec2, radius: number): Vec2[] | null; nearestWalkable(p: Vec2): Vec2 }` with `type Vec2 = { x: number; z: number }`.
- `build_grotto_nav.py` imports the built `src/assets/models/grotto_lookdev.glb` (no rebake), rasterises a 0.25 m grid over the floor bounds and marks a cell walkable when: a downward ray from 3 m above hits `Floor` (not `Pool_*`, not `Walls`), the floor slope there is ≤ 35°, and nothing of `Walls`/rocks/props intersects a vertical capsule of radius 0.35 m between 0.2 m and 1.8 m above the hit. `HeroSpawn` and every `EnemySpawn_*` must land on walkable cells, else the script exits non-zero naming the node.

- [ ] **Step 1: Failing tests**
  - `navGrid.test.ts` on a hand-built 10×10 grid with a 2×4 blocked block in the middle:
    - `walkable` false inside the block, true outside, false outside the grid bounds.
    - `clampMove` from left of the block to right of it with radius 0.3 stops before the block edge (x ≤ blockMinX − 0.3 + 1e-6) and slides along z when the move is diagonal.
    - `findPath` from left to right returns a path whose every segment passes `walkable` sampling at 0.05 m with radius 0.3, and is shorter than 2× the straight distance + block height.
    - `findPath` to a target inside the block returns a path ending at `nearestWalkable(target)`; to a fully enclosed area returns `null`.
  - `test_nav_format.py`: decodes the committed JSON; `width*height` bits present; ≥ 30 % of cells walkable; spawn positions read from the GLB are walkable.
- [ ] **Step 2:** `npm test` and `.venv/bin/python -m pytest tools/tests -q` → FAIL.
- [ ] **Step 3:** Implement `NavGrid` (A* on 8-neighbour cells over the grid eroded by `radius`, path smoothed by line-of-sight checks); implement the Blender script; run it; commit the JSON (a few KB).
- [ ] **Step 4:** Tests PASS. Render a debug PNG `docs/lookdev/nav_debug.png` (top-down: walkable cells over the floor) from the script and look at it: pools, rocks, crates, boat and walls are blocked; beach and paths are open.
- [ ] **Step 5:** Commit `feat: grotto navigation grid`.

### Task 3: Combat animations for hero and enemies

**Files:**
- Modify: `tools/blender/build_guardian.py`, `tools/blender/build_enemies_lookdev.py`, `tools/blender/mesh_kit.py` (only if the Animator needs it)
- Output: `src/assets/models/hero_guardian.glb`, `enemy_crab.glb`, `enemy_thug.glb`

**Interfaces:**
- Produces exactly these glTF animations (names are the contract for Task 9):
  - Hero: `idle`, `walk`, `run`, `attack`, `shield_bash`, `thunder_clap`, `shield_throw`, `shield_wall`, `block`, `roll`, `hit`, `death`, `drink`.
  - Crab: `idle`, `walk`, `attack`, `hit`, `death`.
  - Thug: `idle`, `walk`, `attack`, `hit`, `death`.
- Timing contract (frames at 30 fps): `attack` 0.8 s with impact at 0.35 s; `shield_bash` 0.6 s impact 0.25 s; `thunder_clap` 0.9 s impact 0.45 s; `shield_throw` 0.7 s release 0.3 s; `roll` 0.5 s; `hit` 0.35 s; `death` 1.2 s ending lying on the ground; `drink` 0.8 s. Loops (`idle`, `walk`, `run`) are seamless and in place. Record impact/release times in the GLB as `extras.events` on each animation: `{ "impact": 0.35 }` etc.

- [ ] **Step 1:** Add the clips with the existing `Animator`. Shield throw: the shield stays on `hand.L` (the thrown shield is a separate VFX mesh in Task 9).
- [ ] **Step 2:** Rebuild all three GLBs (MPFB from `assets-src/mpfb`; do not commit it). Remove the stale steel PNG cache before the hero build (Plan 1 follow-up).
- [ ] **Step 3:** `node tools/check_budget.mjs src/assets/models/hero_guardian.glb --max-tris 25000 --max-prims 6 --anims idle,walk,run,attack,shield_bash,thunder_clap,shield_throw,shield_wall,block,roll,hit,death,drink` → exit 0; crab `--max-tris 8000 --max-prims 3 --anims idle,walk,attack,hit,death`; thug `--max-tris 12000 --max-prims 4 --anims idle,walk,attack,hit,death` → exit 0.
- [ ] **Step 4:** Render a contact sheet `docs/lookdev/anim_sheet.png` (hero: each clip at its impact or mid frame; enemies: hit and death last frame) and look at it: poses read clearly from behind and above.
- [ ] **Step 5:** `npm test` and e2e PASS (the look-dev scene still loads the GLBs). Commit `feat: combat animations for guardian, crab and thug`.

### Task 4: Simulation core and hero movement

**Files:**
- Create: `src/sim/world.ts`, `src/sim/types.ts`, `src/sim/rng.ts`, `src/sim/stepper.ts`
- Test: `tests/sim/world.test.ts`, `tests/sim/stepper.test.ts`, `tests/sim/noThree.test.ts`

**Interfaces:**
- Consumes: `NavGrid` (Task 2).
- Produces:
  - `const TICK = 1 / 30`.
  - `type EntityId = number`; `interface Entity { id: EntityId; kind: 'hero' | 'crab' | 'thug'; pos: Vec2; prevPos: Vec2; yaw: number; prevYaw: number; radius: number; hp: number; maxHp: number; alive: boolean; anim: AnimState }` with `type AnimState = { clip: string; startedAt: number /* sim seconds */ }`.
  - `interface Command { move: Vec2 /* camera-relative stick, length ≤ 1 */; cameraYaw: number; ability: AbilityId | null; target: EntityId | null | 'clear' }` (`AbilityId` defined in Task 5; until then `string`).
  - `class World { constructor(nav: NavGrid, seed: number); time: number; hero: Entity; entities: Map<EntityId, Entity>; events: SimEvent[]; step(cmd: Command): void }` — `events` is cleared at the start of each `step` and lists what happened in that tick (Task 5/6 add kinds).
  - `class Stepper { constructor(world: World, maxSteps = 5); advance(dt: number, cmd: Command): number /* alpha */ }` — runs whole ticks, at most `maxSteps` per call, discards the remainder beyond that.
- Hero movement: speed 4.5 m/s at full stick, linear below; direction = stick rotated by `cameraYaw` (stick up = away from the camera); the hero turns to face movement at 12 rad/s; `NavGrid.clampMove` with radius 0.4 keeps it walkable.

- [ ] **Step 1: Failing tests**
  - `world.test.ts`: full stick up with `cameraYaw` 0 for 30 ticks moves the hero ≈ 4.5 m towards −z (± 0.05); with `cameraYaw` π/2 it moves towards −x; half stick moves ≈ 2.25 m; the hero never stands on an unwalkable cell during 300 ticks of random stick input against the test grid from Task 2.
  - `stepper.test.ts`: `advance(0.05)` runs 1 tick, returns alpha ≈ 0.5; `clamps catch-up after a long frame` — `advance(5)` runs exactly 5 ticks and returns alpha in [0, 1).
  - `noThree.test.ts`: no file under `src/sim/` or `src/data/` contains `from 'three'` or `from "three` (read the files with `fs`).
- [ ] **Step 2:** `npm test` → FAIL.
- [ ] **Step 3:** Implement. `rng.ts` is a seeded mulberry32 `(seed) => () => number`; all randomness in the sim goes through it.
- [ ] **Step 4:** `npm test` → PASS.
- [ ] **Step 5:** Commit `feat: fixed-step simulation and hero movement`.

### Task 5: Combat rules and the Wächter kit

**Files:**
- Create: `src/data/guardian.ts`, `src/sim/combat.ts`, `src/sim/abilities.ts`, `src/sim/targeting.ts`
- Modify: `src/sim/world.ts`, `src/sim/types.ts`
- Test: `tests/sim/combat.test.ts`, `tests/sim/targeting.test.ts`

**Interfaces:**
- Produces:
  - `type AbilityId = 'shield_bash' | 'thunder_clap' | 'shield_throw' | 'shield_wall' | 'roll' | 'potion'`.
  - `interface HeroState { rage: number /* 0..100 */; gcdUntil: number; cooldowns: Record<AbilityId, number>; potions: number; target: EntityId | null; shieldWallUntil: number; rollUntil: number; lastCombatAt: number }` on `World.heroState`.
  - `SimEvent` kinds: `{ type: 'damage'; source: EntityId; target: EntityId; amount: number; blocked: boolean; crit: false }`, `{ type: 'heal'; target: EntityId; amount: number }`, `{ type: 'ability'; ability: AbilityId; target: EntityId | null }`, `{ type: 'projectile'; id: number; from: Vec2; to: EntityId; speed: number }`, `{ type: 'projectileEnd'; id: number }`, `{ type: 'hint'; text: string }`, `{ type: 'death'; entity: EntityId }`.
  - `selectTarget(world: World, range: number): EntityId | null` — explicit live target within range wins; otherwise the nearest live enemy within `range` inside a 120° cone in front of the hero; otherwise the nearest live enemy within `range`; otherwise `null`.
- Values in `src/data/guardian.ts` (builder's start values, spec 11):

| Ability | Wut | Cooldown | GCD | Range | Effect |
|---|---|---|---|---|---|
| auto-attack | — | swing 2.0 s | no | 2.5 m | 12–16 damage, +8 Wut on hit |
| `shield_bash` Schildschlag | 15 | 6 s | yes | 2.5 m | 30 damage |
| `thunder_clap` Donnerhieb | 20 | 8 s | yes | 5 m around hero | 18 damage to every live enemy in range |
| `shield_throw` Schildwurf | 10 | 10 s | yes | 20 m | projectile 20 m/s, 20 damage on arrival |
| `shield_wall` Schildwall | 0 | 60 s | no | self | 8 s, damage taken −60 % |
| `roll` Ausweichrolle | 0 | 6 s | no | self | 0.5 s dash 6 m in stick direction (facing if no stick), clamped by NavGrid |
| `potion` Heiltrank | 0 | 30 s | no | self | heal 40 % max HP; 3 per run |

Hero: max HP 240; block chance 20 % halves a hit (`blocked: true`); Wut +1 per 5 damage taken; Wut decays 3/s after 4 s out of combat (no damage dealt or taken). Auto-attack only runs while the hero has a live target within range; it starts on targeting. Ability impact is applied at the hero animation's impact time from Task 3 (`shield_bash` 0.25 s, `thunder_clap` 0.45 s, `shield_throw` release 0.3 s), not at the press.

- [ ] **Step 1: Failing tests** (`combat.test.ts`, deterministic seed, enemies are stub entities with 100 HP)
  - `shield_bash` with 20 Wut on a target at 2 m: after 0.25 s the target lost 30 HP, Wut is 5, `gcdUntil` = press + 1.0, cooldown = press + 6.
  - Pressing `thunder_clap` during the GCD does nothing and emits `hint` „Noch nicht bereit“.
  - `no target spends nothing`: `shield_bash` with no enemy within 2.5 m emits `hint` „Kein Ziel in Reichweite“, Wut, GCD and cooldown unchanged.
  - `not enough rage spends nothing`: `shield_bash` at 10 Wut emits `hint` „Nicht genug Wut“ and changes nothing else.
  - `thunder_clap` damages the three enemies within 5 m and not the one at 6 m.
  - `shield_wall` and `roll` and `potion` work during the GCD and do not start it.
  - `potion` heals 96 HP (40 % of 240), not above max; a fourth potion emits `hint` „Keine Tränke mehr“.
  - `roll stops at the walkable edge`: a roll towards the test grid's block ends with the hero on a walkable cell, at most 6 m from the start, cooldown = press + 6. The roll gives no immunity in this plan (there are no ground effects yet).
  - `projectile ignores dead or reset target`: shield throw released, target killed by another source before arrival → no damage event for it, `projectileEnd` emitted.
  - Auto-attack: with a live target at 2 m the hero deals one hit every 2.0 s; target dies → `death` event, `heroState.target` becomes `null`, no further swings.
  - Wut decay: 50 Wut, 4 s without combat, then 2 s → 44.
  - Shield wall: an enemy hit of 20 is reduced to 8 (blocked hits to 4).
- [ ] **Step 2:** `npm test` → FAIL.
- [ ] **Step 3:** Implement. `targeting.test.ts` covers `selectTarget` (explicit target wins; cone beats behind; nothing in range → null; dead target ignored).
- [ ] **Step 4:** `npm test` → PASS.
- [ ] **Step 5:** Commit `feat: combat rules and guardian abilities`.

### Task 6: Enemies, groups, death and respawn

**Files:**
- Create: `src/data/enemies.ts`, `src/data/encounters/grottoEntrance.ts`, `src/sim/enemyAi.ts`
- Modify: `src/sim/world.ts`
- Test: `tests/sim/enemyAi.test.ts`, `tests/sim/respawn.test.ts`

**Interfaces:**
- Produces:
  - `interface EnemyDef { kind: 'crab' | 'thug'; maxHp: number; speed: number; radius: number; attack: { min: number; max: number; interval: number; range: number; impact: number } }` — crab: 60 HP, 3.2 m/s, radius 0.5, 6–9 every 1.6 s, range 1.8 m, impact 0.35 s; thug: 110 HP, 3.6 m/s, radius 0.4, 10–14 every 2.2 s, range 2.2 m, impact 0.35 s.
  - `interface EncounterGroup { id: string; members: { kind: 'crab' | 'thug'; spawn: number /* index into Anchors.enemySpawns */ }[]; aggroRadius: number }` and `grottoEntrance: EncounterGroup[]` — `beach_crabs_1` (3 crabs, aggro 9 m), `beach_crabs_2` (3 crabs, aggro 9 m), `camp_thugs` (3 thugs, aggro 10 m). Spawn indices chosen from the 17 `EnemySpawn_*` so groups are ≥ 12 m apart and the first group is visible from HeroSpawn.
  - `World.spawnEncounter(groups: EncounterGroup[], spawns: Vec2[]): void`.
  - Enemy states: `idle` → `chase` (path from `NavGrid.findPath`, re-planned every 0.5 s or when the hero moved > 1 m) → `attack` (in range: face hero, swing every `interval`, damage at `impact`) → `dead`. Enemies keep ≥ `radius_a + radius_b` apart (simple separation push, clamped to walkable).
  - Group pull: when the hero enters any member's `aggroRadius`, or damages any member, the whole group switches to `chase`.
  - SimEvents: `{ type: 'aggro'; group: string }`, `{ type: 'heroDeath' }`, `{ type: 'respawn' }`, `{ type: 'cleared' }`.
  - Hero death: `heroDeath` event, 3 s later the hero respawns at HeroSpawn with full HP, 0 Wut, cooldowns reset, potions refilled to 3; every enemy (alive or dead) resets to its spawn with full HP in `idle`; `heroState.target` cleared; projectiles in flight dropped. `cleared` fires once when every enemy of every group is dead.

- [ ] **Step 1: Failing tests**
  - `enemyAi.test.ts`: an idle group ignores the hero at 12 m and pulls entirely when the hero comes within 9 m of one crab; damaging one member at range 20 m (shield throw) pulls its whole group but not another group; a crab in range swings every 1.6 s with damage between 6 and 9 applied 0.35 s after the swing; `enemy paths around an obstacle` — on the Task 2 test grid an enemy behind the block reaches the hero within 10 s and never stands on a blocked cell; two crabs chasing the same hero never overlap closer than 0.9 m after 5 s.
  - `respawn.test.ts`: `hero death resets enemies and clears target` — kill the hero with a stub damage source while a shield throw is in flight: `heroDeath`, then after 3 s `respawn`, hero at spawn with 240 HP, every enemy at its spawn with full HP and idle, target null, no damage from the dropped projectile; `cleared` fires exactly once after all 9 enemies die.
- [ ] **Step 2:** `npm test` → FAIL.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** `npm test` → PASS. Also a balance smoke test in `respawn.test.ts`: a scripted hero that targets the nearest enemy, uses `shield_bash` and `thunder_clap` whenever ready and drinks a potion below 35 % HP clears `beach_crabs_1` alone without dying (fixed seed) and dies against all three groups pulled at once within 120 s. Record both durations in the commit message.
- [ ] **Step 5:** Commit `feat: enemy groups, AI, hero death and respawn`.

### Task 7: Touch and desktop input

**Files:**
- Create: `src/input/touchControls.ts`, `src/input/joystick.ts`, `src/input/keyboard.ts`
- Modify: `index.html` (meta `user-scalable=no`), `src/styles.css`
- Test: `tests/input/joystick.test.ts`, `tests/e2e/controls.spec.ts`

**Interfaces:**
- Produces:
  - `class Joystick { start(x: number, y: number): void; move(x: number, y: number): void; end(): void; get value(): Vec2 /* x right, z up=-forward; length ≤ 1 */ }` — floating: the base appears where the finger lands in the left 45 % of the screen; full deflection at 56 CSS px; dead zone 8 px.
  - `interface InputFrame { move: Vec2; cameraYawDelta: number; pressed: AbilityId[]; tap: { x: number; y: number } | null }`.
  - `mountTouchControls(root: HTMLElement, buttons: AbilityButton[]): { read(): InputFrame; dispose(): void }` — one finger on the joystick, another on the right half swiping (0.006 rad per CSS px, horizontal only), others on buttons, all at once. A short tap (< 250 ms, < 10 px travel) on the right half that is not on a button is reported as `tap`.
  - `mountKeyboard(): { read(): InputFrame; dispose(): void }` for desktop testing: WASD move, mouse drag right button / Q E = camera, 1–4 abilities, Space roll, R potion, left click = tap.
  - Pointer handling uses Pointer Events with `touch-action: none` on the game root; `pointercancel` and `lostpointercapture` release whatever that pointer controlled.
- Layout (CSS, inside `env(safe-area-inset-*)`): six ability slots in an arc bottom right (60 CSS px, slots 5–6 shown locked with a lock icon and no action), dodge roll button left of the arc, potion button above the arc. `-webkit-user-select: none; -webkit-touch-callout: none` on the root; double-tap zoom and pinch disabled.

- [ ] **Step 1: Failing tests**
  - `joystick.test.ts`: start at (100,300), move to (100,244) → value ≈ (0, 1) (up); move 4 px → (0,0) (dead zone); move 200 px right → (1, 0) clamped; `end()` → (0,0).
  - `controls.spec.ts` (Playwright, `hasTouch: true`, viewport 956×440, a test page `?controls=test` that mounts only the controls and shows `read()` as JSON in `#debug`):
    - joystick drag up with one touch while a second touch swipes on the right half: both `move` and `cameraYawDelta` non-zero in the same frame;
    - `touchcancel releases the joystick`: dispatch `pointercancel` for the joystick pointer → `move` is (0,0);
    - tapping the shield bash slot puts `shield_bash` in `pressed` exactly once;
    - tapping locked slot 5 puts nothing in `pressed`;
    - every button's bounding box lies inside the viewport minus 20 px on the right/bottom (simulated safe area via CSS var override `--safe-right: 47px` on the test page).
- [ ] **Step 2:** `npm test` and the spec → FAIL.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** PASS.
- [ ] **Step 5:** Commit `feat: touch joystick, camera swipe, ability buttons, keyboard`.

### Task 8: HUD

**Files:**
- Create: `src/ui/hud.ts`, `src/ui/hud.css`, `src/ui/floatingText.ts`
- Test: `tests/ui/floatingText.test.ts`, `tests/e2e/hud.spec.ts`

**Interfaces:**
- Consumes: `World`, `HeroState`, `SimEvent` (Tasks 4–6).
- Produces: `mountHud(root: HTMLElement): { update(world: World, events: SimEvent[], project: (p: Vec3) => {x: number; y: number} | null): void; dispose(): void }`.
- Contents:
  - Top left (safe area): hero name „Wächter“, health bar (red `#B33A3A` on dark), Wut bar (`#C8462E`), numbers `hp / maxHp`, `rage`.
  - Top centre: target frame when a target is set — name („Krabbenwesen“ / „Schmuggler-Schläger“), health bar.
  - Ability slots (owned by Task 7's DOM) get a cooldown sweep (conic gradient) and the remaining seconds when ≥ 1 s; the GCD greys every GCD ability; slots without enough Wut are dimmed.
  - Floating combat text from `damage`/`heal` events above the entity via `project` (white for hero damage dealt, red for damage taken, green for heals, „Geblockt“ suffix when `blocked`), rising 40 px over 0.9 s, at most 24 alive (oldest removed).
  - `hint` events show centred above the buttons for 1.2 s, the same text not stacked.
  - `heroDeath`: dark overlay „Du bist gefallen“ with the countdown; `cleared`: banner „Der Strand ist gesäubert“ and a button „Erneut spielen“ that calls a `restart` callback.
- [ ] **Step 1: Failing tests**
  - `floatingText.test.ts`: pool never exceeds 24 entries after 100 spawns; an entry expires after 0.9 s.
  - `hud.spec.ts` on a test page `?hud=test` fed by a scripted fake world: health bar width matches hp/maxHp ± 1 px; target frame hidden without target; a `hint` „Nicht genug Wut“ appears once even if emitted 3 ticks in a row; cooldown text shows „5“ 1 s after a 6 s cooldown started.
- [ ] **Step 2:** FAIL → **Step 3:** implement → **Step 4:** PASS.
- [ ] **Step 5:** Commit `feat: combat HUD and floating text`.

### Task 9: Game scene — figures, animation, camera, VFX

**Files:**
- Create: `src/game/gameScene.ts`, `src/game/figureView.ts`, `src/game/animController.ts`, `src/game/followCamera.ts`, `src/game/combatVfx.ts`, `src/game/picking.ts`
- Modify: `src/main.ts`
- Test: `tests/game/animController.test.ts`, `tests/game/followCamera.test.ts`, `tests/game/picking.test.ts`, `tests/e2e/game.spec.ts`

**Interfaces:**
- Consumes: `GameScene`, `createGrottoWorld`, `PreparedAssets` (Task 1), `NavGrid` + JSON (Task 2), clip names and `extras.events` (Task 3), `World`/`Stepper`/`Command` (Task 4), `grottoEntrance` (Task 6), input (Task 7), HUD (Task 8).
- Produces:
  - `createGameScene(renderer, prepared, o: { seed: number }): GameScene & { world: World }` — default route of the app (no `bench`/`shot` flag).
  - `animController(entity: Entity, simTime: number): { clip: string; time: number; loop: boolean; fade: number }` — pure mapping: `anim.clip` with time `simTime − anim.startedAt`; locomotion picks `idle` / `walk` / `run` by interpolated speed (< 0.2 m/s idle, < 3 m/s walk, else run) with 0.15 s cross-fade; one-shots (`attack`, abilities, `hit`, `death`, `roll`, `drink`) do not loop and `death` holds its last frame.
  - `followCamera(state, heroPos: Vec3, input: { yawDelta: number }, dt: number): { position: Vec3; lookAt: Vec3; yaw: number }` — built on `cameraPose` (distance 6, height 2.6, pitch −0.28); yaw follows `yawDelta`; when the hero runs and the stick is idle for 1.5 s the yaw eases behind the hero at 1.5 rad/s; camera position is pulled in along the boom when the ray from the hero's shoulder hits `Walls` (min distance 2.5 m).
  - `pickEntity(ndc: {x: number; y: number}, camera, entities: {id: EntityId; pos: Vec3; radius: number; height: number}[]): EntityId | null` — ray vs vertical cylinders, nearest hit; no hit → `null` (the game then sends `target: 'clear'`).
  - Figures: one `SkeletonUtils.clone` per entity, interpolated `pos`/`yaw` with `alpha`, y from `HeightField`; target ring decal (turquoise `#3FD6C1`, additive, under the target); blob shadows follow figures; dead enemies sink into the ground 4 s after `death` and are hidden until respawn.
  - VFX: thunder clap = expanding ground ring 5 m with dust particles; shield throw = spinning shield mesh along the projectile path (from `projectile`/`projectileEnd` events); hit flash = brief emissive pulse on the hit figure; potion = green rising sparks. All instanced or pooled — no per-event allocations after warm-up; prewarm compiles them during loading.
- [ ] **Step 1: Failing tests**
  - `animController.test.ts`: speed 0 → `idle` loop; 2 m/s → `walk`; 4.5 m/s → `run`; `death` at 3 s after start holds time 1.2; `attack` 0.4 s after start → time 0.4, not looping.
  - `followCamera.test.ts`: `yawDelta` 0.5 rotates yaw by 0.5; with a wall test stub at 3 m behind the hero the camera distance is ≤ 3 m and ≥ 2.5 m.
  - `picking.test.ts`: a ray through the centre hits the nearer of two cylinders; a ray past both returns `null`.
  - `game.spec.ts` (WebGL2, `hasTouch`, 956×440): page reaches `__game.ready`; holding the joystick up for 2 s changes `__game.heroPos`; tapping on the projected screen position of the first crab sets `__game.target` to its id; pressing shield bash after walking into range produces a damage number element; `__bench.drawCalls ≤ 150` and `__bench.triangles ≤ 300000` while all 9 enemies are visible from a fixed debug camera (`?gamecam=overview`).
- [ ] **Step 2:** FAIL → **Step 3:** implement (`window.__game = { ready, heroPos, target, hp, rage, enemiesAlive }`, updated each frame) → **Step 4:** PASS.
- [ ] **Step 5:** Commit `feat: playable game scene with figures, camera and combat VFX`.

### Task 10: Play-through, screenshots, deploy

**Files:**
- Create: `tests/e2e/playthrough.spec.ts`, `docs/gameplay/fight_1.png … fight_4.png`
- Modify: `tools/screenshots.mjs` (game shots), `README.md` (how to play, URL flags)

- [ ] **Step 1:** `playthrough.spec.ts` drives the real game with a scripted bot through `window.__gameDebug.command(cmd: Command)` (test-only hook enabled by `?debug=1`): walk to each group, target, use abilities when ready, drink below 35 %; asserts `cleared` within 240 s of sim time (run the sim faster via `?debug=1&simspeed=8`) and zero page errors; a second test lets the hero stand still among `camp_thugs` until death and asserts the respawn at HeroSpawn with enemies reset.
- [ ] **Step 2:** Extend `tools/screenshots.mjs` with four game shots at 956×440 DPR 2 using `?debug=1` staging: 1 hero running on the beach with joystick and HUD visible; 2 thunder clap amid three crabs; 3 shield throw flying towards a thug with damage numbers; 4 „Der Strand ist gesäubert“ banner. Look at them: HUD readable, nothing overlaps the Dynamic Island area, look matches the approved shots.
- [ ] **Step 3:** `README.md`: controls (touch and keyboard), URL flags (`?perf=1`, `?webgl=1`, `?scale=1`, `?bench=1`, `?shot=N`, `?debug=1`).
- [ ] **Step 4:** `npm test`, all e2e, `npm run build` PASS. Commit `chore: gameplay play-through test, screenshots, readme`.
- [ ] **Step 5:** Controller deploys to Vercel (production alias `echo-der-tiefe.vercel.app`) and checks the live URL loads the game.
