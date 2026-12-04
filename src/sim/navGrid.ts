/**
 * Walkable grid of the grotto for the simulation. Pure TypeScript: no three.js here.
 *
 * Frame: three.js / glTF world x/z (Blender (x, y, z) -> glTF (x, z, -y)). Cell (ix, iz) covers
 * x in [originX + ix*cell, +cell), z in [originZ + iz*cell, +cell); rows run along +z.
 */

export type Vec2 = { x: number; z: number };

/** Committed JSON (tools/blender/build_grotto_nav.py). `walkable`: base64, 1 bit per cell,
 *  row-major from originZ, bit i = (byte i >> 3) >> (i & 7), 1 = walkable. */
export type NavJson = {
  version: 1;
  originX: number;
  originZ: number;
  cell: number;
  width: number;
  height: number;
  walkable: string;
  /** glTF world coordinates; yaw about +Y, facing = (sin yaw, cos yaw) in (x, z). */
  heroSpawn: { x: number; z: number; yaw: number };
  /** Ordered by the numeric EnemySpawn_ suffix. */
  enemySpawns: Vec2[];
};

const EPS = 1e-9;

export class NavGrid {
  heroSpawn: { x: number; z: number; yaw: number } | null = null;
  enemySpawns: Vec2[] = [];

  private readonly erodedCache = new Map<number, Uint8Array>();
  private components: Int32Array | null = null;

  private constructor(
    readonly originX: number,
    readonly originZ: number,
    readonly cell: number,
    readonly width: number,
    readonly height: number,
    private readonly cells: Uint8Array,
  ) {}

  /** Build from one value per cell (non-zero = walkable), row-major from originZ. */
  static fromCells(
    originX: number, originZ: number, cell: number, width: number, height: number, cells: ArrayLike<number>,
  ): NavGrid {
    if (cells.length !== width * height) throw new Error('NavGrid: cells length != width * height');
    const c = new Uint8Array(width * height);
    for (let i = 0; i < c.length; i++) c[i] = cells[i] ? 1 : 0;
    return new NavGrid(originX, originZ, cell, width, height, c);
  }

  static fromJson(j: NavJson): NavGrid {
    if ((j.version as number) !== 1) throw new Error(`NavGrid: unsupported version ${j.version}`);
    const bin = atob(j.walkable);
    const n = j.width * j.height;
    if (bin.length * 8 < n) throw new Error('NavGrid: walkable bitfield too short');
    const cells = new Uint8Array(n);
    for (let i = 0; i < n; i++) cells[i] = (bin.charCodeAt(i >> 3) >> (i & 7)) & 1;
    const g = new NavGrid(j.originX, j.originZ, j.cell, j.width, j.height, cells);
    g.heroSpawn = j.heroSpawn ? { ...j.heroSpawn } : null;
    g.enemySpawns = (j.enemySpawns ?? []).map((p) => ({ x: p.x, z: p.z }));
    return g;
  }

  private isCell(ix: number, iz: number): boolean {
    return ix >= 0 && iz >= 0 && ix < this.width && iz < this.height && this.cells[iz * this.width + ix] === 1;
  }

  private ix(x: number): number { return Math.floor((x - this.originX) / this.cell); }
  private iz(z: number): number { return Math.floor((z - this.originZ) / this.cell); }
  private cx(ix: number): number { return this.originX + (ix + 0.5) * this.cell; }
  private cz(iz: number): number { return this.originZ + (iz + 0.5) * this.cell; }

  /** Point test: is (x, z) inside a walkable cell? False outside the grid. */
  walkable(x: number, z: number): boolean {
    if (!Number.isFinite(x) || !Number.isFinite(z)) return false;
    return this.isCell(this.ix(x), this.iz(z));
  }

  /** Can a disc of `radius` stand at (x, z)? True when no blocked cell (or area outside the grid)
   *  lies closer than `radius`. */
  private fits(x: number, z: number, radius: number): boolean {
    const c = this.cell;
    const x0 = this.ix(x - radius), x1 = this.ix(x + radius);
    const z0 = this.iz(z - radius), z1 = this.iz(z + radius);
    const r2 = radius * radius - EPS;
    for (let iz = z0; iz <= z1; iz++) {
      const lz = this.originZ + iz * c;
      const dz = z < lz ? lz - z : z > lz + c ? z - lz - c : 0;
      for (let ix = x0; ix <= x1; ix++) {
        if (this.isCell(ix, iz)) continue;
        const lx = this.originX + ix * c;
        const dx = x < lx ? lx - x : x > lx + c ? x - lx - c : 0;
        if (dx * dx + dz * dz < r2) return false;
      }
    }
    return true;
  }

