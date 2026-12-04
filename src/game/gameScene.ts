import { Color, FogExp2, PerspectiveCamera, Scene, Vector3, type InstancedMesh, type Mesh } from 'three';
import type { WebGPURenderer } from 'three/webgpu';
import { ABILITIES } from '../data/guardian';
import { grottoEntrance } from '../data/encounters/grottoEntrance';
import navJson from '../data/nav/grotto_nav.json';
import type { InputSource } from '../input/frame';
import { BACKGROUND } from '../render/createRenderer';
import type { Vec3 } from '../render/thirdPersonCamera';
import { createBlobShadows, setBlobSpot, type BlobSpot } from '../render/vfx';
import { createGrottoWorld, type PreparedAssets } from '../scenes/grottoWorld';
import { disposeTree, type GameScene } from '../scenes/scene';
import { TriangleGrid } from '../scenes/triangleGrid';
import { wrapPi } from '../sim/angles';
import { NavGrid, type NavJson } from '../sim/navGrid';
import { Stepper } from '../sim/stepper';
import { TICK, type Command, type Entity, type EntityId, type SimEvent } from '../sim/types';
import { World } from '../sim/world';
import type { Hud, HudWorld } from '../ui/hud';
import { animController, locomotionRate } from './animController';
import { createCombatVfx } from './combatVfx';
import { CommandFeed } from './commands';
import { BLOB_RADIUS, FIGURE_URLS, FigureView } from './figureView';
import { createFollowCamera, followCamera, type WallTest } from './followCamera';
import { pickEntity, type PickTarget } from './picking';

// ---------------------------------------------------------------- look (as the look-dev scene)
const FOG_DENSITY = 0.022;
const CAMERA_FOV = 50;

// ---------------------------------------------------------------- figures
/** Seconds after `death` before a dead enemy starts to sink, how long it sinks and how deep (m). */
const SINK_DELAY = 4;
const SINK_SECONDS = 1.5;
const SINK_DEPTH: Record<Entity['kind'], number> = { hero: 0, crab: 0.9, thug: 1.4 };
/** Seconds a hit flash lasts. */
const FLASH_SECONDS = 0.18;
/** How quickly the rendered speed follows the measured one (s). */
const SPEED_SMOOTHING = 0.12;
/** A jump of more than this in one frame is a teleport (respawn), not movement (m). */
const TELEPORT = 2;
/** A figure's ambient light is sampled again once it has moved this far (m), and eases to it at this rate (1/s). */
const AMBIENT_RESAMPLE = 0.3;
const AMBIENT_EASE = 4;
/** Tap targets: generous upright cylinders (m), easier to hit with a thumb than the bodies themselves. */
const PICK_SHAPE: Record<'crab' | 'thug', { radius: number; height: number }> = {
  crab: { radius: 1.0, height: 1.1 },
  thug: { radius: 0.7, height: 2.0 },
};
/** Target ring radius under each kind (m). */
const RING_RADIUS: Record<'crab' | 'thug', number> = { crab: 1.25, thug: 0.85 };
/** Height on a figure that `screenPos` reports (m above its feet). */
const SCREEN_ANCHOR = 0.6;

/** The fixed debug camera of `?gamecam=overview`: high over the entrance, all three groups in view. */
const OVERVIEW = { position: new Vector3(0.5, 24, 10), lookAt: new Vector3(0.5, 0, -0.5) };

/** What `window.__game` shows; updated every frame. */
export interface GameInfo {
  /** Set by the app once the first frame is on screen. */
  ready: boolean;
  heroPos: { x: number; z: number };
  target: EntityId | null;
  hp: number;
  rage: number;
  enemiesAlive: number;
  /** Ids of the encounter's enemies, in spawn order. */
  enemyIds: EntityId[];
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
  pick: PickTarget | null;
}

const lerpAngle = (a: number, b: number, t: number): number => a + wrapPi(b - a) * t;

