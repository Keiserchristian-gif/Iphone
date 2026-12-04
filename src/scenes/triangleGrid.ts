import type { Vec3 } from '../render/thirdPersonCamera';

/** A triangle found under a point: its vertex indices and barycentric weights. */
export interface TriangleHit {
  a: number;
  b: number;
  c: number;
  wa: number;
  wb: number;
  wc: number;
}

/**
 * Triangles of a mesh (world-space positions) sorted into square x/z cells, so that the few near a point
 * or a short segment can be tested without walking the whole mesh. Pure TypeScript.
 */
export class TriangleGrid {
  private stamp = 0;
  private readonly seen: Uint32Array;

  private constructor(
    private readonly positions: ArrayLike<number>,
    private readonly index: ArrayLike<number>,
    private readonly cell: number,
    private readonly minX: number,
    private readonly minZ: number,
    private readonly cols: number,
    private readonly rows: number,
    /** Triangle numbers per cell: cell i holds `items[starts[i] .. starts[i + 1])`. */
    private readonly starts: Uint32Array,
    private readonly items: Uint32Array,
  ) {
    this.seen = new Uint32Array(index.length / 3);
  }

  /** `positions`: x, y, z per vertex (world space); `index`: three vertex numbers per triangle. */
  static build(positions: ArrayLike<number>, index: ArrayLike<number>, cell: number): TriangleGrid {
    let minX = Infinity, maxX = -Infinity, minZ = Infinity, maxZ = -Infinity;
    for (let i = 0; i < positions.length; i += 3) {
      minX = Math.min(minX, positions[i]);
      maxX = Math.max(maxX, positions[i]);
      minZ = Math.min(minZ, positions[i + 2]);
      maxZ = Math.max(maxZ, positions[i + 2]);
    }
    if (!(minX <= maxX)) minX = maxX = minZ = maxZ = 0;
    const cols = Math.max(1, Math.ceil((maxX - minX) / cell) + 1);
    const rows = Math.max(1, Math.ceil((maxZ - minZ) / cell) + 1);
    const triangles = index.length / 3;
    const range = (t: number) => {
      let x0 = Infinity, x1 = -Infinity, z0 = Infinity, z1 = -Infinity;
      for (let k = 0; k < 3; k++) {
        const v = index[t * 3 + k] * 3;
        x0 = Math.min(x0, positions[v]);
        x1 = Math.max(x1, positions[v]);
        z0 = Math.min(z0, positions[v + 2]);
        z1 = Math.max(z1, positions[v + 2]);
      }
      return [
        Math.floor((x0 - minX) / cell), Math.floor((x1 - minX) / cell),
        Math.floor((z0 - minZ) / cell), Math.floor((z1 - minZ) / cell),
      ];
    };
    const counts = new Uint32Array(cols * rows + 1);
    for (let t = 0; t < triangles; t++) {
      const [c0, c1, r0, r1] = range(t);
      for (let r = r0; r <= r1; r++) for (let c = c0; c <= c1; c++) counts[r * cols + c]++;
    }
    const starts = new Uint32Array(cols * rows + 1);
    for (let i = 0; i < cols * rows; i++) starts[i + 1] = starts[i] + counts[i];
    const fill = starts.slice(0, cols * rows);
    const items = new Uint32Array(starts[cols * rows]);
    for (let t = 0; t < triangles; t++) {
      const [c0, c1, r0, r1] = range(t);
      for (let r = r0; r <= r1; r++) for (let c = c0; c <= c1; c++) items[fill[r * cols + c]++] = t;
    }
    return new TriangleGrid(positions, index, cell, minX, minZ, cols, rows, starts, items);
  }

