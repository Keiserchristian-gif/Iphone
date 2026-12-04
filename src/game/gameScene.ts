import { Color, FogExp2, PerspectiveCamera, PointLight, Scene, Vector3, type InstancedMesh, type Material, type Mesh, type Object3D } from 'three';
import type { MeshStandardNodeMaterial, WebGPURenderer } from 'three/webgpu';
import { float, interleavedGradientNoise, positionWorld, screenCoordinate, smoothstep, uniform } from 'three/tsl';
import { BOSS, BOSS_GROTTO_TEST_SPAWN } from '../data/boss';
import { ABILITIES, BASIC } from '../data/demonHunter';
import { MAPS, type GameMap } from '../data/maps';
import type { InputSource } from '../input/frame';
import { BACKGROUND } from '../render/createRenderer';
import type { Vec3 } from '../render/thirdPersonCamera';
import { createBlobShadows, setBlobSpot, type BlobSpot } from '../render/vfx';
import { createGrottoWorld, type PreparedAssets } from '../scenes/grottoWorld';
import { disposeTree, type GameScene } from '../scenes/scene';
import { wrapPi } from '../sim/angles';
import { NavGrid, type NavJson } from '../sim/navGrid';
import { Stepper } from '../sim/stepper';
import { TICK, type Command, type Entity, type EntityId, type HitKind, type SimEvent } from '../sim/types';
import { demonArea } from '../sim/combat';
import { World } from '../sim/world';
import type { Hud, HudBoss, HudWorld } from '../ui/hud';
import type { Enemy } from '../sim/enemyAi';
import { animController, locomotionRate } from './animController';
import { applyBossLook } from './bossLook';
import { createCombatVfx } from './combatVfx';
import { CommandFeed } from './commands';
import { BLOB_RADIUS, FIGURE_URLS, FigureView } from './figureView';
import {
  CAMERA_FOV, CAMERA_YAW, createTopDownCamera, punchCamera, shakeCamera, snapTopDownCamera, topDownCamera,
} from './followCamera';

// ---------------------------------------------------------------- look (as the look-dev scene)
const FOG_DENSITY = 0.016;

// ---------------------------------------------------------------- figures
/** Seconds after `death` before a dead enemy starts to sink, how long it sinks and how deep (m). */
const SINK_DELAY = 4;
const SINK_SECONDS = 1.5;
const SINK_DEPTH: Record<Entity['kind'], number> = { hero: 0, crab: 0.9, thug: 1.4, boss: 2.4 };
/** Seconds a hit flash lasts, and its peak: a tint (see `bindFlash`), kept well short of white. */
const FLASH_SECONDS = 0.12;
const FLASH_PEAK = 0.4;
/** How quickly the rendered speed follows the measured one (s). */
const SPEED_SMOOTHING = 0.12;
/** A jump of more than this in one frame is a teleport (respawn), not movement (m). */
const TELEPORT = 2;
/** A figure's ambient light is sampled again once it has moved this far (m), and eases to it at this rate (1/s). */
const AMBIENT_RESAMPLE = 0.3;
const AMBIENT_EASE = 4;
/** Height on a figure that `screenPos` reports (m above its feet). */
const SCREEN_ANCHOR = 0.6;
/** The bone of the Dämonenjägerin's right glaive (glTF `glaive.R`; three.js drops the dot). */
const GLAIVE_BONE = 'glaiveR';
/** Where hit sparks fly from on each kind (m above the feet). */
const HIT_HEIGHT: Record<Entity['kind'], number> = { hero: 1.1, crab: 0.55, thug: 1.15, boss: 1.4 };

// ---------------------------------------------------------------- hit feedback (presentation only)
/** Hit-stop (s of frozen game time) when the hero's blow lands, by kind; a crit freezes at least CRIT_STOP. */
const HIT_STOP: Record<HitKind, number> = { basic: 0.022, dash: 0.04, whirl: 0.012, glaive: 0.045, slam: 0.11, aura: 0, enemy: 0.03 };
const CRIT_STOP = 0.06;
/** She hits a pack several times a second and every fifth hit is a crit: a new freeze starts only this long
 *  (s) after the last began, so the fight keeps its pace. A freeze of BIG_STOP or more (the slam) always lands. */
const HIT_STOP_GAP = 0.3;
const BIG_STOP = 0.1;
/** Camera shake per hit, by kind; a crit adds CRIT_SHAKE and a zoom punch. One frame's hits shake once: as the
 *  strongest of them, plus MULTI_SHAKE for each further enemy hit (at most MULTI_SHAKE_MAX). */
