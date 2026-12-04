import {
  AnimationMixer,
  Color,
  FogExp2,
  PerspectiveCamera,
  Quaternion,
  Scene,
  Vector3,
  type AnimationClip,
  type Object3D,
} from 'three';
import type { WebGPURenderer } from 'three/webgpu';
import { uniform } from 'three/tsl';
import type { GLTF } from 'three/addons/loaders/GLTFLoader.js';
import { clone as cloneSkinned } from 'three/addons/utils/SkeletonUtils.js';
import { BACKGROUND } from '../render/createRenderer';
import { modelUrl } from '../assets/models';
import { cameraPose, type Vec3 } from '../render/thirdPersonCamera';
import { createBlobShadows, createFireball, type BlobSpot, type FireballPath } from '../render/vfx';
import { setAmbient } from './bakedLight';
import { createGrottoWorld, type PreparedAssets } from './grottoWorld';
import { disposeTree, type GameScene } from './scene';

const HERO_URL = modelUrl('hero_guardian');
const CRAB_URL = modelUrl('enemy_crab');
const THUG_URL = modelUrl('enemy_thug');
export const environmentUrl = (asset: string | null): string => modelUrl(asset ?? 'grotto_lookdev');

/** Files the scene needs; `asset` replaces the grotto (see `readFlags`). */
export function lookdevAssetUrls(asset: string | null): string[] {
  return [environmentUrl(asset), HERO_URL, CRAB_URL, THUG_URL];
}

// ---------------------------------------------------------------- look
const FOG_DENSITY = 0.022;
const CAMERA_FOV = 50; // vertical, as in the Blender control renders
const SHOT_FREEZE_SECONDS = 2;

type EnemyKind = 'crab' | 'thug';
/** 15 of the 17 `EnemySpawn_*` points: crabs on the beach and by the pools, thugs around the camp. */
const ENEMIES: ReadonlyArray<{ spawn: number; kind: EnemyKind }> = [
  { spawn: 1, kind: 'crab' },
  { spawn: 2, kind: 'crab' },
  { spawn: 3, kind: 'crab' },
  { spawn: 4, kind: 'crab' },
  { spawn: 5, kind: 'thug' },
  { spawn: 6, kind: 'thug' },
  { spawn: 7, kind: 'thug' },
  { spawn: 8, kind: 'thug' },
  { spawn: 9, kind: 'thug' },
  { spawn: 10, kind: 'crab' },
  { spawn: 11, kind: 'thug' },
  { spawn: 12, kind: 'thug' },
  { spawn: 13, kind: 'thug' },
  { spawn: 14, kind: 'crab' },
  { spawn: 17, kind: 'crab' },
];
const BLOB_RADIUS: Record<EnemyKind | 'hero', number> = { hero: 0.85, thug: 0.8, crab: 1.3 };

/** The fireball's lap in normal play: a wide loop over the middle of the cave. */
const FIREBALL_LOOP: FireballPath = {
  centre: { x: -2.5, y: 2.3, z: 0 },
  axisA: { x: 7.5, y: 0, z: 0 },
  axisB: { x: 0, y: 0.5, z: 4.8 },
  period: 9,
  phase: 0,
  bob: 0.25,
};

/** Flight path that has the fireball at `at`, moving along `velocity` (m/s), when a shot freezes. */
function fireballThrough(at: Vec3, velocity: Vec3, bend: Vec3, period: number): FireballPath {
  // On the ellipse centre + A cos(s) + B sin(s), s = -90 deg is the point centre - B with velocity along A.
  const k = period / (2 * Math.PI);
  return {
    centre: { x: at.x + bend.x, y: at.y + bend.y, z: at.z + bend.z },
    axisA: { x: velocity.x * k, y: velocity.y * k, z: velocity.z * k },
    axisB: bend,
    period,
    phase: 0.75 - SHOT_FREEZE_SECONDS / period,
    bob: 0.05,
  };
}

