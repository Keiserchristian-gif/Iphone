import {
  AdditiveBlending,
  BufferAttribute,
  BufferGeometry,
  Color,
  DoubleSide,
  DynamicDrawUsage,
  Group,
  InstancedBufferAttribute,
  Mesh,
  PointLight,
  Shape,
  ShapeGeometry,
  Vector3,
} from 'three';
import { MeshBasicNodeMaterial, SpriteNodeMaterial } from 'three/webgpu';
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
import { instancedQuad } from '../render/vfx';
import type { HeightField } from '../scenes/heightField';
import { disposeTree } from '../scenes/scene';

/** The Dämonenjägerin's neon green (glaive blades, sparks, slashes, aura). */
export const NEON = new Color('#5cff8c');
/** Linear RGB of NEON, scaled past the bloom threshold where it should glow. */
const neon = (gain: number) => vec3(NEON.r * gain, NEON.g * gain, NEON.b * gain);

// ---------------------------------------------------------------- sizes and times
/** Hit sparks: bursts of SPARKS_PER_BURST sprites from one pool, the oldest burst reused first. */
const SPARK_BURSTS = 10;
const SPARKS_PER_BURST = 12;
const SPARK_LIFE = 0.36;
/** Slash arcs: one per swing, a few at once (cadence 0.27 s, an arc lives SLASH_LIFE). */
const SLASHES = 3;
const SLASH_LIFE = 0.24;
/** The arc band runs from SLASH_INNER to `reach` (m), SLASH_HEIGHT above the hero's feet. */
const SLASH_INNER = 0.45;
const SLASH_HEIGHT = 0.95;
/** Enemy telegraph cones (one per enemy that winds up; there are 9 enemies). */
const TELEGRAPHS = 10;
/** A cone is re-draped once its enemy has moved this far during the wind-up (m). */
const TELEGRAPH_REDRAPE = 0.08;
/** Thrown glaive: radius (m), height above the floor, spin (rad/s), trail. */
const GLAIVE_RADIUS = 0.42;
const GLAIVE_HEIGHT = 1.1;
const GLAIVE_SPIN = 26;
const GLAIVE_TRAIL = 14;
const GLAIVE_TRAIL_LENGTH = 2.2;
/** Klingenwirbel: blades whirl at this radius band (m) around the hero. */
const WHIRL_RADIUS = 2.75;
/** Schattensprung: afterimages along the path, fading over DASH_FADE after the dash. */
const DASH_GHOSTS = 18;
const DASH_FADE = 0.35;
/** Dämonengestalt: flames round the hero, a glow on the floor; the slam's ring reaches SLAM_RADIUS. */
const AURA_FLAMES = 26;
const AURA_GLOW_RADIUS = 3.6;
const SLAM_RADIUS = 5.2;
const SLAM_SECONDS = 0.55;
/** The boss's Panzerstampfer: the same shockwave in the abyss's cyan, a little longer. */
const QUAKE_SECONDS = 0.7;
/** Linear RGB of the shockwaves (past the bloom threshold). */
const SLAM_COLOR = new Vector3(NEON.r * 2.4, NEON.g * 2.4, NEON.b * 2.4);
const QUAKE_COLOR = new Vector3(0.35, 2.6, 2.3);
const POTION_SECONDS = 1.5;
const POTION_SPARKS = 30;
const VFX_LIGHT_RANGE = 8;

export type SparkKind = 'hit' | 'crit' | 'taken';

// ---------------------------------------------------------------- geometry
/** A flat disc of `rings` x `segments` quads in the unit circle (x/z), uv = the unit coordinates (-1..1). */
function unitDisc(rings: number, segments: number): BufferGeometry {
  const count = 1 + rings * segments;
  const position = new Float32Array(count * 3);
  const uvs = new Float32Array(count * 2);
  for (let r = 1; r <= rings; r++) {
    for (let s = 0; s < segments; s++) {
      const i = 1 + (r - 1) * segments + s;
      const a = (s / segments) * Math.PI * 2;
      const x = Math.cos(a) * (r / rings), z = Math.sin(a) * (r / rings);
      position[i * 3] = x;
      position[i * 3 + 2] = z;
      uvs[i * 2] = x;
      uvs[i * 2 + 1] = z;
    }
  }
  const index: number[] = [];
  for (let s = 0; s < segments; s++) index.push(0, 1 + ((s + 1) % segments), 1 + s); // faces +y
  for (let r = 1; r < rings; r++) {
    for (let s = 0; s < segments; s++) {
      const a = 1 + (r - 1) * segments + s, b = 1 + (r - 1) * segments + ((s + 1) % segments);
      const c = a + segments, d = b + segments;
      index.push(a, b, d, a, d, c);
    }
  }
  const g = new BufferGeometry();
  g.setAttribute('position', new BufferAttribute(position, 3));
  g.setAttribute('uv', new BufferAttribute(uvs, 2));
  g.setIndex(index);
  g.userData.unit = uvs.slice(); // the unit x/z of every vertex, for `drape`
  return g;
}

/**
 * A flat ring sector around local +z (facing yaw 0), from radius `inner` to 1 (unit), `arc` rad wide, facing
 * +y. uv.x runs -1..1 across the arc (from local -x to +x), uv.y 0..1 from the inner to the outer edge.
 */