/** All the triangles of the meshes under `node`, world space, in one grid for segment tests. */
function wallGrid(node: { traverse(fn: (o: unknown) => void): void } | undefined): TriangleGrid | null {
  if (!node) return null;
  const positions: number[] = [];
  const index: number[] = [];
  const v = new Vector3();
  node.traverse((o) => {
    const mesh = o as Mesh;
    if (!mesh.isMesh) return;
    mesh.updateWorldMatrix(true, false);
    const attribute = mesh.geometry.getAttribute('position');
    const base = positions.length / 3;
    for (let i = 0; i < attribute.count; i++) {
      v.fromBufferAttribute(attribute, i).applyMatrix4(mesh.matrixWorld);
      positions.push(v.x, v.y, v.z);
    }
    const src = mesh.geometry.index;
    if (src) for (let i = 0; i < src.count; i++) index.push(base + src.getX(i));
    else for (let i = 0; i < attribute.count; i++) index.push(base + i);
  });
  return index.length ? TriangleGrid.build(new Float32Array(positions), new Uint32Array(index), 2) : null;
}

/**
 * The playable game: the grotto world, the sim (30 Hz) with the entrance encounter, a figure per entity
 * drawn at the interpolated sim state, the follow camera, combat effects and the HUD.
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
    const kind = entity.kind;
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
      pick: kind === 'hero' ? null : { id: entity.id, pos: { x: 0, y: 0, z: 0 }, ...PICK_SHAPE[kind] },
    });
  }
  const heroActor = actors.find((a) => a.entity === world.hero)!;
  const byId = new Map(actors.map((a) => [a.entity.id, a]));
  const pickTargets: PickTarget[] = [];

  const blobs: InstancedMesh = createBlobShadows(
    actors.map((a) => ({ position: a.pos, normal: { x: 0, y: 1, z: 0 }, radius: BLOB_RADIUS[a.entity.kind] })),
  );
  blobs.frustumCulled = false; // they move; the bounds are computed once
  scene.add(blobs);
  const blobSpot: BlobSpot = { position: { x: 0, y: 0, z: 0 }, normal: { x: 0, y: 1, z: 0 }, radius: 0 };

  // ---- effects
  const vfx = createCombatVfx(floor);
  scene.add(vfx.root);
  let clapAt: number | null = null; // sim time the thunder clap lands
  /** Projectile positions before the current tick, for interpolation (entries reused). */
  const projectilePrev = new Map<number, { x: number; z: number }>();
  const freePrev: Array<{ x: number; z: number }> = [];

  // ---- camera
  const camera = new PerspectiveCamera(CAMERA_FOV, 2, 0.1, 90);
  const walls = wallGrid(prepared.grotto.scene.getObjectByName('Walls'));
  const wallTest: WallTest | null = walls ? (from, to) => walls.raycast(from, to) : null;
  // Start behind the hero: the camera yaw that looks along his facing.
  const cam = createFollowCamera(world.hero.yaw + Math.PI, wallTest);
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
    target: null,
    hp: world.hero.hp,
    rage: 0,
    enemiesAlive: world.enemies.length,
    enemyIds: world.enemies.map((en) => en.entity.id),
    screenPos(id) {
      const a = byId.get(id);
      if (!a) return null;
      const s = toScreen(a.pos.x, a.pos.y + SCREEN_ANCHOR, a.pos.z);
      return s ? { x: s.x, y: s.y } : null;
    },
  };

  const events: SimEvent[] = [];
  let clock = 0; // render seconds (scaled), for animation fades and effects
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
  /** Camera back behind the hero (start, respawn, restart). */
  const cameraBehindHero = (): void => {
    cam.yaw = wrapPi(world.hero.yaw + Math.PI);
    cam.sinceTurn = 0;
  };

  function onEvent(ev: SimEvent, tickTime: number): void {
    switch (ev.type) {
      case 'damage': {
        const a = byId.get(ev.target);
        if (a && ev.amount > 0) a.hitAt = clock;
        return;
      }
      case 'ability':
        if (ev.ability === 'thunder_clap') clapAt = tickTime + ABILITIES.thunder_clap.impact;
        return;
      case 'heal':
        if (ev.target === world.hero.id) vfx.potion();
        return;
      case 'projectile': {
        vfx.shieldStart(ev.id, ev.from.x, ev.from.z);
        const prev = freePrev.pop() ?? { x: 0, z: 0 };
        prev.x = ev.from.x;
        prev.z = ev.from.z;
        projectilePrev.set(ev.id, prev);
        return;
      }
      case 'projectileEnd': {
        vfx.shieldEnd(ev.id);
        const prev = projectilePrev.get(ev.id);
        if (prev) freePrev.push(prev);
        projectilePrev.delete(ev.id);
        return;
      }
      case 'heroDeath':
        clapAt = null;
        feed.clear();
        return;
      case 'respawn':
        feed.clear();
        resetEffects();
        cameraBehindHero();
        return;
    }
  }

  /** Stops every running effect and hit flash (restart, respawn): nothing of the last fight carries over. */
  function resetEffects(): void {
    clapAt = null;
    for (const [id, prev] of projectilePrev) {
      vfx.shieldEnd(id);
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
    pickTargets.length = 0;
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
      a.figure.flash.value = Math.max(0, 1 - (clock - a.hitAt) / FLASH_SECONDS);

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

      if (a.pick && e.alive) {
        a.pick.pos.x = x;
        a.pick.pos.y = y;
        a.pick.pos.z = z;
        pickTargets.push(a.pick);
      }
    });
  }

  function aimCamera(yawDelta: number, dt: number): void {
    if (overview) {
      camera.position.copy(OVERVIEW.position);
      camera.lookAt(OVERVIEW.lookAt);
    } else {
      const h = heroActor.pos;
      // Smooth the height a little: the floor is bumpy.
      camY += (h.y - camY) * Math.min(1, dt * 8);
      const pose = followCamera(cam, { x: h.x, y: camY, z: h.z }, { yawDelta, heroYaw: heroActor.yaw, heroSpeed: heroActor.speed }, dt);
      camera.position.set(pose.position.x, pose.position.y, pose.position.z);
      camera.lookAt(lookAt.set(pose.lookAt.x, pose.lookAt.y, pose.lookAt.z));
    }
    camera.updateMatrixWorld();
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
      clock += dt;

      // Input: a tap picks on the frame the player saw (last frame's camera and figures).
      const frame = o.input?.read() ?? null;
      if (frame) {
        let target: EntityId | 'clear' | null = null;
        if (frame.tap) {
          const ndc = { x: (frame.tap.x / window.innerWidth) * 2 - 1, y: -(frame.tap.y / window.innerHeight) * 2 + 1 };
          target = pickEntity(ndc, camera, pickTargets) ?? 'clear';
        }
        feed.accept(frame, target, world.hero.alive);
      }

      events.length = 0;
      alpha = stepper.advance(
        dt,
        () => {
          for (const p of world.projectiles) {
            const prev = projectilePrev.get(p.id);
            if (prev) {
              prev.x = p.pos.x;
              prev.z = p.pos.z;
            }
          }
          const fed = feed.next(cam.yaw);
          return game.bot?.(world) ?? fed;
        },
        () => {
          for (const ev of world.events) {
            events.push(ev);
            onEvent(ev, world.time);
          }
        },
      );
      // Render time on the sim clock: between the last two ticks.
      const simTime = world.time - (1 - alpha) * TICK;

      placeActors(simTime, dt);

      // Effects.
      if (clapAt !== null && simTime >= clapAt) {
        vfx.thunderClap(heroActor.pos.x, heroActor.pos.z);
        clapAt = null;
      }
      for (const p of world.projectiles) {
        const prev = projectilePrev.get(p.id);
        if (!prev) continue;
        vfx.shieldAt(p.id, prev.x + (p.pos.x - prev.x) * alpha, prev.z + (p.pos.z - prev.z) * alpha);
      }
      const t = world.heroState.target !== null ? byId.get(world.heroState.target) : undefined;
      if (t && t.entity.alive && t.entity.kind !== 'hero') vfx.setTarget(t.pos.x, t.pos.z, RING_RADIUS[t.entity.kind]);
      else vfx.setTarget(0, 0, 0);

      aimCamera(frame?.cameraYawDelta ?? 0, dt);
      vfx.update(clock, heroActor.pos, camera.position);
      grotto.update(clock, heroActor.pos);

      hudTime = simTime;
      o.hud?.update(hudWorld, events, project);

      info.heroPos.x = world.hero.pos.x;
      info.heroPos.z = world.hero.pos.z;
      info.target = world.heroState.target;
      info.hp = world.hero.hp;
      info.rage = world.heroState.rage;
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
      cameraBehindHero();
      resetEffects();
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
      grotto.dispose();
      scene.clear();
    },
  };
  return game;
}
