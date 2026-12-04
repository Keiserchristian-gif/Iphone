import {
  AdditiveBlending,
  BufferAttribute,
  BufferGeometry,
  Color,
  CylinderGeometry,
  Group,
  Mesh,
  PointLight,
  Vector3,
} from 'three';
import { MeshBasicNodeMaterial, MeshStandardNodeMaterial, SpriteNodeMaterial } from 'three/webgpu';
import { cameraPosition, float, hash, instanceIndex, mix, mx_noise_float, positionGeometry, positionWorld, smoothstep, uniform, uv, vec2, vec3 } from 'three/tsl';
import { instancedQuad } from '../render/vfx';
import type { HeightField } from '../scenes/heightField';
import { disposeTree } from '../scenes/scene';

/** Colour of the target ring (spec: turquoise #3FD6C1). */
export const TARGET_RING_COLOR = '#3FD6C1';
/** Thunder clap: the ring reaches this radius (m, the ability's range) ... */
const CLAP_RADIUS = 5;
/** ... in this many seconds; the dust settles over CLAP_DUST_SECONDS. */
const CLAP_RING_SECONDS = 0.5;
const CLAP_DUST_SECONDS = 1.3;
const CLAP_DUST = 44;
const POTION_SECONDS = 1.5;
const POTION_SPARKS = 30;
const SHIELD_TRAIL = 14;
/** Longest trail behind the flying shield (m). */
const SHIELD_TRAIL_LENGTH = 2.4;
/** Height of the flying shield above the ground (m). */
const SHIELD_HEIGHT = 1.15;
/** Radius of the flying shield (m): 1.3x the hero's own, so it reads at 8-14 m. */
const SHIELD_RADIUS = 0.47;
/**
 * The flying shield's face is turned towards the camera every frame and tipped back by this much from
 * upright-flat (rad, ~52 deg). Seen from the follow camera (above and behind) the disc then shows nearly
 * its whole face whatever the throw direction; a fixed world tilt went edge-on for most directions.
 */
const SHIELD_TILT = 0.9;
const SHIELD_SPIN = 22; // rad/s
const VFX_LIGHT_RANGE = 9;
/** The target ring is re-draped on the floor only once its target has moved this far (m). */
const RING_REDRAPE = 0.05;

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
  return g;
}

/**
 * Lays a unit disc mesh on the floor: centred at (x, z), `radius` metres, every vertex at the floor's
 * height plus `lift`. The mesh sits at the centre; nothing is allocated.
 */
function drape(mesh: Mesh, floor: HeightField, x: number, z: number, radius: number, lift: number): void {
  const y0 = floor.heightAt(x, z);
  mesh.position.set(x, y0, z);
  const position = mesh.geometry.getAttribute('position') as BufferAttribute;
  const unit = mesh.geometry.getAttribute('uv') as BufferAttribute;
  for (let i = 0; i < position.count; i++) {
    const ux = unit.getX(i) * radius, uz = unit.getY(i) * radius;
    position.setXYZ(i, ux, floor.heightAt(x + ux, z + uz) - y0 + lift, uz);
  }
  position.needsUpdate = true;
  mesh.geometry.computeBoundingSphere();
}

const linear = (hex: string) => {
  const c = new Color(hex); // three converts sRGB hex to the linear working space
  return vec3(c.r, c.g, c.b);
};

export interface CombatVfx {
  root: Group;
  /** The one real-time light shared by all effects (intensity 0 while idle). */
  light: PointLight;
  /** Ring under the current target; `radius` 0 hides it. */
  setTarget(x: number, z: number, radius: number): void;
  /** Starts the thunder clap ring and dust at (x, z) now. */
  thunderClap(x: number, z: number): void;
  /** Starts a shield flight from (x, z); its position comes from `shieldAt`. */
  shieldStart(id: number, x: number, z: number): void;
  /** Moves the flying shield (render position on the floor plan). */
  shieldAt(id: number, x: number, z: number): void;
  shieldEnd(id: number): void;
  /** Starts the green potion sparks around the hero. */
  potion(): void;
  /** Stops every running effect (clap, dust, sparks, flying shield, light) at once: restart, respawn. */
  reset(): void;
  /**
   * Advances every effect to render time `now` (s); `hero` is the hero's feet, `eye` the camera position
   * (the flying shield turns its face to it; without it the shield keeps its last heading).
   */
  update(now: number, hero: Vector3, eye?: Vector3): void;
  /** Makes everything visible for one shader compile; returns the function that undoes it. */
  revealForPrewarm(): () => void;
  dispose(): void;
}

