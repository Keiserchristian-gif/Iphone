import {
  AnimationMixer,
  BackSide,
  Color,
  DoubleSide,
  FogExp2,
  Mesh,
  Object3D,
  PerspectiveCamera,
  PointLight,
  Quaternion,
  Scene,
  SphereGeometry,
  Vector3,
  type AnimationClip,
  type Material,
  type MeshStandardMaterial,
  type Texture,
} from 'three';
import { MeshBasicNodeMaterial, PMREMGenerator, type WebGPURenderer } from 'three/webgpu';
import { normalLocal, smoothstep, uniform, vec3 } from 'three/tsl';
import type { GLTF } from 'three/addons/loaders/GLTFLoader.js';
import { clone as cloneSkinned } from 'three/addons/utils/SkeletonUtils.js';
import { BACKGROUND } from '../render/createRenderer';
import { createLightShaft } from '../render/lightShaft';
import { cameraPose, type Vec3 } from '../render/thirdPersonCamera';
import {
  createBlobShadows,
  createFireball,
  createFlames,
  flicker,
  TORCH_GLOW,
  type BlobSpot,
  type FireballPath,
} from '../render/vfx';
import { createWaterMaterial } from '../render/water';
import { ambientMaterial, bakedMaterial, LightProbe, setAmbient } from './bakedLight';
import { HeightField } from './heightField';

const ASSET_DIR = 'assets/';
const HERO_URL = `${ASSET_DIR}hero_guardian.glb`;
const CRAB_URL = `${ASSET_DIR}enemy_crab.glb`;
const THUG_URL = `${ASSET_DIR}enemy_thug.glb`;
const environmentUrl = (asset: string | null): string => `${ASSET_DIR}${asset ?? 'grotto_lookdev'}.glb`;

/** Files the scene needs; `asset` replaces the grotto (see `readFlags`). */
export function lookdevAssetUrls(asset: string | null): string[] {
  return [environmentUrl(asset), HERO_URL, CRAB_URL, THUG_URL];
}

// ---------------------------------------------------------------- look
const FOG_DENSITY = 0.022;
const CAMERA_FOV = 50; // vertical, as in the Blender control renders
/** The file's 0.5 turns the floor into gold foil under the real-time lights. */
const WET_ROCK_ROUGHNESS = 0.68;
const WET_ROCK_NORMAL_SCALE = 0.7;
/** Damp, grey-cool sand: the file's dry beige turns the shaft's pool of light into a cream plate. */
const DAMP_SAND_TINT = new Color(0.62, 0.68, 0.76);
/** Only metals mirror the environment map; everything else is lit by the bake and the lights alone. */
const METAL_ENV_INTENSITY = 1.0;
/** Below the file's 3, so the bloom stays on the single spots of the shell. */
const CRAB_GLOW_INTENSITY = 1.6;
/** The file's 12 is a Cycles light level; here the opening only has to read as bright sky. */
const SKY_OPENING_INTENSITY = 2.2;
/** How much of the floor's baked light a figure standing on it receives as ambient light. */
const FIGURE_AMBIENT = 0.65;
const TORCH_INTENSITY = 16;
const TORCH_RANGE = 11;
/** Real-time lights: the fireball plus the torches nearest to the hero. */
const TORCH_LIGHT_SLOTS = 3;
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
    hero: { x: 3.2, z: -0.2, yawDeg: 22, clip: 'attack', clipTime: 0.36 },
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

/** Swaps every material under `root` for what `replace` returns (asked once per material). */
function replaceMaterials(root: Object3D, replace: (material: MeshStandardMaterial) => Material): void {
  const done = new Map<Material, Material>();
  root.traverse((node) => {
    const mesh = node as Mesh;
    if (!mesh.isMesh) return;
    const old = mesh.material as MeshStandardMaterial; // glTF meshes carry exactly one material
    let next = done.get(old);
    if (!next) {
      next = replace(old);
      done.set(old, next);
    }
    mesh.material = next;
  });
}

function anchor(root: Object3D, name: string): { position: Vector3; quaternion: Quaternion } {
  const node = root.getObjectByName(name);
  if (!node) throw new Error(`Grotto has no node "${name}"`);
  return { position: node.getWorldPosition(new Vector3()), quaternion: node.getWorldQuaternion(new Quaternion()) };
}

function worldPositions(mesh: Mesh): Float32Array {
  const attribute = mesh.geometry.getAttribute('position');
  const out = new Float32Array(attribute.count * 3);
  const v = new Vector3();
  for (let i = 0; i < attribute.count; i++) {
    v.fromBufferAttribute(attribute, i).applyMatrix4(mesh.matrixWorld);
    out.set([v.x, v.y, v.z], i * 3);
  }
  return out;
}

