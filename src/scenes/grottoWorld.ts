import {
  AdditiveBlending,
  BackSide,
  Color,
  DoubleSide,
  Group,
  Mesh,
  PointLight,
  Quaternion,
  Scene,
  SphereGeometry,
  Vector3,
  type Material,
  type MeshStandardMaterial,
  type Object3D,
  type Texture,
  type RenderTarget,
} from 'three';
import { MeshBasicNodeMaterial, PMREMGenerator, type WebGPURenderer } from 'three/webgpu';
import { normalLocal, smoothstep, uniform, vec3 } from 'three/tsl';
import type { GLTF } from 'three/addons/loaders/GLTFLoader.js';
import { createLightShaft } from '../render/lightShaft';
import type { Vec3 } from '../render/thirdPersonCamera';
import { createFlames, flicker, TORCH_GLOW } from '../render/vfx';
import { createWaterMaterial } from '../render/water';
import { ambientMaterial, bakedMaterial, LightProbe, vertexLitMaterial } from './bakedLight';
import { HeightField } from './heightField';
import { disposeTree } from './scene';

// ---------------------------------------------------------------- look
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
/** Real-time torch lights; they sit at the torches nearest to the hero. */
const TORCH_LIGHT_SLOTS = 3;
/** Self-lit props (map 1's crystals and altar, materials `Glow*`): their colour texture is their emission. */
const GLOW_INTENSITY = 1.15;
/** The arena's rune circle (`RuneGlow`, drawn additive) pulses slowly between these levels. */
const RUNE_GLOW = { base: 0.55, pulse: 0.2, rate: 1.3 };

