import { describe, expect, it } from 'vitest';
import { World } from '../../src/sim/world';
import { selectTarget } from '../../src/sim/targeting';
import { testGrid } from './fixtures';

/** Hero at (-6, 6) facing +z. */
const setup = () => new World(testGrid(), 3, { pos: { x: -6, z: 6 }, yaw: 0 });
const enemy = (w: World, x: number, z: number) => w.addEntity('crab', { x, z }, { maxHp: 100, radius: 0.5 });

describe('selectTarget', () => {
  it('explicit live target within range wins over a nearer one in the cone', () => {
    const w = setup();
    enemy(w, -6, 7); // 1 m ahead
    const b = enemy(w, -6, 3); // 3 m behind
    w.heroState.target = b.id;
    expect(selectTarget(w, 5)).toBe(b.id);
  });

  it('explicit target out of range falls back to the cone', () => {
    const w = setup();
    const a = enemy(w, -6, 8);
    const b = enemy(w, -6, 0); // 6 m behind
    w.heroState.target = b.id;
    expect(selectTarget(w, 5)).toBe(a.id);
  });

  it('cone beats behind: an enemy 2 m ahead wins over one 1 m behind', () => {
    const w = setup();
    enemy(w, -6, 5); // behind
    const front = enemy(w, -6 + 1, 6 + 1.7); // ~30 deg off the facing, 1.97 m
    expect(selectTarget(w, 2.5)).toBe(front.id);
  });

  it('cone is 120 degrees: 70 degrees off the facing counts as outside', () => {
    const w = setup();
    const a = 70 * (Math.PI / 180);
    enemy(w, -6 + Math.sin(a) * 1.5, 6 + Math.cos(a) * 1.5); // 1.5 m, outside the cone
    const inCone = enemy(w, -6 + Math.sin(0.9) * 2, 6 + Math.cos(0.9) * 2); // ~52 deg, 2 m
    expect(selectTarget(w, 2.5)).toBe(inCone.id);
  });

  it('nearest within range when nothing is in the cone', () => {
    const w = setup();
    enemy(w, -6, 3.5); // 2.5 m behind
    const near = enemy(w, -7.5, 5); // ~1.8 m behind-left
    expect(selectTarget(w, 2.5)).toBe(near.id);
  });

  it('nothing in range -> null', () => {
    const w = setup();
    enemy(w, -6, 9);
    expect(selectTarget(w, 2.5)).toBeNull();
  });

  it('dead target ignored (explicit and candidates); the hero is never a target', () => {
    const w = setup();
    const dead = enemy(w, -6, 7);
    dead.alive = false;
    w.heroState.target = dead.id;
    expect(selectTarget(w, 2.5)).toBeNull();
    const live = enemy(w, -6, 8);
    expect(selectTarget(w, 2.5)).toBe(live.id);
  });

  it('rotating the hero changes the cone', () => {
    const w = setup();
    const ahead = enemy(w, -6, 8);
    const right = enemy(w, -4.2, 6);
    expect(selectTarget(w, 2.5)).toBe(ahead.id);
    w.hero.yaw = Math.PI / 2; // facing +x
    expect(selectTarget(w, 2.5)).toBe(right.id);
  });
});