/**
 * A dim stand-in for the cave as seen by reflective surfaces: night blue all round, turquoise from
 * the pools below, a cool patch overhead and a faint warm side. Gives the steel something to mirror.
 */
function createEnvironment(renderer: WebGPURenderer): Texture {
  const dir = normalLocal.normalize();
  const base = vec3(0.012, 0.022, 0.042);
  const pools = vec3(0.02, 0.2, 0.17).mul(smoothstep(-0.7, 0.25, dir.y).oneMinus());
  const sky = vec3(0.3, 0.42, 0.55).mul(smoothstep(0.7, 1.0, dir.y));
  const torches = vec3(0.5, 0.24, 0.07).mul(smoothstep(0.55, 1.0, dir.dot(vec3(0.5, 0.25, 0.83).normalize())));
  const material = new MeshBasicNodeMaterial();
  material.colorNode = base.add(pools).add(sky).add(torches);
  material.side = BackSide;
  const scene = new Scene();
  scene.add(new Mesh(new SphereGeometry(10, 32, 16), material));
  const generator = new PMREMGenerator(renderer);
  const target = generator.fromScene(scene, 0.04);
  generator.dispose();
  material.dispose();
  return target.texture;
}

// ---------------------------------------------------------------- scene
export interface Lookdev {
  scene: Scene;
  camera: PerspectiveCamera;
  /** Seconds after which a `?shot=N` scene stands still; `null` in normal play. */
  freezeAt: number | null;
  /** Poses everything for `time` seconds since the start. Everything is a pure function of `time`. */
  update(time: number): void;
  resize(aspect: number): void;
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

/** Builds the benchmark scene from the loaded files. `shot` selects a staged still (1..4) or normal play. */
export function createLookdev(
  renderer: WebGPURenderer,
  assets: Map<string, GLTF>,
  o: { asset: string | null; shot: number | null },
): Lookdev {
  const file = (url: string): GLTF => {
    const gltf = assets.get(url);
    if (!gltf) throw new Error(`Asset not loaded: ${url}`);
    return gltf;
  };
  const staging: ShotStaging | null = o.shot !== null ? (SHOTS[o.shot] ?? null) : null;
  const random = mulberry32(7);
  const time = uniform(0);

  const scene = new Scene();
  scene.background = new Color(BACKGROUND);
  scene.fog = new FogExp2(BACKGROUND, FOG_DENSITY);
  const environment = createEnvironment(renderer);

  // ---- grotto: baked light, water, anchors
  const grotto = file(environmentUrl(o.asset)).scene;
  scene.add(grotto);
  grotto.updateMatrixWorld(true);

  const floorMeshes: Mesh[] = [];
  grotto.getObjectByName('Floor')?.traverse((node) => {
    if ((node as Mesh).isMesh) floorMeshes.push(node as Mesh);
  });
  const floor = HeightField.fromPositions(floorMeshes.flatMap((mesh) => [...worldPositions(mesh)]), 0.5);
  const water = createWaterMaterial(time, floor);

  const anisotropy = Math.min(8, renderer.getMaxAnisotropy());
  let lightMap: Texture | null = null;
  replaceMaterials(grotto, (m) => {
    if (m.name === 'Water') return water;
    if (m.name === 'SkyGlow') {
      m.emissiveIntensity = SKY_OPENING_INTENSITY;
      m.fog = false;
    }
    if (!m.emissiveMap) return m;
    if (m.name === 'Sand') m.color.multiply(DAMP_SAND_TINT);
    if (m.name === 'WetRock') {
      m.roughness = WET_ROCK_ROUGHNESS;
      m.normalScale.setScalar(WET_ROCK_NORMAL_SCALE);
    }
    lightMap = m.emissiveMap; // one light map is shared by all static materials
    // The floor is seen at grazing angles; without this its normal map shimmers under the torches.
    for (const map of [m.map, m.normalMap, m.roughnessMap]) if (map) map.anisotropy = anisotropy;
    return bakedMaterial(renderer, m);
  });
  grotto.traverse((node) => {
    if ((node as Mesh).isMesh && (node as Mesh).material === water) node.renderOrder = 3;
  });
  const probe = lightMap ? LightProbe.fromLightMap(lightMap, floorMeshes) : null;
  const staticFlames = grotto.getObjectByName('Flames');
  if (staticFlames) staticFlames.visible = false; // replaced by animated sprites

  const torches = [1, 2, 3, 4].map((i) => anchor(grotto, `Torch_${i}`).position);
  scene.add(createFlames(time, torches));

  const shaft = anchor(grotto, 'LightShaft');
  const shaftDirection = new Vector3(0, 0, -1).applyQuaternion(shaft.quaternion);
  const shaftFoot = shaft.position.clone().addScaledVector(shaftDirection, shaft.position.y);
  const shaftLength = shaft.position.y - floor.heightAt(shaftFoot.x, shaftFoot.z) + 0.3;
  scene.add(createLightShaft(time, { top: shaft.position, direction: shaftDirection, length: shaftLength }));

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

  const heroSpawn = anchor(grotto, 'HeroSpawn');
  const heroFile = file(HERO_URL);
  const enemyFiles: Record<EnemyKind, GLTF> = { crab: file(CRAB_URL), thug: file(THUG_URL) };
  // Before the figures are cloned, so that all copies share the converted materials.
  for (const gltf of [heroFile, enemyFiles.crab, enemyFiles.thug]) {
    replaceMaterials(gltf.scene, (m) => {
      if (m.name === 'CrabGlow') m.emissiveIntensity = CRAB_GLOW_INTENSITY;
      if (m.name === 'ShieldWood') m.side = DoubleSide; // the shield is a single sheet
      if (m.metalness > 0) {
        m.envMap = environment;
        m.envMapIntensity = METAL_ENV_INTENSITY;
      }
      return ambientMaterial(renderer, m, FIGURE_AMBIENT);
    });
  }
  const hero = spawnFigure(heroFile, staging?.hero?.clip ?? 'idle', 0);
  if (staging?.hero) {
    const h = staging.hero;
    heroSpawn.position.set(h.x, floor.heightAt(h.x, h.z), h.z);
    heroSpawn.quaternion.setFromAxisAngle(new Vector3(0, 1, 0), (h.yawDeg * Math.PI) / 180);
    hero.frozenAt = h.clipTime;
  }
  place(hero, heroSpawn.position, heroSpawn.quaternion, 'hero');

  for (const { spawn, kind } of ENEMIES) {
    const at = anchor(grotto, `EnemySpawn_${spawn}`);
    place(spawnFigure(enemyFiles[kind], 'idle', random() * 2), at.position, at.quaternion, kind);
  }
  scene.add(createBlobShadows(blobs));

  // ---- real-time lights: the fireball and the emitters nearest to the hero
  const fireball = createFireball(time, staging?.fireball ?? FIREBALL_LOOP);
  scene.add(fireball.mesh, fireball.light);

  const torchLights = torches
    .map((position, i) => ({ position: position.clone().add(new Vector3(0, 0.25, 0)), seed: i + 1 }))
    .sort((a, b) => a.position.distanceToSquared(heroSpawn.position) - b.position.distanceToSquared(heroSpawn.position))
    .slice(0, TORCH_LIGHT_SLOTS)
    .map(({ position, seed }) => {
      const light = new PointLight(TORCH_GLOW, TORCH_INTENSITY, TORCH_RANGE, 2);
      light.position.copy(position);
      scene.add(light);
      return { light, seed };
    });

  // ---- camera
  const camera = new PerspectiveCamera(CAMERA_FOV, 2, 0.1, 90);
  const heroFacing = new Vector3(0, 0, 1).applyQuaternion(heroSpawn.quaternion);
  const heroYaw = Math.atan2(-heroFacing.x, -heroFacing.z); // camera yaw that looks along the hero's facing
  const lookAt = new Vector3();
  const aim = (pose: { position: Vec3; lookAt: Vec3 }): void => {
    camera.position.set(pose.position.x, pose.position.y, pose.position.z);
    camera.lookAt(lookAt.set(pose.lookAt.x, pose.lookAt.y, pose.lookAt.z));
  };
  if (staging?.closeUp) {
    const { yawDeg, distance, height } = staging.closeUp;
    aim(cameraPose(heroSpawn.position, (yawDeg * Math.PI) / 180, { distance, height, pitch: 0 }));
  } else if (o.shot !== null && staging) {
    const view = anchor(grotto, `CameraShot_${staging.view ?? o.shot}`);
    camera.position.copy(view.position);
    camera.quaternion.copy(view.quaternion);
    const off = staging.cameraOffset;
    if (off) camera.position.add(new Vector3(off.x, off.y, off.z).applyQuaternion(view.quaternion));
  }

  return {
    scene,
    camera,
    freezeAt: staging ? SHOT_FREEZE_SECONDS : null,
    update(t: number): void {
      time.value = t;
      for (const figure of figures) figure.mixer.setTime(figure.frozenAt ?? t + figure.offset);
      for (const { light, seed } of torchLights) light.intensity = TORCH_INTENSITY * flicker(t, seed);
      fireball.update(t);
      if (!staging) {
        // Slow tracking shot: the camera sways around its place behind the hero.
        aim(cameraPose(heroSpawn.position, heroYaw + 0.5 * Math.sin(t * 0.11)));
      }
    },
    resize(aspect: number): void {
      camera.aspect = aspect;
      camera.updateProjectionMatrix();
    },
  };
}