/**
 * The combat effects: target ring, thunder clap (ground ring + dust), the thrown shield with its trail
 * (a copy: the hero's own shield stays on his arm, as the clip was made),
 * potion sparks, and one shared light. Every effect is a single pre-built mesh driven by uniforms (each
 * ability's cooldown is longer than its effect, so one of each is enough): nothing is allocated per event.
 */
export function createCombatVfx(floor: HeightField): CombatVfx {
  const root = new Group();
  root.name = 'CombatVfx';
  const time = uniform(0);

  // ---- target ring: turquoise, additive, draped on the floor under the target
  const ringMaterial = new MeshBasicNodeMaterial();
  {
    const r = uv().length();
    const band = smoothstep(0.68, 0.84, r).mul(smoothstep(0.9, 1.0, r).oneMinus());
    const fill = smoothstep(0.2, 0.84, r).oneMinus().mul(0.1);
    const pulse = time.mul(4.2).sin().mul(0.18).add(0.9);
    ringMaterial.colorNode = linear(TARGET_RING_COLOR).mul(band.mul(1.5).add(fill)).mul(pulse);
  }
  ringMaterial.blending = AdditiveBlending;
  ringMaterial.transparent = true;
  ringMaterial.depthWrite = false;
  ringMaterial.fog = false;
  ringMaterial.polygonOffset = true;
  ringMaterial.polygonOffsetFactor = -2;
  ringMaterial.polygonOffsetUnits = -4;
  const ring = new Mesh(unitDisc(4, 40), ringMaterial);
  ring.name = 'TargetRing';
  ring.renderOrder = 4;
  ring.visible = false;
  root.add(ring);

  // ---- thunder clap: expanding ground ring
  const clapAge = uniform(1e3);
  const clapMaterial = new MeshBasicNodeMaterial();
  {
    const r = uv().length(); // 0 centre .. 1 = CLAP_RADIUS
    const p = clapAge.div(CLAP_RING_SECONDS).clamp(0, 1);
    const front = p.oneMinus().pow(2.2).oneMinus(); // eases out
    const angle = uv().y.atan(uv().x);
    const crack = mx_noise_float(vec3(angle.sin().mul(3), angle.cos().mul(3), r.mul(6).sub(clapAge.mul(3)))).mul(0.5).add(0.75);
    const edge = r.sub(front).div(0.05);
    const band = edge.mul(edge).negate().exp();
    const wake = smoothstep(front.sub(0.45), front, r).mul(r.lessThan(front).select(float(1), float(0))).mul(0.22);
    const fade = p.oneMinus().pow(1.1).mul(smoothstep(0.0, 0.04, clapAge));
    // A readable shockwave, never the brightest thing on screen: the front dims as it spreads, and where
    // it sweeps past the follow camera (~5.6 m behind the hero, inside CLAP_RADIUS) it fades out before
    // it can cross the lens as a full-width streak.
    const spread = mix(float(1), float(0.3), smoothstep(0.25, 1.0, r));
    const nearLens = smoothstep(3.0, 6.5, positionWorld.distance(cameraPosition));
    clapMaterial.colorNode = vec3(0.55, 0.82, 1.0).mul(band.mul(1.1).add(wake)).mul(crack).mul(fade).mul(spread).mul(nearLens);
  }
  clapMaterial.blending = AdditiveBlending;
  clapMaterial.transparent = true;
  clapMaterial.depthWrite = false;
  clapMaterial.fog = false;
  clapMaterial.polygonOffset = true;
  clapMaterial.polygonOffsetFactor = -2;
  clapMaterial.polygonOffsetUnits = -4;
  const clap = new Mesh(unitDisc(12, 64), clapMaterial);
  clap.name = 'ThunderClapRing';
  clap.renderOrder = 5;
  clap.visible = false;
  clap.frustumCulled = false;
  root.add(clap);

  // ---- thunder clap: dust thrown outwards
  const clapCentre = uniform(new Vector3());
  const dustMaterial = new SpriteNodeMaterial();
  {
    const id = float(instanceIndex);
    const angle = hash(id.add(1.3)).mul(Math.PI * 2);
    const speed = hash(id.add(7.1)).mul(0.45).add(0.55);
    const q = clapAge.div(CLAP_DUST_SECONDS).clamp(0, 1);
    const reach = q.oneMinus().pow(2.5).oneMinus().mul(CLAP_RADIUS * 0.95).mul(speed);
    const rise = q.mul(hash(id.add(3.7)).mul(0.9).add(0.3)).add(0.12);
    dustMaterial.positionNode = clapCentre.add(vec3(angle.cos().mul(reach), rise, angle.sin().mul(reach)));
    const size = q.mul(1.1).add(0.35).mul(hash(id.add(9.9)).mul(0.5).add(0.75));
    dustMaterial.scaleNode = vec2(size, size);
    const soft = uv().sub(0.5).length().mul(2).clamp(0, 1).oneMinus().pow(1.8);
    dustMaterial.colorNode = vec3(0.36, 0.33, 0.29);
    dustMaterial.opacityNode = soft.mul(q.oneMinus().pow(1.6)).mul(smoothstep(0.0, 0.06, clapAge)).mul(0.5);
  }
  dustMaterial.transparent = true;
  dustMaterial.depthWrite = false;
  const dust = instancedQuad(dustMaterial, CLAP_DUST, 'ThunderClapDust');
  dust.renderOrder = 6;
  dust.visible = false;
  root.add(dust);

  // ---- thrown shield: a spinning wood disc with a steel rim and boss, and a short glowing trail
  const shieldMaterial = new MeshStandardNodeMaterial();
  {
    const r = positionGeometry.xz.length().div(SHIELD_RADIUS);
    const steel = r.greaterThan(0.86).or(r.lessThan(0.22));
    const grain = mx_noise_float(vec3(positionGeometry.x.mul(30), 0, positionGeometry.z.mul(4))).mul(0.12).add(1);
    shieldMaterial.colorNode = steel.select(vec3(0.5, 0.52, 0.56), vec3(0.3, 0.17, 0.08).mul(grain));
    shieldMaterial.metalnessNode = steel.select(float(0.9), float(0.0));
    shieldMaterial.roughnessNode = steel.select(float(0.35), float(0.7));
    // a cool glow on the steel and a warm one on the wood, so it reads as a shield even in the dark
    shieldMaterial.emissiveNode = steel.select(vec3(0.15, 0.24, 0.3), vec3(0.09, 0.05, 0.02).mul(grain));
  }
  const shield = new Mesh(new CylinderGeometry(SHIELD_RADIUS, SHIELD_RADIUS, 0.065, 24), shieldMaterial);
  shield.name = 'ThrownShield';
  shield.renderOrder = 2;
  const shieldPivot = new Group();
  shieldPivot.add(shield);
  shieldPivot.visible = false;
  shieldPivot.rotation.order = 'YXZ'; // yaw towards the camera, then the tilt about the pivot's own x
  shieldPivot.rotation.x = SHIELD_TILT;
  root.add(shieldPivot);

  const shieldHead = uniform(new Vector3());
  const shieldBack = uniform(new Vector3(0, 0, 1)); // direction to the tail, times the trail length
  /** Trail brightness: lower when the trail points along the view, where its sprites pile up on one spot. */
  const trailGain = uniform(2.2);
  const trailMaterial = new SpriteNodeMaterial();
  {
    const k = float(instanceIndex).div(SHIELD_TRAIL - 1); // 0 head .. 1 tail
    trailMaterial.positionNode = shieldHead.add(shieldBack.mul(k));
    const size = k.oneMinus().mul(0.62).add(0.16);
    trailMaterial.scaleNode = vec2(size, size);
    const soft = uv().sub(0.5).length().mul(2).clamp(0, 1).oneMinus().pow(2);
    // It starts a little behind the disc: thrown away from the camera, the trail lies in front of the shield
    // on screen, and a bright head would cover it.
    const fadeIn = smoothstep(0.04, 0.3, k);
    trailMaterial.colorNode = mix(vec3(0.9, 0.75, 0.45), vec3(0.3, 0.65, 1.0), k).mul(soft).mul(k.oneMinus().pow(1.2)).mul(fadeIn).mul(trailGain);
  }
  trailMaterial.blending = AdditiveBlending;
  trailMaterial.transparent = true;
  trailMaterial.depthWrite = false;
  trailMaterial.fog = false;
  const trail = instancedQuad(trailMaterial, SHIELD_TRAIL, 'ShieldTrail');
  trail.renderOrder = 7;
  trail.visible = false;
  root.add(trail);

  // ---- potion: green sparks rising around the hero
  const potionAge = uniform(1e3);
  const potionCentre = uniform(new Vector3());
  const sparkMaterial = new SpriteNodeMaterial();
  {
    const id = float(instanceIndex);
    const phase = hash(id.add(2.9));
    const angle = hash(id.add(5.3)).mul(Math.PI * 2).add(potionAge.mul(1.6));
    const radius = hash(id.add(8.1)).mul(0.3).add(0.3);
    const climb = potionAge.mul(0.9).add(phase).fract();
    sparkMaterial.positionNode = potionCentre.add(vec3(angle.cos().mul(radius), climb.mul(1.9).add(0.1), angle.sin().mul(radius)));
    const size = hash(id.add(4.4)).mul(0.07).add(0.07);
    sparkMaterial.scaleNode = vec2(size, size);
    const soft = uv().sub(0.5).length().mul(2).clamp(0, 1).oneMinus().pow(2);
    const twinkle = potionAge.mul(17).add(id.mul(3.1)).sin().mul(0.35).add(0.75);
    const life = smoothstep(0.0, 0.15, potionAge).mul(smoothstep(POTION_SECONDS - 0.45, POTION_SECONDS, potionAge).oneMinus());
    sparkMaterial.colorNode = vec3(0.35, 1.0, 0.45).mul(soft).mul(twinkle).mul(life).mul(climb.oneMinus().mul(2.6));
  }
  sparkMaterial.blending = AdditiveBlending;
  sparkMaterial.transparent = true;
  sparkMaterial.depthWrite = false;
  sparkMaterial.fog = false;
  const sparks = instancedQuad(sparkMaterial, POTION_SPARKS, 'PotionSparks');
  sparks.renderOrder = 7;
  sparks.visible = false;
  root.add(sparks);

  // ---- the shared light
  const light = new PointLight(0xffffff, 0, VFX_LIGHT_RANGE, 2);
  light.name = 'VfxLight';
  root.add(light);
  const clapColor = new Color(0.6, 0.8, 1.0);
  const shieldColor = new Color(0.75, 0.85, 1.0);
  const potionColor = new Color(0.35, 1.0, 0.45);

  let now = 0;
  let clapAt = -1e3;
  let potionAt = -1e3;
  let shieldId: number | null = null;
  const shieldFrom = { x: 0, z: 0 };
  const shieldPos = new Vector3();
  let shieldSpin = 0;

  /** Where the target ring was last draped (NaN: never); it is only re-draped when the target moves. */
  const ringAt = { x: NaN, z: NaN, radius: NaN };

  const placeShield = (x: number, z: number): void => {
    shieldPos.set(x, floor.heightAt(x, z) + SHIELD_HEIGHT, z);
    shieldPivot.position.copy(shieldPos);
    shieldHead.value.copy(shieldPos);
    // The trail points back towards where the shield came from, at most SHIELD_TRAIL_LENGTH long.
    const dx = shieldFrom.x - x, dz = shieldFrom.z - z;
    const d = Math.hypot(dx, dz);
    const len = Math.min(SHIELD_TRAIL_LENGTH, d);
    if (d > 1e-6) shieldBack.value.set((dx / d) * len, 0, (dz / d) * len);
    else shieldBack.value.set(0, 0, 0);
  };

  return {
    root,
    light,
    setTarget(x, z, radius) {
      if (radius <= 0) {
        ring.visible = false;
        return;
      }
      ring.visible = true;
      if (radius === ringAt.radius && Math.hypot(x - ringAt.x, z - ringAt.z) <= RING_REDRAPE) return;
      ringAt.x = x;
      ringAt.z = z;
      ringAt.radius = radius;
      drape(ring, floor, x, z, radius, 0.04);
    },
    thunderClap(x, z) {
      clapAt = now;
      drape(clap, floor, x, z, CLAP_RADIUS, 0.06);
      clapCentre.value.set(x, floor.heightAt(x, z), z);
    },
    shieldStart(id, x, z) {
      shieldId = id;
      shieldFrom.x = x;
      shieldFrom.z = z;
      placeShield(x, z);
    },
    shieldAt(id, x, z) {
      if (id === shieldId) placeShield(x, z);
    },
    shieldEnd(id) {
      if (id === shieldId) shieldId = null;
    },
    potion() {
      potionAt = now;
    },
    reset() {
      clapAt = -1e3;
      potionAt = -1e3;
      shieldId = null;
      clap.visible = dust.visible = sparks.visible = shieldPivot.visible = trail.visible = false;
      light.intensity = 0;
    },
    update(t, hero, eye) {
      const dt = Math.max(0, t - now);
      now = t;
      time.value = t;

      const clapT = t - clapAt;
      clapAge.value = clapT;
      const clapOn = clapT >= 0 && clapT < CLAP_DUST_SECONDS;
      clap.visible = clapOn && clapT < CLAP_RING_SECONDS;
      dust.visible = clapOn;

      const potionT = t - potionAt;
      potionAge.value = potionT;
      sparks.visible = potionT >= 0 && potionT < POTION_SECONDS;
      potionCentre.value.copy(hero);

      const flying = shieldId !== null;
      shieldPivot.visible = flying;
      trail.visible = flying;
      if (flying) {
        shieldSpin += SHIELD_SPIN * dt;
        shield.rotation.y = shieldSpin; // about the disc's own axis
        if (eye) {
          const ex = eye.x - shieldPos.x, ez = eye.z - shieldPos.z;
          const el = Math.hypot(ex, ez);
          if (el > 1e-3) shieldPivot.rotation.y = Math.atan2(ex, ez);
          const b = shieldBack.value, bl = Math.hypot(b.x, b.z);
          const along = el > 1e-3 && bl > 1e-6 ? Math.abs(b.x * ex + b.z * ez) / (bl * el) : 0;
          trailGain.value = 2.2 * (1 - 0.7 * along * along);
        }
      }

      // The light goes to the brightest effect: clap flash, then the shield, then the potion.
      const clapFlash = clapT >= 0 && clapT < 0.45 ? 26 * (1 - clapT / 0.45) ** 2 : 0;
      const potionGlow = sparks.visible ? 5 * Math.min(1, potionT / 0.15) * Math.min(1, (POTION_SECONDS - potionT) / 0.4) : 0;
      if (clapFlash > 0) {
        light.color.copy(clapColor);
        light.intensity = clapFlash;
        light.position.set(clapCentre.value.x, clapCentre.value.y + 1.2, clapCentre.value.z);
      } else if (flying) {
        light.color.copy(shieldColor);
        light.intensity = 1.6;
        // Above and in front of the face (towards the camera): a light in the disc's own plane leaves both faces
        // dark, one straight between the disc and the camera mirrors off the steel as a white blot.
        const yaw = shieldPivot.rotation.y;
        light.position.set(shieldPos.x + Math.sin(yaw) * 0.6, shieldPos.y + 1.1, shieldPos.z + Math.cos(yaw) * 0.6);
      } else if (potionGlow > 0) {
        light.color.copy(potionColor);
        light.intensity = potionGlow;
        light.position.set(hero.x, hero.y + 1.1, hero.z);
      } else {
        light.intensity = 0;
      }
    },
    revealForPrewarm() {
      const objects = [ring, clap, dust, shieldPivot, trail, sparks];
      const was = objects.map((o) => o.visible);
      for (const o of objects) o.visible = true;
      return () => objects.forEach((o, i) => (o.visible = was[i]));
    },
    dispose() {
      root.removeFromParent();
      disposeTree(root);
    },
  };
}