  /** Smallest distance from (x, z) to a blocked cell or the grid edge, capped at `radius`. */
  private clearance(x: number, z: number, radius: number): number {
    const c = this.cell;
    const x0 = this.ix(x - radius), x1 = this.ix(x + radius);
    const z0 = this.iz(z - radius), z1 = this.iz(z + radius);
    let best2 = radius * radius;
    for (let iz = z0; iz <= z1; iz++) {
      const lz = this.originZ + iz * c;
      const dz = z < lz ? lz - z : z > lz + c ? z - lz - c : 0;
      for (let ix = x0; ix <= x1; ix++) {
        if (this.isCell(ix, iz)) continue;
        const lx = this.originX + ix * c;
        const dx = x < lx ? lx - x : x > lx + c ? x - lx - c : 0;
        best2 = Math.min(best2, dx * dx + dz * dz);
      }
    }
    return Math.sqrt(best2);
  }

  /** Can a disc of `radius` stand at `p`? (walkable, and no blocked cell closer than `radius`.) */
  canStand(p: Vec2, radius: number): boolean {
    return this.walkable(p.x, p.z) && this.fits(p.x, p.z, radius);
  }

  /** Furthest point along from -> to (as a fraction t) that is acceptable: the disc fits, or, when the
   *  start itself does not fit, clearance does not drop below the start's (so an entity squeezed
   *  against a wall can still move away or along it). Points must stay on walkable cells. */
  private sweep(from: Vec2, to: Vec2, radius: number): number {
    const len = Math.hypot(to.x - from.x, to.z - from.z);
    if (len < 1e-12) return 1;
    const startC = this.clearance(from.x, from.z, radius);
    const need = startC >= radius - 1e-9 ? radius : startC - 1e-6;
    const ok = (t: number) => {
      const x = from.x + (to.x - from.x) * t, z = from.z + (to.z - from.z) * t;
      return this.walkable(x, z) && this.clearance(x, z, radius) >= need - 1e-9;
    };
    const step = this.cell / 4;
    const n = Math.max(1, Math.ceil(len / step));
    let good = 0;
    for (let i = 1; i <= n; i++) {
      const t = i / n;
      if (!ok(t)) {
        let lo = good, hi = t;
        for (let k = 0; k < 14; k++) {
          const m = (lo + hi) / 2;
          if (ok(m)) lo = m; else hi = m;
        }
        return lo;
      }
      good = t;
    }
    return 1;
  }

  /** Move a disc of `radius` from `from` towards `to`, stopping at walls and sliding along them
   *  (x first, then z, over the remaining displacement). */
  clampMove(from: Vec2, to: Vec2, radius: number): Vec2 {
    const t = this.sweep(from, to, radius);
    if (t >= 1) return { x: to.x, z: to.z };
    let p: Vec2 = { x: from.x + (to.x - from.x) * t, z: from.z + (to.z - from.z) * t };
    const remX = to.x - p.x, remZ = to.z - p.z;
    // slide along the larger remaining component first
    const axes: Array<'x' | 'z'> = Math.abs(remX) >= Math.abs(remZ) ? ['x', 'z'] : ['z', 'x'];
    for (const a of axes) {
      const target = a === 'x' ? { x: p.x + remX, z: p.z } : { x: p.x, z: p.z + remZ };
      const s = this.sweep(p, target, radius);
      p = { x: p.x + (target.x - p.x) * s, z: p.z + (target.z - p.z) * s };
    }
    return p;
  }

  /** Nearest walkable point: `p` itself when a disc of `radius` (default 0) can stand there, else the
   *  centre of the nearest walkable cell where it can. */
  nearestWalkable(p: Vec2, radius = 0): Vec2 {
    if (this.canStand(p, radius)) return { x: p.x, z: p.z };
    const e = radius > 0 ? this.eroded(radius) : null;
    const c = this.nearestCell(p, (ix, iz) => (e ? e[iz * this.width + ix] === 1 : this.isCell(ix, iz)), Infinity);
    return c ? { x: this.cx(c.ix), z: this.cz(c.iz) } : { x: p.x, z: p.z };
  }

