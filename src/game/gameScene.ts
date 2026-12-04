import { Color, FogExp2, PerspectiveCamera, PointLight, Scene, Vector3, type InstancedMesh, type Material, type Mesh, type Object3D } from 'three';
import type { MeshStandardNodeMaterial, WebGPURenderer } from 'three/webgpu';
import { float, interleavedGradientNoise, positionWorld, screenCoordinate, smoothstep, uniform } from 'three/tsl';
import { ABILITIES, BASIC } from '../data/demonHunter';
import { grottoEntrance } from '../data/encounters/grottoEntrance';
import navJson from '../data/nav/grotto_nav.json';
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
import type { Hud, HudWorld } from '../ui/hud';
import { animController, locomotionRate } from './animController';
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
const SINK_DEPTH: Record<Entity['kind'], number> = { hero: 0, crab: 0.9, thug: 1.4 };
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
const HIT_HEIGHT: Record<Entity['kind'], number> = { hero: 1.1, crab: 0.55, thug: 1.15 };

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

// ---------------------------------------------------------------- walls between the camera and the hero
/** Rock closer than this (m) to the line from the camera to the hero's chest is cut away, dithered. */
const CUT_RADIUS = 2.1;
/** ... but only above the hero's feet + CUT_FLOOR (m), so the ground he stands on stays. */
const CUT_FLOOR = 0.35;

/** The fixed debug camera of `?gamecam=overview`: high over the entrance, all three groups in view. */
const OVERVIEW = { position: new Vector3(0.5, 24, 10), lookAt: new Vector3(0.5, 0, -0.5) };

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
  /** Most sim ticks one frame may run (default 5); `?debug=1&simspeed=N` raises it. */
  maxSteps?: number;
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
}

const lerpAngle = (a: number, b: number, t: number): number => a + wrapPi(b - a) * t;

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
  for (const name of ['Walls', 'Rocks']) {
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
  const nav = NavGrid.fromJson(navJson as NavJson);
  const spawn = (navJson as NavJson).heroSpawn;
  const world = new World(nav, o.seed, { pos: { x: spawn.x, z: spawn.z }, yaw: spawn.yaw });
  world.spawnEncounter(grottoEntrance, (navJson as NavJson).enemySpawns);
  const stepper = new Stepper(world, o.maxSteps);
  const feed = new CommandFeed();

  // ---- figures
  const black = new Color(0, 0, 0);
  const actors: Actor[] = [];
  for (const entity of world.entities.values()) {
    const figure = new FigureView(file(FIGURE_URLS[entity.kind]), black);
    figure.root.name = `${entity.kind}_${entity.id}`;
    scene.add(figure.root);
    actors.push({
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

  // ---- effects
  const vfx = createCombatVfx(floor);
  scene.add(vfx.root);
  let slamAt: number | null = null; // sim time the demon leap lands
  /** Projectile positions before the current tick, for interpolation (entries reused). */
  const projectilePrev = new Map<number, { x: number; z: number }>();
  const freePrev: Array<{ x: number; z: number }> = [];
  /** The last blow of each enemy that wound up, so its cone can flash when it lands. */
  const lastBlow = new Map<EntityId, { at: number; yaw: number }>();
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
  };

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

      // Dead enemies sink into the sand after a while and stay hidden until they respawn.
      let sink = 0;
      if (!e.alive && e.kind !== 'hero' && e.anim.clip === 'death') {
        sink = Math.min(1, Math.max(0, (simTime - e.anim.startedAt - SINK_DELAY) / SINK_SECONDS));
        y -= sink * SINK_DEPTH[e.kind];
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
      blobSpot.position.y = a.pos.y + sink * SINK_DEPTH[e.kind];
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
      const a = byId.get(en.entity.id)!;
      const { reach, arc } = en.def.attack;
      let progress: number | null = null;
      let yaw = en.attackYaw;
      if (en.entity.alive && en.hitAt !== null && en.windupAt !== null) {
        progress = Math.max(0, (simTime - en.windupAt) / Math.max(1e-3, en.hitAt - en.windupAt));
        if (!lastBlow.has(en.entity.id)) info.feedback.telegraphs++;
        lastBlow.set(en.entity.id, { at: en.hitAt, yaw });
      } else {
        const blow = lastBlow.get(en.entity.id);
        if (blow && en.entity.alive && simTime >= blow.at - TICK && simTime < blow.at + TELEGRAPH_AFTER) {
          progress = 1 + Math.max(0, simTime - blow.at) / (TELEGRAPH_AFTER / 0.3);
          yaw = blow.yaw;
        } else if (blow) lastBlow.delete(en.entity.id);
      }
      vfx.telegraph(en.entity.id, a.pos.x, a.pos.z, yaw, reach, arc, progress);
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