  /** The triangle whose x/z projection contains (x, z) (the first one found), or null. */
  triangleAt(x: number, z: number): TriangleHit | null {
    const c = Math.floor((x - this.minX) / this.cell), r = Math.floor((z - this.minZ) / this.cell);
    if (c < 0 || r < 0 || c >= this.cols || r >= this.rows) return null;
    const p = this.positions, idx = this.index;
    const cellIndex = r * this.cols + c;
    for (let i = this.starts[cellIndex]; i < this.starts[cellIndex + 1]; i++) {
      const t = this.items[i];
      const a = idx[t * 3], b = idx[t * 3 + 1], cc = idx[t * 3 + 2];
      const ax = p[a * 3], az = p[a * 3 + 2];
      const bx = p[b * 3], bz = p[b * 3 + 2];
      const cx = p[cc * 3], cz = p[cc * 3 + 2];
      const det = (bz - cz) * (ax - cx) + (cx - bx) * (az - cz);
      if (Math.abs(det) < 1e-12) continue;
      const wa = ((bz - cz) * (x - cx) + (cx - bx) * (z - cz)) / det;
      const wb = ((cz - az) * (x - cx) + (ax - cx) * (z - cz)) / det;
      const wc = 1 - wa - wb;
      if (wa < 0 || wb < 0 || wc < 0) continue;
      return { a, b, c: cc, wa, wb, wc };
    }
    return null;
  }

  /** Distance from `from` to the first triangle the segment `from` → `to` crosses (either side), or null. */
  raycast(from: Vec3, to: Vec3): number | null {
    const dx = to.x - from.x, dy = to.y - from.y, dz = to.z - from.z;
    const length = Math.hypot(dx, dy, dz);
    if (length < 1e-9) return null;
    const c0 = Math.max(0, Math.floor((Math.min(from.x, to.x) - this.minX) / this.cell));
    const c1 = Math.min(this.cols - 1, Math.floor((Math.max(from.x, to.x) - this.minX) / this.cell));
    const r0 = Math.max(0, Math.floor((Math.min(from.z, to.z) - this.minZ) / this.cell));
    const r1 = Math.min(this.rows - 1, Math.floor((Math.max(from.z, to.z) - this.minZ) / this.cell));
    if (c0 > c1 || r0 > r1) return null;
    if (++this.stamp === 0xffffffff) {
      this.seen.fill(0);
      this.stamp = 1;
    }
    const p = this.positions, idx = this.index;
    let best = Infinity;
    for (let r = r0; r <= r1; r++) {
      for (let c = c0; c <= c1; c++) {
        const cellIndex = r * this.cols + c;
        for (let i = this.starts[cellIndex]; i < this.starts[cellIndex + 1]; i++) {
          const t = this.items[i];
          if (this.seen[t] === this.stamp) continue;
          this.seen[t] = this.stamp;
          // Möller–Trumbore, both faces, segment parameter s in [0, 1].
          const a = idx[t * 3] * 3, b = idx[t * 3 + 1] * 3, v = idx[t * 3 + 2] * 3;
          const e1x = p[b] - p[a], e1y = p[b + 1] - p[a + 1], e1z = p[b + 2] - p[a + 2];
          const e2x = p[v] - p[a], e2y = p[v + 1] - p[a + 1], e2z = p[v + 2] - p[a + 2];
          const px = dy * e2z - dz * e2y, py = dz * e2x - dx * e2z, pz = dx * e2y - dy * e2x;
          const det = e1x * px + e1y * py + e1z * pz;
          if (Math.abs(det) < 1e-12) continue;
          const inv = 1 / det;
          const tx = from.x - p[a], ty = from.y - p[a + 1], tz = from.z - p[a + 2];
          const u = (tx * px + ty * py + tz * pz) * inv;
          if (u < 0 || u > 1) continue;
          const qx = ty * e1z - tz * e1y, qy = tz * e1x - tx * e1z, qz = tx * e1y - ty * e1x;
          const w = (dx * qx + dy * qy + dz * qz) * inv;
          if (w < 0 || u + w > 1) continue;
          const s = (e2x * qx + e2y * qy + e2z * qz) * inv;
          if (s >= 0 && s <= 1 && s < best) best = s;
        }
      }
    }
    return best === Infinity ? null : best * length;
  }
}
