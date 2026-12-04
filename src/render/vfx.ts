import {
  AdditiveBlending,
  InstancedBufferAttribute,
  InstancedMesh,
  Matrix4,
  Mesh,
  PlaneGeometry,
  PointLight,
  Quaternion,
  Vector3,
} from 'three';
import { MeshBasicNodeMaterial, SpriteNodeMaterial, type UniformNode } from 'three/webgpu';
import {
  float,
  hash,
  instanceIndex,
  instancedBufferAttribute,
  mix,
  mx_noise_float,
  positionGeometry,
  smoothstep,
  uniform,
  uv,
  vec2,
  vec3,
} from 'three/tsl';
import type { Vec3 } from './thirdPersonCamera';

export const TORCH_GLOW = '#F0A24A';

/** A quad drawn `count` times in one draw call; the material tells the copies apart by `instanceIndex`. */
export function instancedQuad(material: SpriteNodeMaterial, count: number, name: string): Mesh {
  const mesh = new Mesh(new PlaneGeometry(1, 1), material);
  mesh.name = name;
  (mesh as Mesh & { count: number }).count = count;
  mesh.frustumCulled = false; // the copies are placed in the shader, the mesh's own bounds mean nothing
  return mesh;
}

/** Smooth pseudo-random flicker in about 0.7..1.15, different for every `seed`. Pure in `time`. */
export function flicker(time: number, seed: number): number {
  const a = Math.sin(time * 11.3 + seed * 5.1);
  const b = Math.sin(time * 23.7 + seed * 11.9);
  const c = Math.sin(time * 4.1 + seed * 2.3);
  return 0.93 + 0.1 * a * b + 0.12 * c * Math.abs(c);
}

/**
 * Torch flames: one camera-facing quad per torch with a procedural, upward-licking flame.
 * `positions` are the flame bases in world space.
 */
export function createFlames(time: UniformNode<'float', number>, positions: Vector3[]): Mesh {
  const WIDTH = 0.42, HEIGHT = 0.78;
  const base = instancedBufferAttribute<'vec3'>(
    new InstancedBufferAttribute(new Float32Array(positions.flatMap((p) => [p.x, p.y, p.z])), 3),
    'vec3',
  );
  const seed = float(instanceIndex).mul(17.3);

  const x = uv().x.sub(0.5).mul(2); // -1..1 across
  const y = uv().y; // 0 at the wick, 1 at the tip
  const rise = time.mul(1.9);
  const lick = mx_noise_float(vec3(x.mul(1.6), y.mul(2.4).sub(rise), seed.add(time.mul(0.6))));
  const detail = mx_noise_float(vec3(x.mul(4.2), y.mul(5.5).sub(rise.mul(1.7)), seed.add(3.3)));
  const centre = lick.mul(0.3).mul(y); // the tip wanders, the base stays on the wick
  const halfWidth = float(1).sub(y).pow(0.75).mul(0.62).mul(smoothstep(0.0, 0.14, y).mul(0.55).add(0.45));
  const body = smoothstep(halfWidth.mul(0.25), halfWidth, x.sub(centre).abs().add(detail.mul(0.12).mul(y))).oneMinus();
  const heat = body.mul(float(1).sub(y.mul(0.75))).mul(detail.mul(0.25).add(0.9)).clamp(0, 1);

  const ember = vec3(1.0, 0.2, 0.02);
  const core = vec3(1.0, 0.78, 0.36);
  const material = new SpriteNodeMaterial();
  material.positionNode = base.add(vec3(0, HEIGHT * 0.5 - 0.06, 0));
  material.scaleNode = vec2(WIDTH, HEIGHT);
  material.colorNode = mix(ember, core, heat.pow(1.5)).mul(heat).mul(4.2);
  material.blending = AdditiveBlending;
  material.depthWrite = false;
  material.fog = false;
  const mesh = instancedQuad(material, positions.length, 'TorchFlames');
  mesh.renderOrder = 7;
  return mesh;
}

/** Closed flight path of the fireball: an ellipse around `centre` with a gentle vertical bob. */
export interface FireballPath {
  centre: Vec3;
  /** Half axis reached at phase 0. */
  axisA: Vec3;
  /** Half axis reached a quarter turn later. */
  axisB: Vec3;
  /** Seconds per lap. */
  period: number;
  /** Lap fraction added to the time, 0..1 (sets where the ball is when a shot freezes). */
  phase: number;
  /** Height of the bob in metres. */
  bob: number;
}

export function fireballPosition(path: FireballPath, time: number, out = new Vector3()): Vector3 {
  const s = (time / path.period + path.phase) * Math.PI * 2;
  const c = Math.cos(s), n = Math.sin(s);
  return out.set(
    path.centre.x + path.axisA.x * c + path.axisB.x * n,
    path.centre.y + path.axisA.y * c + path.axisB.y * n + Math.sin(s * 3) * path.bob,
    path.centre.z + path.axisA.z * c + path.axisB.z * n,
  );
}

export interface Fireball {
  /** Core, halo and trail sprites (one draw call). */
  mesh: Mesh;
  light: PointLight;
  /** Moves the light; the sprites follow the same path in the shader. */
  update(time: number): void;
}

const TRAIL_COUNT = 56;
const TRAIL_SECONDS = 0.75;
const FIREBALL_LIGHT_INTENSITY = 14;

/**
 * Fireball spell flying its loop: a white-hot core with a halo, a trail of cooling embers that
 * widens behind it, and a warm point light. Sprite 0 is the halo, 1 the core, the rest the trail.
 */