export function sectorGeometry(arc: number, inner: number, rings: number, segments: number): BufferGeometry {
  const count = (rings + 1) * (segments + 1);
  const position = new Float32Array(count * 3);
  const uvs = new Float32Array(count * 2);
  const unit = new Float32Array(count * 2);
  for (let r = 0; r <= rings; r++) {
    const radius = inner + ((1 - inner) * r) / rings;
    for (let s = 0; s <= segments; s++) {
      const i = r * (segments + 1) + s;
      const u = (s / segments) * 2 - 1;
      const a = (u * arc) / 2;
      const x = Math.sin(a) * radius, z = Math.cos(a) * radius;
      position[i * 3] = x;
      position[i * 3 + 2] = z;
      uvs[i * 2] = u;
      uvs[i * 2 + 1] = r / rings;
      unit[i * 2] = x;
      unit[i * 2 + 1] = z;
    }
  }
  const index: number[] = [];
  for (let r = 0; r < rings; r++) {
    for (let s = 0; s < segments; s++) {
      const a = r * (segments + 1) + s, b = a + 1, c = a + segments + 1, d = c + 1;
      index.push(a, c, b, b, c, d); // faces +y
    }
  }
  const g = new BufferGeometry();
  g.setAttribute('position', new BufferAttribute(position, 3));
  g.setAttribute('uv', new BufferAttribute(uvs, 2));
  g.setIndex(index);
  g.userData.unit = unit;
  return g;
}

/**
 * A flat strip along local +z from 0 to 1 and from -1 to 1 across (x), facing +y, with the sector's uv layout:
 * uv.x -1..1 across, uv.y 0..1 along. `drape` scales it to its length and half width.
 */
export function stripGeometry(rings: number, segments: number): BufferGeometry {
  const count = (rings + 1) * (segments + 1);
  const position = new Float32Array(count * 3);
  const uvs = new Float32Array(count * 2);
  const unit = new Float32Array(count * 2);
  for (let r = 0; r <= rings; r++) {
    for (let s = 0; s <= segments; s++) {
      const i = r * (segments + 1) + s;
      const u = (s / segments) * 2 - 1, v = r / rings;
      position[i * 3] = u;
      position[i * 3 + 2] = v;
      uvs[i * 2] = u;
      uvs[i * 2 + 1] = v;
      unit[i * 2] = u;
      unit[i * 2 + 1] = v;
    }
  }
  const index: number[] = [];
  for (let r = 0; r < rings; r++) {
    for (let s = 0; s < segments; s++) {
      const a = r * (segments + 1) + s, b = a + 1, c = a + segments + 1, d = c + 1;
      index.push(a, c, b, b, c, d); // faces +y
    }
  }
  const g = new BufferGeometry();
  g.setAttribute('position', new BufferAttribute(position, 3));
  g.setAttribute('uv', new BufferAttribute(uvs, 2));
  g.setIndex(index);
  g.userData.unit = unit;
  return g;
}

/**
 * Lays a disc or sector mesh on the floor: centred at (x, z), turned by `yaw` (rotation about +y), scaled to
 * `radius` metres, every vertex at the floor's height plus `lift`. Nothing is allocated.
 */
function drape(mesh: Mesh, floor: HeightField, x: number, z: number, yaw: number, radius: number, lift: number, radiusX = radius): void {
  const y0 = floor.heightAt(x, z);
  mesh.position.set(x, y0, z);
  mesh.rotation.set(0, yaw, 0);
  const c = Math.cos(yaw), s = Math.sin(yaw);
  const position = mesh.geometry.getAttribute('position') as BufferAttribute;
  const unit = mesh.geometry.userData.unit as Float32Array;
  for (let i = 0; i < position.count; i++) {
    const ux = unit[i * 2] * radiusX, uz = unit[i * 2 + 1] * radius;
    // local (ux, uz) turned by yaw, as three's rotation.y does
    const wx = ux * c + uz * s, wz = -ux * s + uz * c;
    position.setXYZ(i, ux, floor.heightAt(x + wx, z + wz) - y0 + lift, uz);
  }
  position.needsUpdate = true;
  mesh.geometry.computeBoundingSphere();
}

/** A flat four-bladed glaive (hooked crescent blades round a hub) in x/z, facing +y, `radius` m. */
function glaiveGeometry(radius: number): BufferGeometry {
  const shapes: Shape[] = [];
  const steps = 10;
  for (let b = 0; b < 4; b++) {
    const a0 = (b / 4) * Math.PI * 2;
    const blade = new Shape();
    // outer edge from the hub to the tip, inner edge back: at every angle the outer edge lies further out
    for (let i = 0; i <= steps; i++) {
      const t = i / steps;
      const a = a0 + 1.1 * t, r = radius * (0.25 + 0.75 * t);
      if (i === 0) blade.moveTo(Math.cos(a) * r, Math.sin(a) * r);
      else blade.lineTo(Math.cos(a) * r, Math.sin(a) * r);
    }
    for (let i = steps; i >= 0; i--) {
      const t = i / steps;
      const a = a0 + 0.4 + 0.7 * t, r = radius * (0.25 + 0.6 * t);
      blade.lineTo(Math.cos(a) * r, Math.sin(a) * r);
    }
    shapes.push(blade);
  }
  const hub = new Shape();
  hub.absarc(0, 0, radius * 0.3, 0, Math.PI * 2, false);
  shapes.push(hub);
  const g = new ShapeGeometry(shapes, 6);
  g.rotateX(-Math.PI / 2);
  return g;
}

function additive<M extends MeshBasicNodeMaterial | SpriteNodeMaterial>(m: M): M {
  m.blending = AdditiveBlending;
  m.transparent = true;
  m.depthWrite = false;
  m.fog = false;
  return m;
}