/** How a `?shot=N` still deviates from the plain `CameraShot_N` view with the hero idling at the spawn. */
interface ShotStaging {
  /** Which `CameraShot_*` to stand at, if not the one with the shot's own number. */
  view?: number;
  /** Camera move relative to the `CameraShot_*`, in the camera's own axes (x right, y up, z back). */
  cameraOffset?: Vec3;
  /** Instead of a `CameraShot_*`: the third-person camera pulled in on the hero (see `cameraPose`). */
  closeUp?: { yawDeg: number; distance: number; height: number };
  /** Hero on the floor at x/z, facing `yawDeg` (0 = +z, 90 = +x), frozen `clipTime` seconds into `clip`. */
  hero?: { x: number; z: number; yawDeg: number; clip: string; clipTime: number };
  fireball?: FireballPath;
}
const SHOTS: Record<number, ShotStaging> = {
  // 1 Entrance: the light shaft, the hero seen from behind. Exactly as authored in Blender.
  1: {},
  // 2 Fight by the pool: the hero strikes, the fireball flies from him towards the thug on the right.
  2: {
    cameraOffset: { x: 0, y: -0.5, z: -0.8 },
    hero: { x: 3.2, z: -0.2, yawDeg: 22, clip: 'attack', clipTime: 0.317 }, // mid-swing (impact is at 0.35 s)
    fireball: fireballThrough({ x: 4.9, y: 2.0, z: 2.2 }, { x: 1.5, y: 0, z: 3.3 }, { x: 0.9, y: -0.2, z: -0.4 }, 5),
  },
  // 3 Guardian close in front of the big glowing pool, shield raised against an incoming fireball.
  //   No CameraShot frames a figure at a pool, so this uses the game camera, pulled in.
  3: {
    closeUp: { yawDeg: -35, distance: 3.0, height: 2.0 },
    hero: { x: 11.6, z: 4.3, yawDeg: 15, clip: 'block', clipTime: 0.3 },
    fireball: fireballThrough({ x: 13.3, y: 2.5, z: 3.9 }, { x: -2.3, y: -0.2, z: 0.2 }, { x: 0.2, y: 0.4, z: -0.8 }, 6),
  },
  // 4 Overview of the smugglers' corner with its torches; the hero walks up to the camp.
  //   CameraShot_3 is the view Blender authored for the camp (CameraShot_4 is the wide cave view).
  4: {
    view: 3,
    cameraOffset: { x: 0.6, y: 0.2, z: -1.2 },
    hero: { x: -1.8, z: 3.4, yawDeg: 32, clip: 'idle', clipTime: 0.5 },
  },
};