const HIT_SHAKE: Record<HitKind, number> = { basic: 0.13, dash: 0.2, whirl: 0.08, glaive: 0.2, slam: 0.8, aura: 0.02, enemy: 0.38 };
const CRIT_SHAKE = 0.2;
const CRIT_PUNCH = 0.7;
const MULTI_SHAKE = 0.03;
const MULTI_SHAKE_MAX = 0.15;
/** The Zorngleve's hits zoom in a little, also without a crit. */
const GLAIVE_PUNCH = 0.4;
/** The slash arc appears this long before the blow lands (s). */
const SLASH_LEAD = 0.06;
/** A telegraph cone flashes this long after the blow (s). */
const TELEGRAPH_AFTER = 0.14;

// ---------------------------------------------------------------- the boss (presentation only)
/** The camera pulls back this much while the boss is engaged: its circle and strip fit on screen. */
const BOSS_ZOOM = 1.42;
/** Camera shake: its stomp lands, its rush starts, its roar (phase 2), its death. */
const QUAKE_SHAKE = 0.8;
const RUSH_SHAKE = 0.35;
const ROAR_SHAKE = 0.9;
const BOSS_DEATH_SHAKE = 0.7;
/** Its abyssal glow: a cyan point light over its back (intensity, range, height above its feet). */
const BOSS_LIGHT = { color: 0x4dffd2, intensity: 9, range: 10, height: 3.2 };
/** A brood crab rises out of the sand over this long (s) when called. */
const EMERGE_SECONDS = 0.45;

// ---------------------------------------------------------------- walls between the camera and the hero
/** Rock closer than this (m) to the line from the camera to the hero's chest is cut away, dithered. */
const CUT_RADIUS = 2.1;
/** ... but only above the hero's feet + CUT_FLOOR (m), so the ground he stands on stays. */
const CUT_FLOOR = 0.35;

/** Meshes of these names (and their children) are cut away between the camera and the hero. */
const CUT_NODES = ['Walls', 'Rocks', 'Ruins'];

/** What `window.__game` shows; updated every frame. */
export interface GameInfo {
  /** Set by the app once the first frame is on screen. */
  ready: boolean;
  heroPos: { x: number; z: number };
  hp: number;
  enemiesAlive: number;
  /** Ids of the encounter's enemies, in spawn order. */
  enemyIds: EntityId[];
  /** Counters of the hit feedback shown so far (tests). */
  feedback: { hitStops: number; slashes: number; telegraphs: number; sparks: number };
  /** The boss (`?boss=1` or an encounter with one), else null. */
  boss: { id: EntityId; hp: number; maxHp: number; engaged: boolean; phase: 1 | 2; state: string; move: string | null } | null;
  /** CSS px of an entity (a little above its feet) in the last frame, or null when not on screen. */
  screenPos(id: EntityId): { x: number; y: number } | null;
}

export interface GameSceneOptions {
  seed: number;
  /** Touch and keyboard, merged. Without it the hero stands still. */
  input?: InputSource | null;
  hud?: Hud | null;
  /** `overview`: the fixed debug camera (`?gamecam=overview`). */
  camera?: 'follow' | 'overview';
  /** The map to play (its environment must be the prepared one); default map 1. */
  map?: GameMap;
  /** Most sim ticks one frame may run (default 5); `?debug=1&simspeed=N` raises it. */
  maxSteps?: number;
  /** The boss alone instead of the encounter, at the map's boss spawn (grotto: BOSS_GROTTO_TEST_SPAWN); default: the `?boss=1` flag. */
  boss?: boolean;
}

export interface Game extends GameScene {
  world: World;
  info: GameInfo;
  /** Game speed factor (1 = real time); debug only. */
  timeScale: number;
  /** Debug only: when set, asked for the command of every tick instead of the player's input; null result = use the input. */
  bot: ((world: World) => Command | null) | null;
  /** „Erneut spielen“: the encounter from the start. */
  restart(): void;
  /** Shows every effect for one shader compile (see `PostFx.prewarm`); returns the function that hides them again. */
  revealForPrewarm(): () => void;
}

interface Actor {
  entity: Entity;
  figure: FigureView;
  /** Render position (feet) and facing of this frame. */
  pos: Vector3;
  yaw: number;
  /** Rendered speed (m/s), smoothed. */
  speed: number;
  /** Locomotion clock (s of clip time), integrated at locomotionRate so a rate change never snaps the pose. */
  phase: number;
  /** Where the ambient light was last sampled (NaN before the first sample). */
  sampledAt: { x: number; z: number };
  ambientTarget: Color;
  /** Render time of the last hit. */
  hitAt: number;
  /** Its AI record (enemies), for the boss's poses and the brood's hiding. */
  enemy: Enemy | undefined;
  /** Render time a brood crab was called (it rises out of the sand), and whether it was alive last frame. */
  emergeAt: number;
  wasAlive: boolean;
}