export interface CombatVfx {
  root: Group;
  /** The one real-time light shared by all effects (intensity 0 while idle). */
  light: PointLight;
  /** A burst of sparks at (x, y, z) flying mostly along (dx, dz). */
  sparks(x: number, y: number, z: number, dx: number, dz: number, kind: SparkKind): void;
  /** A neon slash arc round (x, z) facing `yaw`, `reach` m out, `arc` rad wide; `combo` 0..2; it starts in `delay` s. */
  slash(x: number, z: number, yaw: number, reach: number, arc: number, combo: number, delay: number): void;
  /**
   * An enemy's red wind-up cone, call every frame: `progress` 0..1 fills it from the enemy outwards until
   * the blow, above 1 it flashes and fades; null hides it. An `arc` of a full turn draws a circle.
   */
  telegraph(id: number, x: number, z: number, yaw: number, reach: number, arc: number, progress: number | null): void;
  /** The same for a strip from (x, z) `length` m along `yaw`, `width` m wide (the boss's Abgrundwelle). */
  telegraphLine(id: number, x: number, z: number, yaw: number, length: number, width: number, progress: number | null): void;
  /** Starts a thrown glaive's flight from (x, z); its position comes from `glaiveAt`. */
  glaiveStart(id: number, x: number, z: number): void;
  glaiveAt(id: number, x: number, z: number): void;
  glaiveEnd(id: number): void;
  /** Klingenwirbel round the hero this frame: strength 0 hides it; `scale` widens it (Dämonengestalt). */
  whirl(strength: number, scale?: number): void;
  /** Schattensprung from (x, z); the ghosts trail the hero until `dashEnd`. */
  dashStart(x: number, z: number): void;
  dashEnd(): void;
  /** Dämonengestalt's aura this frame: 0 off, 1 full. */
  aura(strength: number): void;
  /** The demon leap lands at (x, z) now. */
  slam(x: number, z: number): void;
  /** The boss's Panzerstampfer lands at (x, z) now: a cyan shockwave `radius` m out. */
  quake(x: number, z: number, radius: number): void;
  /** Starts the green potion sparks around the hero. */
  potion(): void;
  /** Stops every running effect at once (restart, respawn). */
  reset(): void;
  /** Advances every effect to render time `now` (s); `hero` is the hero's feet. */
  update(now: number, hero: Vector3): void;
  /** Makes everything visible for one shader compile; returns the function that undoes it. */
  revealForPrewarm(): () => void;
  dispose(): void;
}

/**
 * The combat effects. Everything is built up front and driven by uniforms and a few instanced attributes:
 * nothing is allocated per hit. Sparks, slashes and cones come from fixed pools; the glaive, the whirl, the
 * dash ghosts, the aura, the slam ring and the potion sparks exist once each (their cooldowns are longer
 * than they last). One shared point light flashes for the brightest effect.
 */
