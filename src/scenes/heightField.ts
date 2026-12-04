import type { Vec3 } from '../render/thirdPersonCamera';

/**
 * Height of the cave floor on a regular x/z grid, built from the floor mesh's vertices. Used to put
 * figures and decals on the ground and to tell the water shader how deep a pool is.
 */
export class HeightField {
  private constructor(
    readonly originX: number,
    readonly originZ: number,
    readonly cell: number,
    readonly width: number,
    readonly height: number,
    private readonly values: Float32Array,
  ) {}

  /** `positions` are world-space x, y, z triples; `cell` should be about the mesh's vertex spacing. */
  static fromPositions(positions: ArrayLike<number>, cell: number): HeightField {
    let minX = Infinity, maxX = -Infinity, minZ = Infinity, maxZ = -Infinity;
    for (let i = 0; i < positions.length; i += 3) {
      minX = Math.min(minX, positions[i]);
      maxX = Math.max(maxX, positions[i]);
      minZ = Math.min(minZ, positions[i + 2]);
      maxZ = Math.max(maxZ, positions[i + 2]);
    }
    const width = Math.round((maxX - minX) / cell) + 1;
    const height = Math.round((maxZ - minZ) / cell) + 1;
    const sum = new Float32Array(width * height);
    const count = new Uint16Array(width * height);
    for (let i = 0; i < positions.length; i += 3) {
      const c = Math.round((positions[i] - minX) / cell);
      const r = Math.round((positions[i + 2] - minZ) / cell);
      sum[r * width + c] += positions[i + 1];
      count[r * width + c]++;
    }
    const values = new Float32Array(width * height);
    let known = new Uint8Array(width * height);
    for (let i = 0; i < values.length; i++) {
      if (count[i] > 0) {
        values[i] = sum[i] / count[i];
        known[i] = 1;
      }
    }
    // Grow the known cells outwards until every hole has the mean of its known neighbours.
    for (let missing = known.indexOf(0) >= 0; missing; ) {
      missing = false;
      const next = known.slice();
      for (let r = 0; r < height; r++) {
        for (let c = 0; c < width; c++) {
          const i = r * width + c;
          if (known[i]) continue;
          let s = 0, n = 0;
          for (let dr = -1; dr <= 1; dr++) {
            for (let dc = -1; dc <= 1; dc++) {
              const rr = r + dr, cc = c + dc;
              if (rr < 0 || cc < 0 || rr >= height || cc >= width || !known[rr * width + cc]) continue;
              s += values[rr * width + cc];
              n++;
            }
          }
          if (n > 0) {
            values[i] = s / n;
            next[i] = 1;
          } else {
            missing = true;
          }
        }
      }
      known = next;
    }
    return new HeightField(minX, minZ, cell, width, height, values);
  }

  /** Bilinear floor height at a world position; clamped to the border outside the grid. */
  heightAt(x: number, z: number): number {
    const fx = Math.min(this.width - 1, Math.max(0, (x - this.originX) / this.cell));
    const fz = Math.min(this.height - 1, Math.max(0, (z - this.originZ) / this.cell));
    const c0 = Math.min(this.width - 2, Math.floor(fx));
    const r0 = Math.min(this.height - 2, Math.floor(fz));
    const tx = fx - c0, tz = fz - r0;
    const at = (r: number, c: number): number => this.values[r * this.width + c];
    const near = at(r0, c0) * (1 - tx) + at(r0, c0 + 1) * tx;
    const far = at(r0 + 1, c0) * (1 - tx) + at(r0 + 1, c0 + 1) * tx;
    return near * (1 - tz) + far * tz;
  }

  /** Unit normal of the floor (pointing up) from central differences one cell apart. */
  normalAt(x: number, z: number): Vec3 {
    const d = this.cell;
    const nx = this.heightAt(x - d, z) - this.heightAt(x + d, z);
    const nz = this.heightAt(x, z - d) - this.heightAt(x, z + d);
    const ny = 2 * d;
    const len = Math.hypot(nx, ny, nz);
    return { x: nx / len, y: ny / len, z: nz / len };
  }

  /** Heights as one byte per cell (row = z, column = x), for a texture: `min + byte / 255 * (max - min)`. */
  toBytes(): { data: Uint8Array; width: number; height: number; min: number; max: number } {
    let min = Infinity, max = -Infinity;
    for (const v of this.values) {
      min = Math.min(min, v);
      max = Math.max(max, v);
    }
    const span = max - min || 1;
    const data = new Uint8Array(this.values.length);
    for (let i = 0; i < data.length; i++) data[i] = Math.round(((this.values[i] - min) / span) * 255);
    return { data, width: this.width, height: this.height, min, max };
  }
}
