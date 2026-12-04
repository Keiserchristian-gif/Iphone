import { Raycaster, Vector2, type Camera } from 'three';
import type { Vec3 } from '../render/thirdPersonCamera';
import type { EntityId } from '../sim/types';

/** A pickable figure: an upright cylinder standing on `pos`. */
export interface PickTarget {
  id: EntityId;
  pos: Vec3;
  radius: number;
  height: number;
}

const raycaster = new Raycaster();
const ndcScratch = new Vector2();

/**
 * The entity whose cylinder the ray through `ndc` (normalised device coordinates, -1..1, y up) hits
 * first, or null. The camera's world matrix must be current.
 */
export function pickEntity(ndc: { x: number; y: number }, camera: Camera, entities: readonly PickTarget[]): EntityId | null {
  raycaster.setFromCamera(ndcScratch.set(ndc.x, ndc.y), camera);
  const o = raycaster.ray.origin, d = raycaster.ray.direction;
  let best: EntityId | null = null;
  let bestT = Infinity;
  for (const e of entities) {
    // Side: |(o + t d).xz - c.xz| = r.
    const ox = o.x - e.pos.x, oz = o.z - e.pos.z;
    const a = d.x * d.x + d.z * d.z;
    let t0 = -Infinity, t1 = Infinity;
    const c = ox * ox + oz * oz - e.radius * e.radius;
    if (a < 1e-12) {
      if (c > 0) continue; // vertical ray outside the circle
    } else {
      const b = ox * d.x + oz * d.z;
      const disc = b * b - a * c;
      if (disc < 0) continue;
      const s = Math.sqrt(disc);
      t0 = (-b - s) / a;
      t1 = (-b + s) / a;
    }
    // Height slab: pos.y <= o.y + t d.y <= pos.y + height.
    let y0 = -Infinity, y1 = Infinity;
    if (Math.abs(d.y) < 1e-12) {
      if (o.y < e.pos.y || o.y > e.pos.y + e.height) continue;
    } else {
      const ta = (e.pos.y - o.y) / d.y, tb = (e.pos.y + e.height - o.y) / d.y;
      y0 = Math.min(ta, tb);
      y1 = Math.max(ta, tb);
    }
    const enter = Math.max(t0, y0, 0);
    const exit = Math.min(t1, y1);
    if (enter <= exit && enter < bestT) {
      bestT = enter;
      best = e.id;
    }
  }
  return best;
}