const lerpAngle = (a: number, b: number, t: number): number => a + wrapPi(b - a) * t;
const smooth = (e0: number, e1: number, x: number): number => {
  const t = Math.min(1, Math.max(0, (x - e0) / (e1 - e0)));
  return t * t * (3 - 2 * t);
};

/**
 * The cave's walls and rocks with a cut-out: fragments near the line from the camera to the hero and above
 * his feet are dropped in a dither pattern that thickens towards the line, so a wall in front of him turns
 * to a see-through screen instead of hiding him. Returns the material and the uniforms to move every frame.
 */
function cutawayMaterial(source: MeshStandardNodeMaterial) {
  const material = source.clone() as MeshStandardNodeMaterial;
  material.setupLightMap = source.setupLightMap; // set on the instance by bakedMaterial; clone() does not copy it
  material.name = `${source.name}Cutaway`;
  const eye = uniform(new Vector3());
  const chest = uniform(new Vector3());
  const feetY = uniform(0);
  const seg = chest.sub(eye);
  const t = positionWorld.sub(eye).dot(seg).div(seg.dot(seg).max(1e-4)).clamp(0, 1);
  const off = positionWorld.sub(eye.add(seg.mul(t))).length();
  const near = smoothstep(CUT_RADIUS, CUT_RADIUS * 0.45, off);
  const above = smoothstep(feetY.add(CUT_FLOOR), feetY.add(CUT_FLOOR + 0.6), positionWorld.y);
  const before = smoothstep(1.0, 0.92, t); // nothing behind the hero is cut
  const cut = near.mul(above).mul(before).mul(0.92);
  material.maskNode = cut.lessThan(interleavedGradientNoise(screenCoordinate).mul(0.98).add(0.01)).or(cut.lessThan(float(0.02)));
  return { material, eye, chest, feetY };
}

/**
 * The playable game: the grotto world, the sim (30 Hz) with the entrance encounter, a figure per entity
 * drawn at the interpolated sim state, the fixed top-down camera, combat effects, hit feedback and the HUD.
 */