// ---------------------------------------------------------------- helpers
/** Swaps every material under `root` for what `replace` returns (asked once per material). */
export function replaceMaterials(root: Object3D, replace: (material: MeshStandardMaterial) => Material): void {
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
function createEnvironment(renderer: WebGPURenderer): RenderTarget {
  const dir = normalLocal.normalize();
  const base = vec3(0.012, 0.022, 0.042);
  const pools = vec3(0.02, 0.2, 0.17).mul(smoothstep(-0.7, 0.25, dir.y).oneMinus());
  const sky = vec3(0.3, 0.42, 0.55).mul(smoothstep(0.7, 1.0, dir.y));
  const torches = vec3(0.5, 0.24, 0.07).mul(smoothstep(0.55, 1.0, dir.dot(vec3(0.5, 0.25, 0.83).normalize())));
  const material = new MeshBasicNodeMaterial();
  material.colorNode = base.add(pools).add(sky).add(torches);
  material.side = BackSide;
  const scene = new Scene();
  const sphere = new Mesh(new SphereGeometry(10, 32, 16), material);
  scene.add(sphere);
  const generator = new PMREMGenerator(renderer);
  const target = generator.fromScene(scene, 0.04);
  generator.dispose();
  sphere.geometry.dispose();
  material.dispose();
  return target;
}

// ---------------------------------------------------------------- one-time preparation
/** The loaded files after their one-time material changes; shared by every scene built from them. */
export interface PreparedAssets {
  /** The cave. Its `Water` material is left as in the file: each world animates its own. */
  grotto: GLTF;
  /** Every other file (hero, enemies) by url, with figure materials. */
  figures: Map<string, GLTF>;
  /** The shared baked light map of the static meshes, if the grotto has one. */
  lightMap: Texture | null;
  /** Frees the geometries, materials, textures and the environment map of the files. */
  dispose(): void;
}

const preparedMaps = new WeakSet<Map<string, GLTF>>();

/**
 * Applies every material change the look needs, once: baked light on the cave, the sand tint and
 * emissive levels, ambient light and the environment map on the figures. The changes go into the
 * loaded files themselves, which is why a map can be prepared only once.
 * `grottoUrl` names the cave among the files; the others are figures.
 */
export function prepareAssets(assets: Map<string, GLTF>, renderer: WebGPURenderer, grottoUrl: string): PreparedAssets {
  if (preparedMaps.has(assets)) throw new Error('Assets already prepared');
  const grotto = assets.get(grottoUrl);
  if (!grotto) throw new Error(`Asset not loaded: ${grottoUrl}`);
  preparedMaps.add(assets);

  let lightMap: Texture | null = null;
  replaceMaterials(grotto.scene, (m) => {
    if (m.name === 'Water') return m;
    if (m.name.startsWith('Glow')) {
      m.emissiveIntensity = GLOW_INTENSITY;
      return m; // not in the bake: lit by itself and the real-time lights
    }
    if (m.name === 'RuneGlow') {
      m.transparent = true;
      m.blending = AdditiveBlending;
      m.depthWrite = false;
      m.polygonOffset = true; // lies flat on the arena floor
      m.polygonOffsetFactor = -2;
      return m;
    }
    if (m.name.startsWith('Prop_')) return vertexLitMaterial(renderer, m); // map 1: light baked per vertex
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
    const anisotropy = Math.min(8, renderer.getMaxAnisotropy());
    for (const map of [m.map, m.normalMap, m.roughnessMap]) if (map) map.anisotropy = anisotropy;
    return bakedMaterial(renderer, m);
  });

  let environment: RenderTarget | null = null;
  const figures = new Map<string, GLTF>();
  for (const [url, gltf] of assets) {
    if (url === grottoUrl) continue;
    figures.set(url, gltf);
    // Before the figures are cloned, so that all copies share the converted materials.
    replaceMaterials(gltf.scene, (m) => {
      if (m.name === 'CrabGlow') m.emissiveIntensity = CRAB_GLOW_INTENSITY;
      if (m.name === 'ShieldWood') m.side = DoubleSide; // the shield is a single sheet
      if (m.metalness > 0) {
        environment ??= createEnvironment(renderer);
        m.envMap = environment.texture;
        m.envMapIntensity = METAL_ENV_INTENSITY;
      }
      return ambientMaterial(renderer, m, FIGURE_AMBIENT);
    });
  }

  return {
    grotto,
    figures,
    lightMap,
    dispose(): void {
      disposeTree(grotto.scene);
      for (const gltf of figures.values()) disposeTree(gltf.scene);
      (lightMap as Texture | null)?.dispose();
      (environment as RenderTarget | null)?.dispose();
    },
  };
}

// ---------------------------------------------------------------- world
export interface Anchors {
  /** Where the hero starts; `yaw` in radians, 0 = facing +z, pi/2 = facing +x. */
  heroSpawn: { pos: Vec3; yaw: number };
  /** `EnemySpawn_*` in the order of their numbers. */
  enemySpawns: Vec3[];
  /** Facing of each enemy spawn (same convention as `heroSpawn.yaw`). */
  enemyYaws: number[];
  /** `CameraShot_*` in the order of their numbers; `quat` is x, y, z, w. */
  cameraShots: { pos: Vec3; quat: [number, number, number, number] }[];
}

export interface GrottoWorld {
  /** The cave with its water, flames, light shaft and torch lights. */
  root: Group;
  floor: HeightField;
  anchors: Anchors;
  /** Flame bases of the torches. */
  torches: Vector3[];
  /** Baked light of the floor, for tinting figures; null if the cave has no light map. */
  probe: LightProbe | null;
  /** Animates water, flames and shaft for `time` and moves the torch lights to the torches nearest to `heroPos`. */
  update(time: number, heroPos: Vector3): void;
  /** Frees what the world made (water, flames, shaft); the prepared files stay valid for another world. */
  dispose(): void;
}

function anchorNode(root: Object3D, name: string): { position: Vector3; quaternion: Quaternion } {
  const node = root.getObjectByName(name);
  if (!node) throw new Error(`Grotto has no node "${name}"`);
  return { position: node.getWorldPosition(new Vector3()), quaternion: node.getWorldQuaternion(new Quaternion()) };
}

/** Numbered nodes `prefix_N` in the order of N. */
function numbered(root: Object3D, prefix: string): Array<{ position: Vector3; quaternion: Quaternion }> {
  const pattern = new RegExp(`^${prefix}_(\\d+)$`);
  const found: Array<{ n: number; name: string }> = [];
  root.traverse((node) => {
    const m = pattern.exec(node.name);
    if (m) found.push({ n: Number(m[1]), name: node.name });
  });
  return found.sort((a, b) => a.n - b.n).map(({ name }) => anchorNode(root, name));
}

const yawOf = (q: Quaternion): number => {
  const facing = new Vector3(0, 0, 1).applyQuaternion(q);
  return Math.atan2(facing.x, facing.z);
};
const vec = (v: Vector3): Vec3 => ({ x: v.x, y: v.y, z: v.z });

/** Puts the prepared cave in a group with its water, torch flames, light shaft and torch lights. */
export function createGrottoWorld(renderer: WebGPURenderer, prepared: PreparedAssets): GrottoWorld {
  void renderer; // the world needs nothing from the renderer yet; part of the signature for scenes that will
  const time = uniform(0);
  const grotto = prepared.grotto.scene;
  const root = new Group();
  root.name = 'GrottoWorld';
  root.add(grotto);
  grotto.updateMatrixWorld(true);

  const floorMeshes: Mesh[] = [];
  grotto.getObjectByName('Floor')?.traverse((node) => {
    if ((node as Mesh).isMesh) floorMeshes.push(node as Mesh);
  });
  const floor = HeightField.fromPositions(floorMeshes.flatMap((mesh) => [...worldPositions(mesh)]), 0.5);
  const water = createWaterMaterial(time, floor);
  const waterMeshes: Array<{ mesh: Mesh; original: Material }> = [];
  grotto.traverse((node) => {
    const mesh = node as Mesh;
    if (mesh.isMesh && (mesh.material as Material).name === 'Water') {
      waterMeshes.push({ mesh, original: mesh.material as Material });
      mesh.material = water;
      mesh.renderOrder = 3;
    }
  });
  const probe = prepared.lightMap ? LightProbe.fromLightMap(prepared.lightMap, floorMeshes) : null;
  const staticFlames = grotto.getObjectByName('Flames');
  const staticFlamesWereVisible = staticFlames?.visible ?? true;
  if (staticFlames) staticFlames.visible = false; // replaced by animated sprites

  // Torch_N: warm lights (flame + real-time light slot); Flame_N: flames without a light (map 1's campfire).
  const torches = numbered(grotto, 'Torch').map((t) => t.position);
  const flames = createFlames(time, [...torches, ...numbered(grotto, 'Flame').map((f) => f.position)]);
  root.add(flames);

  // `LightShaft` (grotto) or `LightShaft_N` (map 1): a beam from the node along its -Z down to the floor.
  const shaftNodes = grotto.getObjectByName('LightShaft') ? [anchorNode(grotto, 'LightShaft')] : numbered(grotto, 'LightShaft');
  const shafts = shaftNodes.map((shaft) => {
    const direction = new Vector3(0, 0, -1).applyQuaternion(shaft.quaternion);
    const drop = shaft.position.y / Math.max(0.2, -direction.y);
    const foot = shaft.position.clone().addScaledVector(direction, drop);
    const length = (shaft.position.y - floor.heightAt(foot.x, foot.z)) / Math.max(0.2, -direction.y) + 0.3;
    const fx = createLightShaft(time, { top: shaft.position, direction, length });
    root.add(fx);
    return fx;
  });
  const runes: MeshStandardMaterial[] = [];
  grotto.traverse((node) => {
    const mesh = node as Mesh;
    if (mesh.isMesh && (mesh.material as Material).name === 'RuneGlow') runes.push(mesh.material as MeshStandardMaterial);
  });

  const spawn = anchorNode(grotto, 'HeroSpawn');
  const enemies = numbered(grotto, 'EnemySpawn');
  const anchors: Anchors = {
    heroSpawn: { pos: vec(spawn.position), yaw: yawOf(spawn.quaternion) },
    enemySpawns: enemies.map((e) => vec(e.position)),
    enemyYaws: enemies.map((e) => yawOf(e.quaternion)),
    cameraShots: numbered(grotto, 'CameraShot').map((c) => ({
      pos: vec(c.position),
      quat: [c.quaternion.x, c.quaternion.y, c.quaternion.z, c.quaternion.w],
    })),
  };

  // Torch lights: a few real-time lights that move to the torches nearest to the hero.
  const slots = Math.min(TORCH_LIGHT_SLOTS, torches.length);
  const lights = Array.from({ length: slots }, () => {
    const light = new PointLight(TORCH_GLOW, TORCH_INTENSITY, TORCH_RANGE, 2);
    root.add(light);
    return light;
  });
  const order = torches.map((_, i) => i);
  const distance = new Float32Array(torches.length);

  return {
    root,
    floor,
    anchors,
    torches,
    probe,
    update(t: number, heroPos: Vector3): void {
      time.value = t;
      for (const rune of runes) rune.emissiveIntensity = RUNE_GLOW.base + RUNE_GLOW.pulse * Math.sin(t * RUNE_GLOW.rate);
      for (let i = 0; i < torches.length; i++) distance[i] = torches[i].distanceToSquared(heroPos);
      order.sort((a, b) => distance[a] - distance[b]);
      for (let s = 0; s < slots; s++) {
        const i = order[s];
        const light = lights[s];
        light.position.copy(torches[i]).y += 0.25;
        light.intensity = TORCH_INTENSITY * flicker(t, i + 1);
      }
    },
    dispose(): void {
      root.removeFromParent();
      root.remove(grotto);
      for (const { mesh, original } of waterMeshes) {
        mesh.material = original;
        mesh.renderOrder = 0;
      }
      if (staticFlames) staticFlames.visible = staticFlamesWereVisible;
      water.dispose();
      disposeTree(flames);
      for (const fx of shafts) disposeTree(fx);
    },
  };
}
