import { describe, expect, it } from 'vitest';
import { World } from '../../src/sim/world';
import { TICK, type Command } from '../../src/sim/types';
import { mulberry32 } from '../../src/sim/rng';
import { testGrid } from './fixtures';

const cmd = (x: number, z: number, cameraYaw = 0): Command => ({ move: { x, z }, cameraYaw, attack: false, ability: null });
const mk = () => new World(testGrid(), 1, { pos: { x: -6, z: 6 }, yaw: 0 });

describe('hero movement', () => {
  it('full stick up, cameraYaw 0 moves 5.3 m towards -z in 30 ticks', () => {
    const w = mk();
    for (let i = 0; i < 30; i++) w.step(cmd(0, 1));
    expect(w.hero.pos.z).toBeCloseTo(6 - 5.3, 1);
    expect(Math.abs(w.hero.pos.x + 6)).toBeLessThan(0.05);
  });
  it('cameraYaw pi/2 moves towards -x', () => {
    const w = new World(testGrid(), 1, { pos: { x: -2, z: 6 }, yaw: 0 });
    for (let i = 0; i < 30; i++) w.step(cmd(0, 1, Math.PI / 2));
    expect(w.hero.pos.x).toBeCloseTo(-2 - 5.3, 1);
    expect(Math.abs(w.hero.pos.z - 6)).toBeLessThan(0.05);
  });
  it('a non-finite cameraYaw counts as 0 (moving, dashing and ability presses keep the hero finite)', () => {
    for (const bad of [NaN, Infinity, -Infinity]) {
      const w = mk();
      for (let i = 0; i < 30; i++) w.step(cmd(0, 1, bad));
      expect(w.hero.pos.z).toBeCloseTo(6 - 5.3, 1);
      expect(Math.abs(w.hero.pos.x + 6)).toBeLessThan(0.05);
      w.step({ ...cmd(0, 1, bad), ability: 'dash' });
      for (let i = 0; i < 20; i++) w.step(cmd(0, 1, bad));
      expect(Number.isFinite(w.hero.pos.x) && Number.isFinite(w.hero.pos.z) && Number.isFinite(w.hero.yaw)).toBe(true);
    }
  });
  it('half stick moves 2.65 m', () => {
    const w = mk();
    for (let i = 0; i < 30; i++) w.step(cmd(0, 0.5));
    expect(w.hero.pos.z).toBeCloseTo(6 - 2.65, 1);
  });
  it('records prev state and clears events each step', () => {
    const w = mk();
    w.events.push({ type: 'cleared' });
    w.step(cmd(0, 1));
    expect(w.events).toEqual([]);
    expect(w.hero.prevPos).toEqual({ x: -6, z: 6 });
    expect(w.time).toBeCloseTo(TICK);
  });
  it('turns towards movement with exponential smoothing at 16/s (a 180° turn is 90 % done in ~0.14 s)', () => {
    const w = mk();
    w.step(cmd(1, 0)); // right: wants yaw pi/2 (facing +x)
    expect(w.hero.yaw).toBeCloseTo((Math.PI / 2) * (1 - Math.exp(-16 * TICK)), 5);
    for (let i = 0; i < 30; i++) w.step(cmd(1, 0));
    expect(w.hero.yaw).toBeCloseTo(Math.PI / 2, 3);
    const back = new World(testGrid(), 1, { pos: { x: -6, z: 6 }, yaw: 0.01 });
    for (let i = 0; i < 5; i++) back.step(cmd(0, 1)); // wants yaw pi (towards -z)
    expect(Math.abs(Math.abs(back.hero.yaw) - Math.PI)).toBeLessThan(0.1 * Math.PI + 0.02);
  });
  it('addEntity assigns fresh ids', () => {
    const w = mk();
    const c = w.addEntity('crab', { x: 2, z: 5 }, { maxHp: 10, radius: 0.5 });
    expect(c.id).not.toBe(w.hero.id);
    expect(c.hp).toBe(10);
    expect(w.entities.get(c.id)).toBe(c);
  });
  it('never stands on an unwalkable cell under random input', () => {
    const w = new World(testGrid(), 1, { pos: { x: -2, z: 0 }, yaw: 0 });
    const r = mulberry32(42);
    let c = cmd(0, 0);
    for (let i = 0; i < 300; i++) {
      if (i % 10 === 0) c = cmd(r() * 2 - 1, r() * 2 - 1, r() * 6);
      w.step(c);
      expect(w.nav.walkable(w.hero.pos.x, w.hero.pos.z)).toBe(true);
    }
  });
});