export function createGameScene(renderer: WebGPURenderer, prepared: PreparedAssets, o: GameSceneOptions): Game {
  const file = (url: string) => {
    const gltf = prepared.figures.get(url);
    if (!gltf) throw new Error(`Asset not loaded: ${url}`);
    return gltf;
  };

  const scene = new Scene();
  scene.background = new Color(BACKGROUND);
  scene.fog = new FogExp2(BACKGROUND, FOG_DENSITY);

  const grotto = createGrottoWorld(renderer, prepared);
  scene.add(grotto.root);
  const { floor, probe } = grotto;

  // ---- seen from above: no ceiling, and the rock in front of the hero cut away
  const cave = prepared.grotto.scene;
  const ceiling = cave.getObjectByName('Ceiling');
  const ceilingWasVisible = ceiling?.visible ?? true;
  if (ceiling) ceiling.visible = false;
  const swapped: Array<{ mesh: Mesh; original: Material }> = [];
  const cutaways = new Map<Material, ReturnType<typeof cutawayMaterial>>();
  for (const name of CUT_NODES) {
    cave.getObjectByName(name)?.traverse((node: Object3D) => {
      const mesh = node as Mesh;
      if (!mesh.isMesh) return;
      const original = mesh.material as Material;
      let cut = cutaways.get(original);
      if (!cut) {
        cut = cutawayMaterial(original as MeshStandardNodeMaterial);
        cutaways.set(original, cut);
      }
      swapped.push({ mesh, original });
      mesh.material = cut.material;
    });
  }

  // ---- simulation: the JSON spawns are authoritative (R7)
  const map = o.map ?? MAPS.map1;
  const navJson = map.nav;
  const grottoEntrance = map.encounter; // the map's encounter (the name predates map 1)
  /** The fixed debug camera of `?gamecam=overview`. */
  const OVERVIEW = { position: new Vector3(...map.overview.position), lookAt: new Vector3(...map.overview.lookAt) };
  const nav = NavGrid.fromJson(navJson as NavJson);
  const bossTest = o.boss ?? (typeof location !== 'undefined' && new URLSearchParams(location.search).get('boss') === '1');
  // `?boss=1`: the boss alone, the hero in front of its arena (the grotto: at the usual start).
  const spawn = (bossTest && map.bossApproach) || (navJson as NavJson).heroSpawn;
  const world = new World(nav, o.seed, { pos: { x: spawn.x, z: spawn.z }, yaw: spawn.yaw });
  if (bossTest) world.spawnBoss(map.bossSpawn ?? BOSS_GROTTO_TEST_SPAWN);
  else {
    world.spawnEncounter(grottoEntrance, (navJson as NavJson).enemySpawns);
    if (map.bossSpawn) world.spawnBoss(map.bossSpawn); // the Abgrundkrabbe waits in map 1's arena
  }
  const boss = world.bossEnemy ?? null;
  const stepper = new Stepper(world, o.maxSteps);
  const feed = new CommandFeed();

  // ---- figures
  const black = new Color(0, 0, 0);
  const actors: Actor[] = [];
  for (const entity of world.entities.values()) {
    const figure = new FigureView(file(FIGURE_URLS[entity.kind]), black);
    figure.root.name = `${entity.kind}_${entity.id}`;
    if (entity.kind === 'boss') {
      figure.root.scale.setScalar(BOSS.scale);
      applyBossLook(figure.root);
    }
    scene.add(figure.root);
    const enemy = world.enemyOf(entity.id);
    actors.push({
      enemy,
      emergeAt: -1e3,
      wasAlive: entity.alive,
      entity,
      figure,
      pos: new Vector3(entity.pos.x, floor.heightAt(entity.pos.x, entity.pos.z), entity.pos.z),
      yaw: entity.yaw,
      speed: 0,
      phase: entity.id * 0.37,
      sampledAt: { x: NaN, z: NaN },
      ambientTarget: new Color(),
      hitAt: -1e3,
    });
  }
  const heroActor = actors.find((a) => a.entity === world.hero)!;
  const byId = new Map(actors.map((a) => [a.entity.id, a]));

  const blobs: InstancedMesh = createBlobShadows(
    actors.map((a) => ({ position: a.pos, normal: { x: 0, y: 1, z: 0 }, radius: BLOB_RADIUS[a.entity.kind] })),
  );
  blobs.frustumCulled = false; // they move; the bounds are computed once
  scene.add(blobs);
  const blobSpot: BlobSpot = { position: { x: 0, y: 0, z: 0 }, normal: { x: 0, y: 1, z: 0 }, radius: 0 };

  // ---- the hero's own light: a soft cool glow above her, so she and the ground around her read on a phone
  const LV = (globalThis as any).__lantern ?? {};
  const lantern = new PointLight(0xcfe8ff, LV.i ?? 22, LV.r ?? 9.5, 1.6);
  scene.add(lantern);
  const bossLight = boss ? new PointLight(BOSS_LIGHT.color, BOSS_LIGHT.intensity, BOSS_LIGHT.range, 1.6) : null;
  if (bossLight) scene.add(bossLight);
  /** The boss's rush was seen starting (one shake per rush). */
  let rushSeen = false;

  // ---- effects
  const vfx = createCombatVfx(floor);
  scene.add(vfx.root);
  let slamAt: number | null = null; // sim time the demon leap lands
  /** Projectile positions before the current tick, for interpolation (entries reused). */
  const projectilePrev = new Map<number, { x: number; z: number }>();
  const freePrev: Array<{ x: number; z: number }> = [];
  /** The last blow of each enemy that wound up and its telegraph, so it can flash when the blow lands. */
  interface Blow { at: number; x: number; z: number; yaw: number; reach: number; arc: number; width: number; line: boolean }
  const lastBlow = new Map<EntityId, Blow>();
  /** Game seconds left to freeze (hit-stop), and the frame time since the last freeze began. */
  let hitStop = 0;
  let sinceStop = 1e3;
  /** The strongest shake among this frame's hits and how many there were. */
  let frameShake = 0;
  let frameHits = 0;

  // ---- camera
  const camera = new PerspectiveCamera(CAMERA_FOV, 2, 0.1, 80);
  const cam = createTopDownCamera(heroActor.pos);
  let camY = heroActor.pos.y;
  const overview = o.camera === 'overview';
  const lookAt = new Vector3();

  // ---- screen projection (HUD numbers, tests)
  const projected = new Vector3();
  const screen = { x: 0, y: 0 };
  const toScreen = (x: number, y: number, z: number): { x: number; y: number } | null => {
    projected.set(x, y, z).project(camera);
    if (projected.z > 1 || projected.z < -1 || Math.abs(projected.x) > 1.1 || Math.abs(projected.y) > 1.1) return null;
    screen.x = ((projected.x + 1) / 2) * window.innerWidth;
    screen.y = ((1 - projected.y) / 2) * window.innerHeight;
    return screen;
  };
  /** The HUD's points have y relative to the ground under them. */
  const project = (p: Vec3) => toScreen(p.x, floor.heightAt(p.x, p.z) + p.y, p.z);

  const info: GameInfo = {
    ready: false,
    heroPos: { x: world.hero.pos.x, z: world.hero.pos.z },
    hp: world.hero.hp,
    enemiesAlive: world.enemies.length,
    enemyIds: world.enemies.map((en) => en.entity.id),
    feedback: { hitStops: 0, slashes: 0, telegraphs: 0, sparks: 0 },
    boss: null,
    screenPos(id) {
      const a = byId.get(id);
      if (!a) return null;
      const s = toScreen(a.pos.x, a.pos.y + SCREEN_ANCHOR, a.pos.z);
      return s ? { x: s.x, y: s.y } : null;
    },
  };

  const events: SimEvent[] = [];
  let clock = 0; // render seconds (scaled, stopped by hit-stop), for animation fades and effects
  let alpha = 0;
  /** The HUD reads the sim at render time, so floating numbers and countdowns move every frame, not every tick. */
  let hudTime = 0;
  const hudWorld: HudWorld = {
    get time() {
      return hudTime;
    },
    get hero() {
      return world.hero;
    },
    get entities() {
      return world.entities;
    },
    get heroState() {
      return world.heroState; // replaced on respawn: read through
    },
    get boss() {
      return hudBoss();
    },
  };
  const bossView: HudBoss = { name: BOSS.name, hp: 0, maxHp: 0, alive: false, engaged: false, phase: 1, phase2At: BOSS.phase2At };
  function hudBoss(): HudBoss | null {
    if (!boss) return null;
    const en = boss.entity;
    bossView.hp = en.hp;
    bossView.maxHp = en.maxHp;
    bossView.alive = en.alive;
    bossView.engaged = en.alive && boss.group.aggroed && (boss.state === 'chase' || boss.state === 'attack');
    bossView.phase = boss.boss!.phase;
    return bossView;
  }

  function onEvent(ev: SimEvent, tickTime: number): void {
    switch (ev.type) {
      case 'damage': {
        const a = byId.get(ev.target);
        if (!a || ev.amount <= 0) return;
        a.hitAt = clock;
        const hero = world.hero;
        const src = world.entities.get(ev.source);
        const fromX = src ? src.pos.x : hero.pos.x, fromZ = src ? src.pos.z : hero.pos.z;
        const t = a.entity;
        const y = floor.heightAt(t.pos.x, t.pos.z) + HIT_HEIGHT[t.kind];
        vfx.sparks(t.pos.x, y, t.pos.z, t.pos.x - fromX, t.pos.z - fromZ, t === hero ? 'taken' : ev.crit ? 'crit' : 'hit');
        info.feedback.sparks++;
        const stop = ev.crit ? Math.max(CRIT_STOP, HIT_STOP[ev.kind]) : HIT_STOP[ev.kind];
        if (stop > hitStop && (stop >= BIG_STOP || sinceStop >= HIT_STOP_GAP)) {
          hitStop = stop;
          sinceStop = 0;
          info.feedback.hitStops++;
        }
        frameShake = Math.max(frameShake, HIT_SHAKE[ev.kind] + (ev.crit ? CRIT_SHAKE : 0));
        frameHits++;
        if (ev.crit) punchCamera(cam, CRIT_PUNCH);
        else if (ev.kind === 'glaive') punchCamera(cam, GLAIVE_PUNCH);
        return;
      }
      case 'swing': {
        const h = world.hero;
        const reach = BASIC.reach * demonArea(world) + (ev.combo === 2 ? 0.15 : 0);
        vfx.slash(h.pos.x, h.pos.z, ev.yaw, reach, BASIC.arc, ev.combo, Math.max(0, BASIC.impact - SLASH_LEAD));
        info.feedback.slashes++;
        return;
      }
      case 'ability':
        if (ev.ability === 'demon') slamAt = tickTime + ABILITIES.demon.impact;
        else if (ev.ability === 'dash') vfx.dashStart(world.heroState.dashFrom.x, world.heroState.dashFrom.z);
        else if (ev.ability === 'potion') vfx.potion();
        return;
      case 'projectile': {
        vfx.glaiveStart(ev.id, ev.from.x, ev.from.z);
        const prev = freePrev.pop() ?? { x: 0, z: 0 };
        prev.x = ev.from.x;
        prev.z = ev.from.z;
        projectilePrev.set(ev.id, prev);
        return;
      }
      case 'projectileEnd': {
        vfx.glaiveEnd(ev.id);
        const prev = projectilePrev.get(ev.id);
        if (prev) freePrev.push(prev);
        projectilePrev.delete(ev.id);
        return;
      }
      case 'boss': {
        const a = byId.get(ev.entity);
        if (!a) return;
        if (ev.what === 'quake') {
          vfx.quake(a.pos.x, a.pos.z, BOSS.stomp.radius);
          shakeCamera(cam, QUAKE_SHAKE);
          punchCamera(cam, 0.6);
        } else if (ev.what === 'phase2') {
          shakeCamera(cam, ROAR_SHAKE);
          punchCamera(cam, 0.8);
        } else if (ev.what === 'summon') {
          shakeCamera(cam, 0.3);
        } else if (ev.what === 'defeated') {
          shakeCamera(cam, BOSS_DEATH_SHAKE);
          punchCamera(cam, 0.5);
        }
        return;
      }
      case 'heroDeath':
        slamAt = null;
        feed.clear();
        return;
      case 'respawn':
        feed.clear();
        resetEffects();
        snapTopDownCamera(cam, heroActor.pos.set(world.hero.pos.x, floor.heightAt(world.hero.pos.x, world.hero.pos.z), world.hero.pos.z));
        return;
    }
  }

  /** Stops every running effect, hit flash and freeze (restart, respawn): nothing of the last fight carries over. */
  function resetEffects(): void {
    slamAt = null;
    hitStop = 0;
    rushSeen = false;
    frameShake = frameHits = 0;
    lastBlow.clear();
    for (const [id, prev] of projectilePrev) {
      vfx.glaiveEnd(id);
      freePrev.push(prev);
    }
    projectilePrev.clear();
    vfx.reset();
    for (const a of actors) {
      a.hitAt = -1e3;
      a.figure.flash.value = 0;
    }
  }

  function placeActors(simTime: number, dt: number): void {
    actors.forEach((a, i) => {
      const e = a.entity;
      const x = e.prevPos.x + (e.pos.x - e.prevPos.x) * alpha;
      const z = e.prevPos.z + (e.pos.z - e.prevPos.z) * alpha;
      const moved = Math.hypot(x - a.pos.x, z - a.pos.z);
      if (dt > 0) {
        const raw = moved > TELEPORT ? 0 : moved / dt;
        a.speed += (raw - a.speed) * Math.min(1, dt / SPEED_SMOOTHING);
        a.phase += dt * locomotionRate(e.kind, a.speed);
      }
      a.yaw = lerpAngle(e.prevYaw, e.yaw, alpha);
      let y = floor.heightAt(x, z);

      // Dead enemies sink into the sand after a while and stay hidden until they respawn; a boss's brood
      // waits hidden (dormant) and rises out of the sand when called.
      let sink = 0;
      if (!e.alive && e.kind !== 'hero' && e.anim.clip === 'death') {
        sink = Math.min(1, Math.max(0, (simTime - e.anim.startedAt - SINK_DELAY) / SINK_SECONDS));
        y -= sink * SINK_DEPTH[e.kind];
      }
      if (a.enemy?.state === 'dormant') sink = 1;
      if (a.enemy?.broodOf) {
        if (e.alive && !a.wasAlive) a.emergeAt = clock;
        const rise = Math.min(1, (clock - a.emergeAt) / EMERGE_SECONDS);
        if (rise < 1) {
          y -= (1 - rise) * (1 - rise) * SINK_DEPTH[e.kind];
          if (rise === 0) vfx.sparks(x, y + 0.6, z, 0, 0, 'hit');
        }
      }
      a.wasAlive = e.alive;
      // The boss's Panzerstampfer: it rears up and hops, then slams down on the blow.
      const b = a.enemy?.boss;
      if (b && b.move === 'stomp' && a.enemy!.windupAt !== null && a.enemy!.hitAt !== null) {
        const t = (simTime - a.enemy!.windupAt) / Math.max(1e-3, a.enemy!.hitAt - a.enemy!.windupAt);
        const up = smooth(0.25, 0.75, t) * (1 - smooth(0.84, 1, t));
        y += BOSS.stomp.hop * up;
      }
      a.pos.set(x, y, z);
      const root = a.figure.root;
      root.visible = sink < 1;
      root.position.copy(a.pos);
      root.rotation.y = a.yaw;
      if (root.visible) a.figure.pose(animController(e, simTime, a.speed, a.phase), clock);
      a.figure.flash.value = FLASH_PEAK * Math.max(0, 1 - (clock - a.hitAt) / FLASH_SECONDS);

      // Ambient light from the bake under the figure, eased so it does not pop.
      const first = Number.isNaN(a.sampledAt.x);
      if (probe && (first || Math.hypot(x - a.sampledAt.x, z - a.sampledAt.z) > AMBIENT_RESAMPLE)) {
        a.ambientTarget.copy(probe.sample(x, z));
        if (first) a.figure.ambient.set(a.ambientTarget.r, a.ambientTarget.g, a.ambientTarget.b);
        a.sampledAt.x = x;
        a.sampledAt.z = z;
      }
      const k = Math.min(1, dt * AMBIENT_EASE);
      const amb = a.figure.ambient;
      amb.set(amb.x + (a.ambientTarget.r - amb.x) * k, amb.y + (a.ambientTarget.g - amb.y) * k, amb.z + (a.ambientTarget.b - amb.z) * k);

      blobSpot.position.x = x;
      blobSpot.position.y = floor.heightAt(x, z);
      blobSpot.position.z = z;
      blobSpot.normal = floor.normalAt(x, z);
      blobSpot.radius = root.visible ? BLOB_RADIUS[e.kind] * (1 - sink) : 0;
      setBlobSpot(blobs, i, blobSpot);
    });
  }

  /** The hero's state as effects: whirl, dash ghosts, demon aura and slam, and every enemy's wind-up cone. */
  function placeEffects(simTime: number): void {
    const hs = world.heroState;
    const alive = world.hero.alive;
    const fade = (from: number, until: number, fadeIn: number, fadeOut: number): number =>
      simTime < from || simTime >= until ? 0 : Math.min(1, (simTime - from) / fadeIn, (until - simTime) / fadeOut);
    vfx.whirl(alive ? fade(hs.whirlStartedAt, hs.whirlUntil, 0.08, 0.15) : 0, demonArea(world));
    vfx.aura(alive ? fade(hs.demonUntil - ABILITIES.demon.duration, hs.demonUntil, 0.3, 0.6) : 0);
    if (!alive || simTime > hs.dashUntil) vfx.dashEnd();
    if (slamAt !== null && simTime >= slamAt) {
      vfx.slam(heroActor.pos.x, heroActor.pos.z);
      punchCamera(cam, 1);
      slamAt = null;
    }

    for (const en of world.enemies) {
      const id = en.entity.id;
      const a = byId.get(id)!;
      const b = en.boss;
      let progress: number | null = null;
      let blow = lastBlow.get(id);
      if (en.entity.alive && en.hitAt !== null && en.windupAt !== null && (!b || b.tele)) {
        progress = Math.max(0, (simTime - en.windupAt) / Math.max(1e-3, en.hitAt - en.windupAt));
        if (!blow || blow.at !== en.hitAt) {
          info.feedback.telegraphs++;
          blow = { at: en.hitAt, x: a.pos.x, z: a.pos.z, yaw: en.attackYaw, reach: en.def.attack.reach, arc: en.def.attack.arc, width: 0, line: false };
          lastBlow.set(id, blow);
        }
        if (b?.tele) {
          // the boss's shapes are laid where it stood at the wind-up's start
          const t = b.tele;
          Object.assign(blow, { x: t.x, z: t.z, yaw: t.yaw, reach: t.reach, arc: t.shape === 'circle' ? Math.PI * 2 : t.arc, width: t.width, line: t.shape === 'line' });
        } else {
          blow.x = a.pos.x;
          blow.z = a.pos.z;
        }
      } else if (b?.charge && b.tele && en.entity.alive) {
        // the strip stays lit while the boss rushes along it
        const run = Math.min(1, (simTime - b.charge.startAt) * BOSS.charge.speed / Math.max(1e-3, b.charge.travel));
        progress = 1.02 + 0.2 * run;
        if (!rushSeen) {
          rushSeen = true;
          shakeCamera(cam, RUSH_SHAKE);
        }
      } else if (blow && en.entity.alive && simTime >= blow.at - TICK && simTime < blow.at + TELEGRAPH_AFTER) {
        progress = 1 + Math.max(0, simTime - blow.at) / (TELEGRAPH_AFTER / 0.3);
      } else if (blow && (!b?.charge || !en.entity.alive)) {
        lastBlow.delete(id);
        blow = undefined;
      }
      if (b && !b.charge) rushSeen = false;
      if (progress === null || !blow) vfx.telegraph(id, 0, 0, 0, 0, 0, null);
      else if (blow.line) vfx.telegraphLine(id, blow.x, blow.z, blow.yaw, blow.reach, blow.width, progress);
      else vfx.telegraph(id, blow.x, blow.z, blow.yaw, blow.reach, blow.arc, progress);
    }

    if (boss) {
      const a = byId.get(boss.entity.id)!;
      const zoomed = boss.entity.alive && boss.group.aggroed && world.hero.alive;
      cam.zoomTarget = zoomed ? BOSS_ZOOM : 1;
      if (bossLight) {
        bossLight.position.set(a.pos.x, a.pos.y + BOSS_LIGHT.height, a.pos.z);
        const fade = boss.entity.alive ? 1 : Math.max(0, 1 - (simTime - boss.entity.anim.startedAt) / 1.5);
        bossLight.intensity = BOSS_LIGHT.intensity * fade * (a.figure.root.visible ? 1 : 0);
      }
      info.boss = info.boss ?? { id: boss.entity.id, hp: 0, maxHp: 0, engaged: false, phase: 1, state: '', move: null };
      info.boss.hp = boss.entity.hp;
      info.boss.maxHp = boss.entity.maxHp;
      info.boss.engaged = hudBoss()!.engaged;
      info.boss.phase = boss.boss!.phase;
      info.boss.state = boss.state;
      info.boss.move = boss.boss!.move;
    }
  }

  function aimCamera(dt: number): void {
    if (overview) {
      camera.position.copy(OVERVIEW.position);
      camera.lookAt(OVERVIEW.lookAt);
    } else {
      const h = heroActor.pos;
      // Smooth the height a little: the floor is bumpy.
      camY += (h.y - camY) * Math.min(1, dt * 8);
      const pose = topDownCamera(cam, { x: h.x, y: camY, z: h.z }, dt);
      camera.position.set(pose.position.x, pose.position.y, pose.position.z);
      camera.lookAt(lookAt.set(pose.lookAt.x, pose.lookAt.y, pose.lookAt.z));
    }
    camera.updateMatrixWorld();
    lantern.position.set(heroActor.pos.x, heroActor.pos.y + (LV.h ?? 3.2), heroActor.pos.z + 1.2);
    for (const cut of cutaways.values()) {
      cut.eye.value.copy(camera.position);
      cut.chest.value.set(heroActor.pos.x, heroActor.pos.y + 1.0, heroActor.pos.z);
      cut.feetY.value = heroActor.pos.y;
    }
  }

  const game: Game = {
    scene,
    camera,
    world,
    info,
    timeScale: 1,
    bot: null,
    update(frameDt: number): void {
      const dt = Math.max(0, frameDt) * game.timeScale;
      // Hit-stop: the game (sim, animation, effects) stands still for a few hundredths; the camera shake goes on.
      const freeze = Math.min(dt, hitStop);
      hitStop -= freeze;
      sinceStop += dt;
      const play = dt - freeze;
      clock += play;

      const frame = o.input?.read() ?? null;
      if (frame) feed.accept(frame, world.hero.alive);

      events.length = 0;
      alpha = stepper.advance(
        play,
        () => {
          for (const p of world.projectiles) {
            const prev = projectilePrev.get(p.id);
            if (prev) {
              prev.x = p.pos.x;
              prev.z = p.pos.z;
            }
          }
          const fed = feed.next(CAMERA_YAW);
          return game.bot?.(world) ?? fed;
        },
        () => {
          for (const ev of world.events) {
            events.push(ev);
            onEvent(ev, world.time);
          }
        },
      );
      if (frameHits > 0) {
        shakeCamera(cam, frameShake + Math.min(MULTI_SHAKE_MAX, MULTI_SHAKE * (frameHits - 1)));
        frameShake = frameHits = 0;
      }
      // Render time on the sim clock: between the last two ticks.
      const simTime = world.time - (1 - alpha) * TICK;

      // While a glaive flies (the effects draw it), the hero's right hand is empty, also once her throw clip is over.
      heroActor.figure.hideBone(GLAIVE_BONE, world.projectiles.length > 0);
      placeActors(simTime, play);
      placeEffects(simTime);
      for (const p of world.projectiles) {
        const prev = projectilePrev.get(p.id);
        if (!prev) continue;
        vfx.glaiveAt(p.id, prev.x + (p.pos.x - prev.x) * alpha, prev.z + (p.pos.z - prev.z) * alpha);
      }

      aimCamera(dt);
      vfx.update(clock, heroActor.pos);
      grotto.update(clock, heroActor.pos);

      hudTime = simTime;
      o.hud?.update(hudWorld, events, project);

      info.heroPos.x = world.hero.pos.x;
      info.heroPos.z = world.hero.pos.z;
      info.hp = world.hero.hp;
      let alive = 0;
      for (const en of world.enemies) if (en.entity.alive) alive++;
      info.enemiesAlive = alive;
    },
    resize(aspect: number): void {
      camera.aspect = aspect;
      camera.updateProjectionMatrix();
    },
    restart(): void {
      world.restart();
      feed.clear();
      resetEffects();
      snapTopDownCamera(cam, heroActor.pos.set(world.hero.pos.x, floor.heightAt(world.hero.pos.x, world.hero.pos.z), world.hero.pos.z));
    },
    revealForPrewarm(): () => void {
      const hideVfx = vfx.revealForPrewarm();
      const hidden = actors.filter((a) => !a.figure.root.visible);
      for (const a of hidden) a.figure.root.visible = true;
      return () => {
        hideVfx();
        for (const a of hidden) a.figure.root.visible = false;
      };
    },
    dispose(): void {
      for (const a of actors) a.figure.dispose();
      disposeTree(blobs);
      vfx.dispose();
      for (const { mesh, original } of swapped) mesh.material = original;
      for (const cut of cutaways.values()) cut.material.dispose();
      if (ceiling) ceiling.visible = ceilingWasVisible;
      grotto.dispose();
      scene.clear();
    },
  };
  return game;
}