// ---------------------------------------------------------------- helpers
/** Deterministic random numbers, so every run and every screenshot shows the same scene. */
function mulberry32(seed: number): () => number {
  let a = seed;
  return () => {
    a = (a + 0x6d2b79f5) | 0;
    let t = Math.imul(a ^ (a >>> 15), 1 | a);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

// ---------------------------------------------------------------- scene
export interface Lookdev extends GameScene {
  /** Seconds after which a `?shot=N` scene stands still; `null` in normal play. */
  freezeAt: number | null;
  /** Scene seconds so far (never beyond `freezeAt`). */
  readonly time: number;
}

interface Figure {
  root: Object3D;
  mixer: AnimationMixer;
  /** Seconds added to the scene time, so the figures do not move in step. */
  offset: number;
  /** Fixed animation time for a staged pose; overrides the scene time. */
  frozenAt: number | null;
}

function spawnFigure(source: GLTF, clipName: string, offset: number): Figure {
  const root = cloneSkinned(source.scene);
  const mixer = new AnimationMixer(root);
  const clip = source.animations.find((c: AnimationClip) => c.name === clipName);
  if (!clip) throw new Error(`Model has no animation "${clipName}"`);
  mixer.clipAction(clip).play();
  return { root, mixer, offset, frozenAt: null };
}

const Y_AXIS = new Vector3(0, 1, 0);

/** Builds the benchmark scene from the prepared files. `shot` selects a staged still (1..4) or normal play. */
export function createLookdev(renderer: WebGPURenderer, prepared: PreparedAssets, o: { shot: number | null }): Lookdev {
  const file = (url: string): GLTF => {
    const gltf = prepared.figures.get(url);
    if (!gltf) throw new Error(`Asset not loaded: ${url}`);
    return gltf;
  };
  const staging: ShotStaging | null = o.shot !== null ? (SHOTS[o.shot] ?? null) : null;
  const random = mulberry32(7);
  const time = uniform(0); // for the fireball; the world keeps its own

  const scene = new Scene();
  scene.background = new Color(BACKGROUND);
  scene.fog = new FogExp2(BACKGROUND, FOG_DENSITY);

  const world = createGrottoWorld(renderer, prepared);
  scene.add(world.root);
  const { floor, anchors } = world;
  const probe = world.probe;

  // ---- figures
  const figures: Figure[] = [];
  const blobs: BlobSpot[] = [];
  const place = (figure: Figure, position: Vector3, quaternion: Quaternion, kind: EnemyKind | 'hero'): void => {
    figure.root.position.copy(position);
    figure.root.quaternion.copy(quaternion);
    scene.add(figure.root);
    figures.push(figure);
    blobs.push({ position, normal: floor.normalAt(position.x, position.z), radius: BLOB_RADIUS[kind] });
    if (probe) setAmbient(figure.root, probe.sample(position.x, position.z));
  };

  const heroPosition = new Vector3(anchors.heroSpawn.pos.x, anchors.heroSpawn.pos.y, anchors.heroSpawn.pos.z);
  const heroQuaternion = new Quaternion().setFromAxisAngle(Y_AXIS, anchors.heroSpawn.yaw);
  const heroFile = file(HERO_URL);
  const enemyFiles: Record<EnemyKind, GLTF> = { crab: file(CRAB_URL), thug: file(THUG_URL) };
  const hero = spawnFigure(heroFile, staging?.hero?.clip ?? 'idle', 0);
  if (staging?.hero) {
    const h = staging.hero;
    heroPosition.set(h.x, floor.heightAt(h.x, h.z), h.z);
    heroQuaternion.setFromAxisAngle(Y_AXIS, (h.yawDeg * Math.PI) / 180);
    hero.frozenAt = h.clipTime;
  }
  place(hero, heroPosition, heroQuaternion, 'hero');

  for (const { spawn, kind } of ENEMIES) {
    const at = anchors.enemySpawns[spawn - 1];
    if (!at) throw new Error(`Grotto has no node "EnemySpawn_${spawn}"`);
    const q = new Quaternion().setFromAxisAngle(Y_AXIS, anchors.enemyYaws[spawn - 1]);
    place(spawnFigure(enemyFiles[kind], 'idle', random() * 2), new Vector3(at.x, at.y, at.z), q, kind);
  }
  const blobShadows = createBlobShadows(blobs);
  scene.add(blobShadows);

  // ---- the fireball is a real-time light of its own; the torches' are the world's
  const fireball = createFireball(time, staging?.fireball ?? FIREBALL_LOOP);
  scene.add(fireball.mesh, fireball.light);

  // ---- camera
  const camera = new PerspectiveCamera(CAMERA_FOV, 2, 0.1, 90);
  const heroYaw = Math.atan2(-Math.sin(anchors.heroSpawn.yaw), -Math.cos(anchors.heroSpawn.yaw)); // camera yaw that looks along the hero's facing
  const lookAt = new Vector3();
  const aim = (pose: { position: Vec3; lookAt: Vec3 }): void => {
    camera.position.set(pose.position.x, pose.position.y, pose.position.z);
    camera.lookAt(lookAt.set(pose.lookAt.x, pose.lookAt.y, pose.lookAt.z));
  };
  if (staging?.closeUp) {
    const { yawDeg, distance, height } = staging.closeUp;
    aim(cameraPose(heroPosition, (yawDeg * Math.PI) / 180, { distance, height, pitch: 0 }));
  } else if (o.shot !== null && staging) {
    const n = staging.view ?? o.shot;
    const view = anchors.cameraShots[n - 1];
    if (!view) throw new Error(`Grotto has no node "CameraShot_${n}"`);
    const quaternion = new Quaternion(...view.quat);
    camera.position.set(view.pos.x, view.pos.y, view.pos.z);
    camera.quaternion.copy(quaternion);
    const off = staging.cameraOffset;
    if (off) camera.position.add(new Vector3(off.x, off.y, off.z).applyQuaternion(quaternion));
  }

  const freezeAt = staging ? SHOT_FREEZE_SECONDS : null;
  let elapsed = 0;
  return {
    scene,
    camera,
    freezeAt,
    get time(): number {
      return elapsed;
    },
    update(dt: number): void {
      elapsed += dt;
      if (freezeAt !== null) elapsed = Math.min(elapsed, freezeAt);
      const t = elapsed;
      time.value = t;
      world.update(t, heroPosition);
      for (const figure of figures) figure.mixer.setTime(figure.frozenAt ?? t + figure.offset);
      fireball.update(t);
      if (!staging) {
        // Slow tracking shot: the camera sways around its place behind the hero.
        aim(cameraPose(heroPosition, heroYaw + 0.5 * Math.sin(t * 0.11)));
      }
    },
    resize(aspect: number): void {
      camera.aspect = aspect;
      camera.updateProjectionMatrix();
    },
    dispose(): void {
      for (const figure of figures) {
        figure.mixer.stopAllAction();
        figure.mixer.uncacheRoot(figure.root);
        figure.root.removeFromParent(); // the geometries and materials belong to the prepared files
      }
      disposeTree(blobShadows);
      disposeTree(fireball.mesh);
      world.dispose();
      scene.clear();
    },
  };
}