export function createFireball(time: UniformNode<'float', number>, path: FireballPath): Fireball {
  const centre = uniform(new Vector3(path.centre.x, path.centre.y, path.centre.z));
  const axisA = uniform(new Vector3(path.axisA.x, path.axisA.y, path.axisA.z));
  const axisB = uniform(new Vector3(path.axisB.x, path.axisB.y, path.axisB.z));

  const id = float(instanceIndex);
  const isHead = id.lessThan(1.5);
  const isHalo = id.lessThan(0.5);
  const rank = id.sub(2).div(TRAIL_COUNT - 2).clamp(0, 1); // 0 just behind the ball .. 1 oldest
  const age = isHead.select(float(0), rank.add(hash(id.add(2.2)).mul(0.03)).mul(TRAIL_SECONDS));
  const s = time.sub(age).div(path.period).add(path.phase).mul(Math.PI * 2);
  const onPath = centre
    .add(axisA.mul(s.cos()))
    .add(axisB.mul(s.sin()))
    .add(vec3(0, s.mul(3).sin().mul(path.bob), 0));
  const scatter = vec3(hash(id.add(4.4)).sub(0.5), hash(id.add(6.6)).sub(0.2), hash(id.add(8.8)).sub(0.5));
  const wobble = time.mul(9).add(id.mul(2.7)).sin().mul(0.02);

  const cool = float(1).sub(rank);
  const trailSize = cool.pow(1.4).mul(0.26).add(0.05).mul(hash(id.add(12.1)).mul(0.6).add(0.7));
  const pulse = time.mul(21).sin().mul(0.06).add(1);

  const r = uv().sub(0.5).length().mul(2); // 0 centre .. 1 edge
  const soft = r.clamp(0, 1).oneMinus();
  const white = vec3(1.0, 0.9, 0.62);
  const orange = vec3(1.0, 0.42, 0.08);
  const red = vec3(0.75, 0.1, 0.02);
  const trailColor = mix(red, orange, cool.pow(1.5)).mul(soft.pow(1.6)).mul(cool.pow(1.2).mul(2.6).add(0.15));
  const coreColor = mix(orange, white, soft.pow(2.5)).mul(soft.pow(2)).mul(4.0);
  const haloColor = orange.mul(soft.pow(3)).mul(0.3);

  const material = new SpriteNodeMaterial();
  material.positionNode = onPath.add(scatter.mul(rank.mul(0.55).add(wobble)));
  material.scaleNode = isHalo.select(float(1.3), isHead.select(float(0.55).mul(pulse), trailSize));
  material.colorNode = isHalo.select(haloColor, isHead.select(coreColor, trailColor));
  material.blending = AdditiveBlending;
  material.depthWrite = false;
  material.fog = false;
  const mesh = instancedQuad(material, TRAIL_COUNT, 'Fireball');
  mesh.renderOrder = 8;

  const light = new PointLight(0xff8a3c, 0, 7, 2);
  light.name = 'FireballLight';
  return {
    mesh,
    light,
    update(t: number): void {
      fireballPosition(path, t, light.position);
      light.intensity = FIREBALL_LIGHT_INTENSITY * flicker(t, 40);
    },
  };
}

/** Where a blob shadow lies: ground point, ground normal and radius in metres. */
export interface BlobSpot {
  position: Vec3;
  normal: Vec3;
  radius: number;
}

/** Contact shadows: one soft dark disc per figure, laid on the ground (one draw call for all). */
export function createBlobShadows(spots: BlobSpot[]): InstancedMesh {
  const r = positionGeometry.xz.length(); // the quad spans -1..1
  const material = new MeshBasicNodeMaterial();
  material.colorNode = vec3(0.0, 0.004, 0.012);
  material.opacityNode = smoothstep(0.0, 1.0, r).oneMinus().pow(1.3).mul(0.8);
  material.transparent = true;
  material.depthWrite = false;
  material.polygonOffset = true;
  material.polygonOffsetFactor = -2;
  material.polygonOffsetUnits = -4;

  const quad = new PlaneGeometry(2, 2).rotateX(-Math.PI / 2); // lies in x/z, faces +y
  const mesh = new InstancedMesh(quad, material, spots.length);
  mesh.name = 'BlobShadows';
  spots.forEach((spot, i) => setBlobSpot(mesh, i, spot));
  mesh.computeBoundingSphere();
  mesh.renderOrder = 1;
  return mesh;
}

const UP = new Vector3(0, 1, 0);
const blobMatrix = new Matrix4(), blobQuaternion = new Quaternion();
const blobNormal = new Vector3(), blobPosition = new Vector3(), blobScale = new Vector3();

/**
 * Moves blob `i` to `spot` (radius 0 hides it). For blobs that move every frame, also switch the
 * mesh's frustum culling off: its bounds are only computed once.
 */
export function setBlobSpot(mesh: InstancedMesh, i: number, spot: BlobSpot): void {
  blobNormal.set(spot.normal.x, spot.normal.y, spot.normal.z);
  blobQuaternion.setFromUnitVectors(UP, blobNormal);
  blobPosition.set(spot.position.x, spot.position.y, spot.position.z).addScaledVector(blobNormal, 0.03);
  blobMatrix.compose(blobPosition, blobQuaternion, blobScale.set(spot.radius, 1, spot.radius));
  mesh.setMatrixAt(i, blobMatrix);
  mesh.instanceMatrix.needsUpdate = true;
}