export function createCombatVfx(floor: HeightField): CombatVfx {
  const root = new Group();
  root.name = 'CombatVfx';
  const time = uniform(0);

  // ---- hit sparks: per-instance origin + birth time and velocity + kind
  const sparkCount = SPARK_BURSTS * SPARKS_PER_BURST;
  const sparkA = new InstancedBufferAttribute(new Float32Array(sparkCount * 4).fill(-1e3), 4);
  const sparkB = new InstancedBufferAttribute(new Float32Array(sparkCount * 4), 4);
  sparkA.setUsage(DynamicDrawUsage);
  sparkB.setUsage(DynamicDrawUsage);
  const sparkMaterial = additive(new SpriteNodeMaterial());
  {
    const a = instancedBufferAttribute<'vec4'>(sparkA, 'vec4');
    const b = instancedBufferAttribute<'vec4'>(sparkB, 'vec4');
    const age = time.sub(a.w);
    const t = age.div(SPARK_LIFE).clamp(0, 1);
    const travel = t.oneMinus().pow(2).oneMinus().mul(SPARK_LIFE); // eases out
    sparkMaterial.positionNode = a.xyz.add(b.xyz.mul(travel)).add(vec3(0, age.mul(age).mul(-3.5), 0));
    const size = t.oneMinus().mul(0.11).add(0.03).mul(b.w.greaterThan(0.5).select(float(1.25), float(1)));
    sparkMaterial.scaleNode = vec2(size, size);
    const soft = uv().sub(0.5).length().mul(2).clamp(0, 1).oneMinus().pow(1.6);
    // kind: 0 green, 1 crit (green with a white-gold core), 2 red (the hero is hit)
    const colour = b.w.greaterThan(1.5).select(vec3(3.2, 0.35, 0.2), b.w.greaterThan(0.5).select(vec3(3.5, 3.0, 1.2), neon(3)));
    const alive = age.greaterThanEqual(0).and(age.lessThan(SPARK_LIFE)).select(float(1), float(0));
    sparkMaterial.colorNode = colour.mul(soft).mul(t.oneMinus().pow(0.7)).mul(alive);
  }
  const sparkMesh = instancedQuad(sparkMaterial, sparkCount, 'HitSparks');
  sparkMesh.renderOrder = 8;
  root.add(sparkMesh);
  let nextBurst = 0;
  let lastSparkAt = -1e3;

  // ---- slash arcs
  interface Slash { pivot: Group; mesh: Mesh; age: { value: number }; start: number; sweep: { value: number }; gain: { value: number } }
  const slashes: Slash[] = [];
  for (let i = 0; i < SLASHES; i++) {
    const age = uniform(1e3);
    const sweep = uniform(1); // +1: sweeps from -x to +x (right to left as seen from behind), -1 back
    const gain = uniform(1);
    const m = additive(new MeshBasicNodeMaterial());
    const p = age.div(SLASH_LIFE).clamp(0, 1);
    const across = uv().x.mul(sweep); // -1 where the blade starts .. 1 where it ends
    const head = p.mul(3.2).sub(1.1); // the blade's position along the arc
    const behind = head.sub(across);
    const trail = behind.greaterThanEqual(0).select(behind.mul(-2.6).exp(), float(0));
    const edge = uv().y.pow(2.2); // brightest at the outer edge, where the blade tip runs
    const fade = p.oneMinus().pow(1.3).mul(smoothstep(0, 0.03, age));
    const ends = smoothstep(1, 0.8, uv().x.abs());
    m.colorNode = mix(neon(2.4), vec3(2.6, 3, 2.6), edge.mul(trail).pow(3)).mul(trail).mul(edge).mul(fade).mul(ends).mul(gain);
    m.side = DoubleSide; // tilted, it may be seen from below
    const mesh = new Mesh(sectorGeometry(2.6, SLASH_INNER / 1.75, 4, 28), m);
    mesh.name = `Slash_${i}`;
    mesh.renderOrder = 8;
    mesh.frustumCulled = false;
    const pivot = new Group();
    pivot.add(mesh);
    pivot.visible = false;
    root.add(pivot);
    slashes.push({ pivot, mesh, age, start: -1e3, sweep, gain });
  }
  let nextSlash = 0;

  // ---- telegraph cones
  /** `shape`: the cone's arc (rad) as a key, or 'line'. */
  interface Telegraph {
    mesh: Mesh;
    progress: { value: number };
    edges: { value: number };
    owner: number | null;
    at: { x: number; z: number; yaw: number; reach: number; width: number; shape: number | 'line' };
  }
  const telegraphs: Telegraph[] = [];
  const coneGeometries = new Map<number, BufferGeometry>();
  for (let i = 0; i < TELEGRAPHS; i++) {
    const progress = uniform(0);
    const edges = uniform(1); // 0: no side edges (a full circle has a seam there)
    const m = new MeshBasicNodeMaterial();
    const r = uv().y; // 0 at the enemy, 1 at the reach
    const side = uv().x.abs();
    const fill = progress.clamp(0, 1);
    const outline = smoothstep(0.9, 0.98, r).max(smoothstep(0.93, 0.99, side).mul(edges)).mul(r.greaterThan(0.08).select(float(1), float(0)));
    const filled = r.lessThan(fill).select(float(1), float(0));
    const front = smoothstep(0.06, 0, fill.sub(r).abs());
    const release = smoothstep(1, 1.05, progress).mul(smoothstep(1.3, 1.08, progress)); // flash at the blow
    const base = float(0.24);
    const alpha = base.add(filled.mul(0.3)).add(outline.mul(0.7)).add(front.mul(0.35)).add(release.mul(0.5)).clamp(0, 0.95);
    m.colorNode = mix(vec3(1.0, 0.07, 0.03), vec3(1.8, 0.45, 0.25), front.add(release).clamp(0, 1));
    m.opacityNode = alpha.mul(smoothstep(0, 0.08, progress));
    m.transparent = true;
    m.depthWrite = false;
    m.fog = false;
    m.polygonOffset = true;
    m.polygonOffsetFactor = -2;
    m.polygonOffsetUnits = -4;
    const mesh = new Mesh(sectorGeometry(2.0, 0.08, 6, 24), m);
    mesh.name = `Telegraph_${i}`;
    mesh.renderOrder = 4;
    mesh.visible = false;
    root.add(mesh);
    telegraphs.push({ mesh, progress, edges, owner: null, at: { x: NaN, z: NaN, yaw: NaN, reach: NaN, width: NaN, shape: 2.0 } });
  }
  coneGeometries.set(2.0, telegraphs[0].mesh.geometry);
  const lineGeometry = stripGeometry(8, 6);
  const FULL_TURN = Math.PI * 2 - 1e-3;

  /** A telegraph of `id` from the pool, its geometry set for `shape` (a copy per mesh: draping writes positions). */
  const claimTelegraph = (id: number, shape: number | 'line'): Telegraph | null => {
    let t = telegraphs.find((c) => c.owner === id);
    if (!t) {
      t = telegraphs.find((c) => c.owner === null);
      if (!t) return null;
      t.owner = id;
      t.at.x = NaN;
    }
    usedTelegraphs.add(t);
    if (t.at.shape !== shape) {
      let g: BufferGeometry;
      if (shape === 'line') g = lineGeometry;
      else {
        g = coneGeometries.get(shape) ?? sectorGeometry(shape, 0.08, shape >= FULL_TURN ? 10 : 6, shape >= FULL_TURN ? 64 : 24);
        coneGeometries.set(shape, g);
      }
      t.mesh.geometry = g.clone();
      t.mesh.geometry.userData.unit = g.userData.unit;
      t.at.shape = shape;
      t.at.x = NaN;
      t.edges.value = shape === 'line' || shape < FULL_TURN ? 1 : 0;
    }
    return t;
  };
  const releaseTelegraph = (id: number): void => {
    const t = telegraphs.find((c) => c.owner === id);
    if (t) {
      t.owner = null;
      t.mesh.visible = false;
    }
  };
  const usedTelegraphs = new Set<Telegraph>();

  // ---- thrown glaive and its trail
  const glaiveMaterial = new MeshBasicNodeMaterial();
  {
    const r = positionGeometry.xz.length().div(GLAIVE_RADIUS);
    glaiveMaterial.colorNode = mix(vec3(2.4, 3.2, 2.6), neon(2.6), smoothstep(0.2, 0.55, r));
    glaiveMaterial.side = DoubleSide;
    glaiveMaterial.fog = false;
  }
  const glaive = new Mesh(glaiveGeometry(GLAIVE_RADIUS), glaiveMaterial);
  glaive.name = 'ThrownGlaive';
  glaive.renderOrder = 7;
  glaive.visible = false;
  root.add(glaive);
  const glaiveHead = uniform(new Vector3());
  const glaiveBack = uniform(new Vector3(0, 0, 1));
  const glaiveTrailMaterial = additive(new SpriteNodeMaterial());
  {
    const k = float(instanceIndex).div(GLAIVE_TRAIL - 1); // 0 head .. 1 tail
    glaiveTrailMaterial.positionNode = glaiveHead.add(glaiveBack.mul(k));
    const size = k.oneMinus().mul(0.7).add(0.15);
    glaiveTrailMaterial.scaleNode = vec2(size, size);
    const soft = uv().sub(0.5).length().mul(2).clamp(0, 1).oneMinus().pow(2);
    glaiveTrailMaterial.colorNode = neon(1.6).mul(soft).mul(k.oneMinus().pow(1.4)).mul(smoothstep(0.03, 0.2, k));
  }
  const glaiveTrail = instancedQuad(glaiveTrailMaterial, GLAIVE_TRAIL, 'GlaiveTrail');
  glaiveTrail.renderOrder = 7;
  glaiveTrail.visible = false;
  root.add(glaiveTrail);
  let glaiveId: number | null = null;
  const glaiveFrom = { x: 0, z: 0 };
  const glaivePos = new Vector3();
  let glaiveSpin = 0;

  // ---- Klingenwirbel: three blade streaks racing round the hero
  const whirlGain = uniform(0);
  const whirlMaterial = additive(new MeshBasicNodeMaterial());
  {
    const r = uv().length();
    const a = uv().y.atan(uv().x).div(Math.PI * 2);
    const f = a.mul(3).add(time.mul(3.4)).fract();
    const streak = f.pow(16).add(f.pow(60).mul(2)); // a bright leading edge with a short fading tail
    const band = smoothstep(0.45, 0.68, r).mul(smoothstep(1.0, 0.86, r));
    const glow = smoothstep(0.6, 0.85, r).mul(smoothstep(1.0, 0.85, r)).mul(0.05);
    whirlMaterial.colorNode = neon(2.2).mul(streak.mul(band).add(glow)).mul(whirlGain);
  }
  whirlMaterial.side = DoubleSide;
  const whirlMesh = new Mesh(unitDisc(6, 64), whirlMaterial);
  whirlMesh.name = 'Whirl';
  whirlMesh.scale.setScalar(WHIRL_RADIUS);
  whirlMesh.renderOrder = 8;
  whirlMesh.visible = false;
  whirlMesh.frustumCulled = false;
  root.add(whirlMesh);

  // ---- Schattensprung: afterimages along the path
  const dashFrom = uniform(new Vector3());
  const dashTo = uniform(new Vector3());
  const dashFade = uniform(0);
  const dashMaterial = additive(new SpriteNodeMaterial());
  {
    const id = float(instanceIndex);
    const k = id.div(DASH_GHOSTS - 1);
    const jitter = vec3(hash(id.add(1.7)).sub(0.5).mul(0.5), hash(id.add(4.1)).mul(1.4).add(0.25), hash(id.add(8.3)).sub(0.5).mul(0.5));
    dashMaterial.positionNode = mix(dashFrom, dashTo, k).add(jitter);
    const size = hash(id.add(2.2)).mul(0.35).add(0.35).mul(k.mul(0.5).add(0.5));
    dashMaterial.scaleNode = vec2(size, size);
    const soft = uv().sub(0.5).length().mul(2).clamp(0, 1).oneMinus().pow(2.2);
    dashMaterial.colorNode = mix(vec3(0.15, 0.5, 0.25), neon(1.1), k).mul(soft).mul(k.mul(0.7).add(0.3)).mul(dashFade);
  }
  const dashMesh = instancedQuad(dashMaterial, DASH_GHOSTS, 'DashGhosts');
  dashMesh.renderOrder = 7;
  dashMesh.visible = false;
  root.add(dashMesh);
  let dashing = false;
  let dashEndAt = -1e3;

  // ---- Dämonengestalt: green flames round the hero and a glow on the floor
  const auraGain = uniform(0);
  const auraCentre = uniform(new Vector3());
  const flameMaterial = additive(new SpriteNodeMaterial());
  {
    const id = float(instanceIndex);
    const phase = hash(id.add(3.1));
    const climb = time.mul(hash(id.add(6.6)).mul(0.6).add(0.9)).add(phase).fract();
    const angle = hash(id.add(1.9)).mul(Math.PI * 2).add(time.mul(0.8));
    const radius = hash(id.add(7.7)).mul(0.35).add(0.35).mul(climb.mul(-0.4).add(1));
    flameMaterial.positionNode = auraCentre.add(vec3(angle.cos().mul(radius), climb.mul(2.1).add(0.1), angle.sin().mul(radius)));
    const size = climb.oneMinus().mul(0.42).add(0.1);
    flameMaterial.scaleNode = vec2(size, size.mul(1.4));
    const p = uv().sub(0.5).mul(vec2(2, 2));
    const lick = mx_noise_float(vec3(p.x.mul(2), p.y.mul(2).sub(time.mul(3)), id)).mul(0.3);
    const body = p.length().add(lick).clamp(0, 1).oneMinus().pow(1.5);
    flameMaterial.colorNode = mix(neon(2.2), vec3(0.05, 0.35, 0.12), climb).mul(body).mul(climb.oneMinus().pow(0.8)).mul(auraGain);
  }
  const flames = instancedQuad(flameMaterial, AURA_FLAMES, 'DemonFlames');
  flames.renderOrder = 8;
  flames.visible = false;
  root.add(flames);
  const glowMaterial = additive(new MeshBasicNodeMaterial());
  {
    const r = uv().length();
    const pulse = time.mul(5).sin().mul(0.15).add(0.85);
    glowMaterial.colorNode = neon(0.5).mul(smoothstep(1, 0.2, r).pow(1.5).add(smoothstep(0.88, 0.97, r).mul(smoothstep(1, 0.97, r)).mul(1.2))).mul(pulse).mul(auraGain);
  }
  glowMaterial.polygonOffset = true;
  glowMaterial.polygonOffsetFactor = -2;
  glowMaterial.polygonOffsetUnits = -4;
  const glow = new Mesh(unitDisc(5, 48), glowMaterial);
  glow.name = 'DemonGlow';
  glow.renderOrder = 4;
  glow.visible = false;
  root.add(glow);
  const glowAt = { x: NaN, z: NaN };

  // ---- the demon slam: a green shockwave on the floor
  const slamAge = uniform(1e3);
  const slamLife = uniform(SLAM_SECONDS);
  const slamColor = uniform(SLAM_COLOR.clone());
  const slamMaterial = additive(new MeshBasicNodeMaterial());
  {
    const r = uv().length();
    const p = slamAge.div(slamLife).clamp(0, 1);
    const front = p.oneMinus().pow(2.4).oneMinus();
    const angle = uv().y.atan(uv().x);
    const crack = mx_noise_float(vec3(angle.sin().mul(3), angle.cos().mul(3), r.mul(6).sub(slamAge.mul(3)))).mul(0.5).add(0.75);
    const edge = r.sub(front).div(0.06);
    const band = edge.mul(edge).negate().exp();
    const wake = smoothstep(front.sub(0.5), front, r).mul(r.lessThan(front).select(float(1), float(0))).mul(0.3);
    slamMaterial.colorNode = slamColor.mul(band.add(wake)).mul(crack).mul(p.oneMinus().pow(1.2));
  }
  slamMaterial.polygonOffset = true;
  slamMaterial.polygonOffsetFactor = -2;
  slamMaterial.polygonOffsetUnits = -4;
  const slamRing = new Mesh(unitDisc(10, 64), slamMaterial);
  slamRing.name = 'SlamRing';
  slamRing.renderOrder = 5;
  slamRing.visible = false;
  slamRing.frustumCulled = false;
  root.add(slamRing);
  let slamAt = -1e3;
  const slamCentre = new Vector3();

  // ---- potion: green sparks rising around the hero
  const potionAge = uniform(1e3);
  const potionCentre = uniform(new Vector3());
  const potionMaterial = additive(new SpriteNodeMaterial());
  {
    const id = float(instanceIndex);
    const phase = hash(id.add(2.9));
    const angle = hash(id.add(5.3)).mul(Math.PI * 2).add(potionAge.mul(1.6));
    const radius = hash(id.add(8.1)).mul(0.3).add(0.3);
    const climb = potionAge.mul(0.9).add(phase).fract();
    potionMaterial.positionNode = potionCentre.add(vec3(angle.cos().mul(radius), climb.mul(1.9).add(0.1), angle.sin().mul(radius)));
    const size = hash(id.add(4.4)).mul(0.07).add(0.07);
    potionMaterial.scaleNode = vec2(size, size);
    const soft = uv().sub(0.5).length().mul(2).clamp(0, 1).oneMinus().pow(2);
    const twinkle = potionAge.mul(17).add(id.mul(3.1)).sin().mul(0.35).add(0.75);
    const life = smoothstep(0.0, 0.15, potionAge).mul(smoothstep(POTION_SECONDS - 0.45, POTION_SECONDS, potionAge).oneMinus());
    potionMaterial.colorNode = vec3(1.0, 0.35, 0.3).mul(soft).mul(twinkle).mul(life).mul(climb.oneMinus().mul(2.6));
  }
  const potionSparks = instancedQuad(potionMaterial, POTION_SPARKS, 'PotionSparks');
  potionSparks.renderOrder = 7;
  potionSparks.visible = false;
  root.add(potionSparks);
  let potionAt = -1e3;

  // ---- the shared light
  const light = new PointLight(NEON, 0, VFX_LIGHT_RANGE, 2);
  light.name = 'VfxLight';
  root.add(light);
  const potionColor = new Color(1.0, 0.4, 0.35);
  let flashAt = -1e3;
  let flashStrength = 0;
  const flashPos = new Vector3();

  let now = 0;
  let whirlStrength = 0;
  let auraStrength = 0;
  const heroPos = new Vector3();

  const placeGlaive = (x: number, z: number): void => {
    glaivePos.set(x, floor.heightAt(x, z) + GLAIVE_HEIGHT, z);
    glaive.position.copy(glaivePos);
    glaiveHead.value.copy(glaivePos);
    const dx = glaiveFrom.x - x, dz = glaiveFrom.z - z;
    const d = Math.hypot(dx, dz);
    const len = Math.min(GLAIVE_TRAIL_LENGTH, d);
    if (d > 1e-6) glaiveBack.value.set((dx / d) * len, 0, (dz / d) * len);
    else glaiveBack.value.set(0, 0, 0);
  };
  const flash = (x: number, y: number, z: number, strength: number): void => {
    if (strength < flashStrength * Math.max(0, 1 - (now - flashAt) / 0.12)) return;
    flashAt = now;
    flashStrength = strength;
    flashPos.set(x, y, z);
  };

  const vfx: CombatVfx = {
    root,
    light,
    sparks(x, y, z, dx, dz, kind) {
      const b = nextBurst;
      nextBurst = (nextBurst + 1) % SPARK_BURSTS;
      const l = Math.hypot(dx, dz) || 1;
      const fx = dx / l, fz = dz / l;
      const k = kind === 'taken' ? 2 : kind === 'crit' ? 1 : 0;
      const speed = kind === 'crit' ? 9 : 6.5;
      const a = sparkA.array as Float32Array, v = sparkB.array as Float32Array;
      for (let i = 0; i < SPARKS_PER_BURST; i++) {
        const j = (b * SPARKS_PER_BURST + i) * 4;
        // a cone round the hit direction, a few thrown wide; pseudo-random from the slot (no sim rng here)
        const r1 = Math.sin((i + 1) * 12.9898 + b * 78.233 + now * 3.7) * 43758.5453;
        const r2 = Math.sin((i + 1) * 39.3468 + b * 11.135 + now * 1.3) * 24634.6345;
        const u = r1 - Math.floor(r1), w = r2 - Math.floor(r2);
        const spread = (u - 0.5) * (i % 4 === 0 ? 3.2 : 1.6);
        const c = Math.cos(spread), s = Math.sin(spread);
        const sp = speed * (0.45 + 0.55 * w);
        a[j] = x;
        a[j + 1] = y;
        a[j + 2] = z;
        a[j + 3] = now;
        v[j] = (fx * c - fz * s) * sp;
        v[j + 1] = (w - 0.25) * 3.5;
        v[j + 2] = (fx * s + fz * c) * sp;
        v[j + 3] = k;
      }
      sparkA.needsUpdate = true;
      sparkB.needsUpdate = true;
      lastSparkAt = now;
      flash(x, y + 0.3, z, kind === 'crit' ? 5 : kind === 'taken' ? 0 : 2.5);
    },
    slash(x, z, yaw, reach, arc, combo, delay) {
      const s = slashes[nextSlash];
      nextSlash = (nextSlash + 1) % SLASHES;
      if (arc !== (s.mesh.userData.arc ?? 2.6)) {
        s.mesh.geometry.dispose();
        s.mesh.geometry = sectorGeometry(arc, SLASH_INNER / reach, 4, 28);
        s.mesh.userData.arc = arc;
      }
      s.start = now + delay;
      s.age.value = -delay;
      s.pivot.position.set(x, floor.heightAt(x, z) + SLASH_HEIGHT - (combo === 2 ? 0.15 : 0), z);
      s.pivot.rotation.set(0, yaw, 0);
      // alternate the sweep, tilt the blade's plane a little; the third hit is wide and flat
      s.sweep.value = combo === 1 ? -1 : 1;
      s.mesh.rotation.set(0, 0, combo === 0 ? 0.22 : combo === 1 ? -0.22 : 0);
      s.mesh.scale.setScalar(reach * (combo === 2 ? 1.12 : 1));
      s.gain.value = combo === 2 ? 1.35 : 1;
      s.pivot.visible = true;
    },
    telegraph(id, x, z, yaw, reach, arc, progress) {
      if (progress === null) return releaseTelegraph(id);
      const t = claimTelegraph(id, Math.min(arc, Math.PI * 2));
      if (!t) return;
      if (Number.isNaN(t.at.x) || Math.hypot(x - t.at.x, z - t.at.z) > TELEGRAPH_REDRAPE || t.at.yaw !== yaw || t.at.reach !== reach) {
        drape(t.mesh, floor, x, z, yaw, reach, 0.05);
        t.at.x = x;
        t.at.z = z;
        t.at.yaw = yaw;
        t.at.reach = reach;
      }
      t.progress.value = progress;
      t.mesh.visible = true;
    },
    telegraphLine(id, x, z, yaw, length, width, progress) {
      if (progress === null) return releaseTelegraph(id);
      const t = claimTelegraph(id, 'line');
      if (!t) return;
      if (Number.isNaN(t.at.x) || Math.hypot(x - t.at.x, z - t.at.z) > TELEGRAPH_REDRAPE || t.at.yaw !== yaw || t.at.reach !== length || t.at.width !== width) {
        drape(t.mesh, floor, x, z, yaw, length, 0.05, width / 2);
        t.at.x = x;
        t.at.z = z;
        t.at.yaw = yaw;
        t.at.reach = length;
        t.at.width = width;
      }
      t.progress.value = progress;
      t.mesh.visible = true;
    },
    glaiveStart(id, x, z) {
      glaiveId = id;
      glaiveFrom.x = x;
      glaiveFrom.z = z;
      placeGlaive(x, z);
    },
    glaiveAt(id, x, z) {
      if (id !== glaiveId) return;
      // the trail points back along the last leg: a bounce starts a new one
      const dx = x - glaivePos.x, dz = z - glaivePos.z;
      const back = glaiveBack.value;
      if (Math.hypot(back.x, back.z) > 1e-6 && dx * back.x + dz * back.z > 0.02) {
        glaiveFrom.x = glaivePos.x;
        glaiveFrom.z = glaivePos.z;
      }
      placeGlaive(x, z);
    },
    glaiveEnd(id) {
      if (id === glaiveId) glaiveId = null;
    },
    whirl(strength, scale = 1) {
      whirlStrength = strength;
      whirlMesh.scale.setScalar(WHIRL_RADIUS * scale);
    },
    dashStart(x, z) {
      dashing = true;
      dashFrom.value.set(x, floor.heightAt(x, z), z);
    },
    dashEnd() {
      if (dashing) dashEndAt = now;
      dashing = false;
    },
    aura(strength) {
      auraStrength = strength;
    },
    slam(x, z) {
      slamAt = now;
      slamLife.value = SLAM_SECONDS;
      slamColor.value.copy(SLAM_COLOR);
      slamCentre.set(x, floor.heightAt(x, z), z);
      drape(slamRing, floor, x, z, 0, SLAM_RADIUS, 0.07);
      flash(x, slamCentre.y + 1, z, 18);
    },
    quake(x, z, radius) {
      slamAt = now;
      slamLife.value = QUAKE_SECONDS;
      slamColor.value.copy(QUAKE_COLOR);
      slamCentre.set(x, floor.heightAt(x, z), z);
      drape(slamRing, floor, x, z, 0, radius, 0.07);
      flash(x, slamCentre.y + 1.5, z, 14);
    },
    potion() {
      potionAt = now;
    },
    reset() {
      potionAt = slamAt = dashEndAt = flashAt = -1e3;
      glaiveId = null;
      dashing = false;
      whirlStrength = auraStrength = 0;
      (sparkA.array as Float32Array).fill(-1e3);
      sparkA.needsUpdate = true;
      lastSparkAt = -1e3;
      for (const s of slashes) {
        s.start = -1e3;
        s.pivot.visible = false;
      }
      for (const t of telegraphs) {
        t.owner = null;
        t.mesh.visible = false;
      }
      sparkMesh.visible = glaive.visible = glaiveTrail.visible = whirlMesh.visible = dashMesh.visible = false;
      flames.visible = glow.visible = slamRing.visible = potionSparks.visible = false;
      light.intensity = 0;
    },
    update(t, hero) {
      const dt = Math.max(0, t - now);
      now = t;
      time.value = t;
      heroPos.copy(hero);

      sparkMesh.visible = t - lastSparkAt < SPARK_LIFE + 0.05;
      for (const s of slashes) {
        s.age.value = t - s.start;
        if (s.pivot.visible && t - s.start > SLASH_LIFE) s.pivot.visible = false;
      }
      // cones not refreshed this frame belong to enemies that stopped winding up
      for (const c of telegraphs) {
        if (c.owner !== null && !usedTelegraphs.has(c)) {
          c.owner = null;
          c.mesh.visible = false;
        }
      }
      usedTelegraphs.clear();

      const flying = glaiveId !== null;
      glaive.visible = glaiveTrail.visible = flying;
      if (flying) {
        glaiveSpin += GLAIVE_SPIN * dt;
        glaive.rotation.y = glaiveSpin;
      }

      whirlMesh.visible = whirlStrength > 0.01;
      whirlGain.value = whirlStrength;
      if (whirlMesh.visible) whirlMesh.position.set(hero.x, hero.y + 0.9, hero.z);

      if (dashing) dashTo.value.set(hero.x, hero.y, hero.z);
      const dashT = t - dashEndAt;
      dashFade.value = dashing ? 1 : Math.max(0, 1 - dashT / DASH_FADE);
      dashMesh.visible = dashFade.value > 0;

      auraGain.value = auraStrength;
      flames.visible = glow.visible = auraStrength > 0.01;
      if (flames.visible) {
        auraCentre.value.copy(hero);
        if (Number.isNaN(glowAt.x) || Math.hypot(hero.x - glowAt.x, hero.z - glowAt.z) > 0.15) {
          drape(glow, floor, hero.x, hero.z, 0, AURA_GLOW_RADIUS, 0.05);
          glowAt.x = hero.x;
          glowAt.z = hero.z;
        }
      }

      const slamT = t - slamAt;
      slamAge.value = slamT;
      slamRing.visible = slamT >= 0 && slamT < slamLife.value;

      const potionT = t - potionAt;
      potionAge.value = potionT;
      potionSparks.visible = potionT >= 0 && potionT < POTION_SECONDS;
      potionCentre.value.copy(hero);

      // The light: a hit or slam flash, else the glaive, the aura, the whirl or the potion.
      const flashT = t - flashAt;
      const flashI = flashT >= 0 && flashT < 0.16 ? flashStrength * (1 - flashT / 0.16) ** 2 : 0;
      const potionGlow = potionSparks.visible ? 4 * Math.min(1, potionT / 0.15) * Math.min(1, (POTION_SECONDS - potionT) / 0.4) : 0;
      light.color.copy(NEON);
      if (flashI > 0.05) {
        light.intensity = flashI;
        light.position.copy(flashPos);
      } else if (flying) {
        light.intensity = 3;
        light.position.set(glaivePos.x, glaivePos.y + 0.6, glaivePos.z);
      } else if (auraStrength > 0.01 || whirlStrength > 0.01) {
        light.intensity = 1.8 * Math.max(auraStrength, whirlStrength);
        light.position.set(hero.x, hero.y + 1.3, hero.z);
      } else if (potionGlow > 0) {
        light.color.copy(potionColor);
        light.intensity = potionGlow;
        light.position.set(hero.x, hero.y + 1.1, hero.z);
      } else {
        light.intensity = 0;
      }
    },
    revealForPrewarm() {
      const objects = [sparkMesh, glaive, glaiveTrail, whirlMesh, dashMesh, flames, glow, slamRing, potionSparks, ...slashes.map((s) => s.pivot), telegraphs[0].mesh];
      const was = objects.map((o) => o.visible);
      for (const o of objects) o.visible = true;
      return () => objects.forEach((o, i) => (o.visible = was[i]));
    },
    dispose() {
      root.removeFromParent();
      disposeTree(root);
      for (const g of coneGeometries.values()) g.dispose();
      lineGeometry.dispose();
    },
  };
  return vfx;
}
