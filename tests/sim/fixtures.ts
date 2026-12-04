import { NavGrid } from '../../src/sim/navGrid';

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