  private nearestCell(
    p: Vec2, ok: (ix: number, iz: number) => boolean, maxRings: number,
  ): { ix: number; iz: number } | null {
    const bx = Math.min(this.width - 1, Math.max(0, this.ix(p.x)));
    const bz = Math.min(this.height - 1, Math.max(0, this.iz(p.z)));
    const maxR = Math.min(maxRings, Math.max(this.width, this.height));
    let best: { ix: number; iz: number } | null = null;
    let bestD = Infinity;
    for (let r = 0; r <= maxR; r++) {
      // every cell on ring r is at least (r - 1) cells from p, so stop once that beats the best
      if (best && (r - 1) * this.cell > bestD) break;
      for (let dz = -r; dz <= r; dz++) {
        for (let dx = -r; dx <= r; dx++) {
          if (Math.max(Math.abs(dx), Math.abs(dz)) !== r) continue;
          const ix = bx + dx, iz = bz + dz;
          if (ix < 0 || iz < 0 || ix >= this.width || iz >= this.height || !ok(ix, iz)) continue;
          const d = Math.hypot(this.cx(ix) - p.x, this.cz(iz) - p.z);
          if (d < bestD) { bestD = d; best = { ix, iz }; }
        }
      }
    }
    return best;
  }

  /** Cells where a disc of `radius` centred on the cell centre fits. */
  private eroded(radius: number): Uint8Array {
    let e = this.erodedCache.get(radius);
    if (!e) {
      e = new Uint8Array(this.width * this.height);
      for (let iz = 0; iz < this.height; iz++)
        for (let ix = 0; ix < this.width; ix++)
          if (this.isCell(ix, iz) && this.fits(this.cx(ix), this.cz(iz), radius)) e[iz * this.width + ix] = 1;
      this.erodedCache.set(radius, e);
    }
    return e;
  }

  /** 4-connected components of the raw walkable cells (0 = blocked). */
  private componentOf(ix: number, iz: number): number {
    if (!this.components) {
      const w = this.width, h = this.height;
      const comp = new Int32Array(w * h);
      let next = 0;
      const stack: number[] = [];
      for (let s = 0; s < w * h; s++) {
        if (this.cells[s] !== 1 || comp[s]) continue;
        comp[s] = ++next;
        stack.push(s);
        while (stack.length) {
          const i = stack.pop()!;
          const x = i % w, z = (i / w) | 0;
          const nb = [x > 0 ? i - 1 : -1, x < w - 1 ? i + 1 : -1, z > 0 ? i - w : -1, z < h - 1 ? i + w : -1];
          for (const n of nb) if (n >= 0 && this.cells[n] === 1 && !comp[n]) { comp[n] = next; stack.push(n); }
        }
      }
      this.components = comp;
    }
    return this.components[iz * this.width + ix];
  }

  /**
   * Path for a disc of `radius` from `from` to `to`, smoothed by line-of-sight. The result excludes
   * `from` and ends at `to` when a disc fits there, else at `nearestWalkable(to, radius)`. A start that does
   * not fit is walked out of towards the nearest fitting cell. Null when the start is not on a walkable
   * cell, the goal lies in a different walkable region, or the radius does not fit through.
   */
  findPath(from: Vec2, to: Vec2, radius: number): Vec2[] | null {
    if (!this.walkable(from.x, from.z)) return null;
    const fromCell = { ix: this.ix(from.x), iz: this.iz(from.z) };
    const comp = this.componentOf(fromCell.ix, fromCell.iz);
    const e = this.eroded(radius);
    const okCell = (ix: number, iz: number) => e[iz * this.width + ix] === 1 && this.componentOf(ix, iz) === comp;

    const raw = this.nearestWalkable(to);
    if (this.componentOf(this.ix(raw.x), this.iz(raw.z)) !== comp) return null;

    // goal: `to` itself when a disc fits there (and it is in our region), else the nearest fitting cell centre
    let goal: Vec2;
    if (this.canStand(to, radius) && this.componentOf(this.ix(to.x), this.iz(to.z)) === comp) {
      goal = { x: to.x, z: to.z };
    } else {
      const gc = this.nearestCell(to, okCell, Infinity);
      if (!gc) return null;
      goal = { x: this.cx(gc.ix), z: this.cz(gc.iz) };
    }
    if (this.sweep(from, goal, radius) >= 1) return [goal];

    // a goal that fits off its cell centre (next to a wall) is walked into from the nearest fitting cell
    let goalCell: { ix: number; iz: number } | null = { ix: this.ix(goal.x), iz: this.iz(goal.z) };
    if (!okCell(goalCell.ix, goalCell.iz)) goalCell = this.nearestCell(goal, okCell, Infinity);
    if (!goalCell) return null;
    const s = okCell(fromCell.ix, fromCell.iz) ? fromCell : this.nearestCell(from, okCell, Infinity);
    if (!s) return null;
    const cells = this.astar(s, goalCell, e);
    if (!cells) return null;

    const pts: Vec2[] = [{ x: from.x, z: from.z }, ...cells.map((c) => ({ x: this.cx(c.ix), z: this.cz(c.iz) })), goal];
    const out: Vec2[] = [];
    let i = 0;
    while (i < pts.length - 1) {
      let j = pts.length - 1;
      while (j > i + 1 && this.sweep(pts[i], pts[j], radius) < 1) j--;
      out.push(pts[j]);
      i = j;
    }
    return out;
  }

