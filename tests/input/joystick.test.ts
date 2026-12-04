import { describe, expect, it } from 'vitest';
import { Joystick } from '../../src/input/joystick';

describe('Joystick', () => {
  it('reports up as +z', () => {
    const j = new Joystick();
    j.start(100, 300);
    j.move(100, 244);
    expect(j.value.x).toBeCloseTo(0);
    expect(j.value.z).toBeCloseTo(1);
  });
  it('ignores movement inside the dead zone', () => {
    const j = new Joystick();
    j.start(100, 300);
    j.move(100, 293); // 7 px: inside 0.14 x 52 px
    expect(j.value).toEqual({ x: 0, z: 0 });
  });
  it('clamps to length 1', () => {
    const j = new Joystick();
    j.start(100, 300);
    j.move(300, 300);
    expect(j.value.x).toBeCloseTo(1);
    expect(j.value.z).toBeCloseTo(0);
    j.move(300, 100);
    expect(Math.hypot(j.value.x, j.value.z)).toBeCloseTo(1);
  });
  it('scales linearly between dead zone and full deflection', () => {
    const j = new Joystick();
    j.start(0, 0);
    j.move(26, 0);
    expect(j.value.x).toBeCloseTo(0.5);
  });
  it('is zero after end() and before start()', () => {
    const j = new Joystick();
    expect(j.value).toEqual({ x: 0, z: 0 });
    j.start(100, 300);
    j.move(200, 300);
    j.end();
    expect(j.value).toEqual({ x: 0, z: 0 });
    expect(j.active).toBe(false);
  });
});
