import { NavGrid, type NavJson } from '../../src/sim/navGrid';
import { TICK, type Command, type SimEvent } from '../../src/sim/types';
import type { World } from '../../src/sim/world';
import grottoNavJson from '../../src/data/nav/grotto_nav.json';

/** Shared nav-grid fixture: 20 m x 20 m, cell 0.5, origin (-10, -10), 40 x 40 cells. */
export const GRID_ORIGIN = -10;
export const GRID_CELL = 0.5;
export const GRID_CELLS = 40;
/** Blocked block: x in [-1, 1), z in [-2, 2). */
export const BLOCK_MIN_X = -1;
export const BLOCK_MAX_X = 1;
export const BLOCK_MIN_Z = -2;
export const BLOCK_MAX_Z = 2;
/** Walkable pocket x, z in [6, 8), enclosed by a one-cell-thick blocked ring. */
export const POCKET_MIN = 6;
export const POCKET_MAX = 8;

export function testGrid(): NavGrid {
  const n = GRID_CELLS;
  const cells = new Uint8Array(n * n).fill(1);
  const idx = (v: number) => Math.round((v - GRID_ORIGIN) / GRID_CELL);
  const block = (x0: number, x1: number, z0: number, z1: number) => {
    for (let iz = idx(z0); iz < idx(z1); iz++) for (let ix = idx(x0); ix < idx(x1); ix++) cells[iz * n + ix] = 0;
  };
  block(BLOCK_MIN_X, BLOCK_MAX_X, BLOCK_MIN_Z, BLOCK_MAX_Z);
  block(POCKET_MIN - GRID_CELL, POCKET_MAX + GRID_CELL, POCKET_MIN - GRID_CELL, POCKET_MAX + GRID_CELL);
  for (let iz = idx(POCKET_MIN); iz < idx(POCKET_MAX); iz++)
    for (let ix = idx(POCKET_MIN); ix < idx(POCKET_MAX); ix++) cells[iz * n + ix] = 1;
  return NavGrid.fromCells(GRID_ORIGIN, GRID_ORIGIN, GRID_CELL, n, n, cells);
}

export const idle = (o: Partial<Command> = {}): Command => ({ move: { x: 0, z: 0 }, cameraYaw: 0, attack: false, ability: null, ...o });
export const ticksFor = (s: number) => Math.ceil(s / TICK - 1e-6);

/** Steps `ticks` times with `first` on the first tick and `rest` afterwards; returns all events with their time. */
export function run(w: World, ticks: number, first: Command = idle(), rest: Command = idle()): Array<SimEvent & { t: number }> {
  const out: Array<SimEvent & { t: number }> = [];
  for (let i = 0; i < ticks; i++) {
    w.step(i === 0 ? first : rest);
    for (const e of w.events) out.push({ ...e, t: w.time });
  }
  return out;
}

export const GROTTO_JSON = grottoNavJson as NavJson;
/** The committed grotto grid (with heroSpawn and enemySpawns). */
export function grottoGrid(): NavGrid {
  return NavGrid.fromJson(GROTTO_JSON);
}