  /** A* scratch, reused across searches. Entries are valid only where `stamp[i] === gen` (g score and
   *  predecessor) or `closedStamp[i] === gen` (closed), so a search costs no per-call allocation or clearing. */
  private scratch: {
    g: Float64Array; prev: Int32Array; stamp: Uint32Array; closedStamp: Uint32Array; gen: number;
    heapF: number[]; heapI: number[];
  } | null = null;

  private astar(
    s: { ix: number; iz: number }, g: { ix: number; iz: number }, e: Uint8Array,
  ): Array<{ ix: number; iz: number }> | null {
    const w = this.width, h = this.height;
    const n = w * h;
    let sc = this.scratch;
    if (!sc) {
      sc = this.scratch = {
        g: new Float64Array(n), prev: new Int32Array(n), stamp: new Uint32Array(n), closedStamp: new Uint32Array(n),
        gen: 0, heapF: [], heapI: [],
      };
    }
    if (sc.gen >= 0xffffffff) { sc.stamp.fill(0); sc.closedStamp.fill(0); sc.gen = 0; }
    const gen = ++sc.gen;
    const { g: gScore, prev, stamp, closedStamp, heapF, heapI } = sc;
    let size = 0;
    const gOf = (i: number) => (stamp[i] === gen ? gScore[i] : Infinity);
    const push = (f: number, i: number) => {
      let k = size++;
      while (k > 0) {
        const p = (k - 1) >> 1;
        if (heapF[p] <= f) break;
        heapF[k] = heapF[p]; heapI[k] = heapI[p];
        k = p;
      }
      heapF[k] = f; heapI[k] = i;
    };
    const pop = (): number => {
      const top = heapI[0];
      const lastF = heapF[--size], lastI = heapI[size];
      let k = 0;
      for (;;) {
        const l = 2 * k + 1, r = l + 1;
        let m = -1, mf = lastF;
        if (l < size && heapF[l] < mf) { m = l; mf = heapF[l]; }
        if (r < size && heapF[r] < mf) { m = r; mf = heapF[r]; }
        if (m < 0) break;
        heapF[k] = heapF[m]; heapI[k] = heapI[m];
        k = m;
      }
      if (size > 0) { heapF[k] = lastF; heapI[k] = lastI; }
      return top;
    };
    const hF = (i: number) => {
      const dx = Math.abs((i % w) - g.ix), dz = Math.abs(((i / w) | 0) - g.iz);
      return Math.max(dx, dz) + (Math.SQRT2 - 1) * Math.min(dx, dz);
    };
    const start = s.iz * w + s.ix, goal = g.iz * w + g.ix;
    gScore[start] = 0;
    prev[start] = -1;
    stamp[start] = gen;
    push(hF(start), start);
    while (size > 0) {
      const i = pop();
      if (closedStamp[i] === gen) continue;
      closedStamp[i] = gen;
      if (i === goal) {
        const path: Array<{ ix: number; iz: number }> = [];
        for (let k = i; k !== -1; k = prev[k]) path.push({ ix: k % w, iz: (k / w) | 0 });
        return path.reverse();
      }
      const x = i % w, z = (i / w) | 0;
      const gi = gScore[i];
      for (let dz = -1; dz <= 1; dz++) {
        for (let dx = -1; dx <= 1; dx++) {
          if (!dx && !dz) continue;
          const nx = x + dx, nz = z + dz;
          if (nx < 0 || nz < 0 || nx >= w || nz >= h) continue;
          const nb = nz * w + nx;
          if (!e[nb] || closedStamp[nb] === gen) continue;
          if (dx && dz && (!e[z * w + nx] || !e[nz * w + x])) continue; // no corner cutting
          const ng = gi + (dx && dz ? Math.SQRT2 : 1);
          if (ng < gOf(nb)) { gScore[nb] = ng; prev[nb] = i; stamp[nb] = gen; push(ng + hF(nb), nb); }
        }
      }
    }
    return null;
  }
}
