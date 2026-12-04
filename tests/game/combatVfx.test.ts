import { Vector3 } from 'three';
import { describe, expect, it } from 'vitest';
import { createCombatVfx } from '../../src/game/combatVfx';
import type { HeightField } from '../../src/scenes/heightField';

function countingFloor(): HeightField & { calls: number } {
  const f = { calls: 0, heightAt: (x: number, z: number) => { f.calls++; return 0.1 * x + 0.05 * z; } };
  return f as unknown as HeightField & { calls: number };
}
const visible = (vfx: ReturnType<typeof createCombatVfx>, name: string) => vfx.root.getObjectByName(name)!.visible;

describe('combat VFX', () => {
  it('a telegraph cone is draped once per wind-up, re-draped only when its enemy moved, and dropped when not refreshed', () => {
    const floor = countingFloor();
    const vfx = createCombatVfx(floor);
    const hero = new Vector3();
    vfx.update(1, hero);
    floor.calls = 0;
    vfx.telegraph(5, 2, 3, 0.5, 2.6, 2.0, 0.1);
    const perDrape = floor.calls;
    expect(perDrape).toBeGreaterThan(100);
    vfx.update(1.05, hero);
    vfx.telegraph(5, 2.03, 3.02, 0.5, 2.6, 2.0, 0.4); // 3.6 cm: same place
    expect(floor.calls).toBe(perDrape);
    const cone = vfx.root.children.find((o) => o.name.startsWith('Telegraph_') && o.visible)!;
    expect(cone.position.x).toBeCloseTo(2);
    expect(cone.rotation.y).toBeCloseTo(0.5);
    vfx.update(1.1, hero);
    vfx.telegraph(5, 2.2, 3, 0.5, 2.6, 2.0, 0.7);
    expect(floor.calls).toBe(2 * perDrape);
    vfx.update(1.15, hero); // enemy 5 no longer winds up: its cone goes
    vfx.update(1.2, hero);
    expect(vfx.root.children.filter((o) => o.name.startsWith('Telegraph_') && o.visible)).toHaveLength(0);
    // ten enemies at once all get a cone
    for (let id = 0; id < 10; id++) vfx.telegraph(id, id, 0, 0, 2, 2, 0.5);
    expect(vfx.root.children.filter((o) => o.name.startsWith('Telegraph_') && o.visible)).toHaveLength(10);
    vfx.telegraph(3, 3, 0, 0, 2, 2, null);
    expect(vfx.root.children.filter((o) => o.name.startsWith('Telegraph_') && o.visible)).toHaveLength(9);
    vfx.dispose();
  });

  it('slashes come from a pool and hide after their short life', () => {
    const vfx = createCombatVfx(countingFloor());
    const hero = new Vector3();
    vfx.update(2, hero);
    for (let i = 0; i < 5; i++) vfx.slash(0, 0, 0, 1.75, 2.6, i % 3, 0.05);
    vfx.update(2.1, hero);
    expect(vfx.root.children.filter((o) => o.children[0]?.name.startsWith('Slash_') && o.visible).length).toBe(3);
    vfx.update(2.5, hero);
    expect(vfx.root.children.filter((o) => o.children[0]?.name.startsWith('Slash_') && o.visible).length).toBe(0);
    vfx.dispose();
  });

  it('reset() stops sparks, slashes, cones, glaive, whirl, dash, aura, slam, potion and the light', () => {
    const vfx = createCombatVfx(countingFloor());
    const hero = new Vector3();
    vfx.update(10, hero);
    vfx.sparks(0, 1, 0, 1, 0, 'crit');
    vfx.slash(0, 0, 0, 1.75, 2.6, 0, 0);
    vfx.telegraph(1, 1, 1, 0, 2, 2, 0.5);
    vfx.glaiveStart(7, 0, 0);
    vfx.whirl(1);
    vfx.dashStart(0, 0);
    vfx.aura(1);
    vfx.slam(0, 0);
    vfx.potion();
    vfx.update(10.05, hero);
    for (const name of ['HitSparks', 'ThrownGlaive', 'Whirl', 'DashGhosts', 'DemonFlames', 'SlamRing', 'PotionSparks']) {
      expect(visible(vfx, name), name).toBe(true);
    }
    expect(vfx.light.intensity).toBeGreaterThan(0);
    vfx.reset();
    vfx.update(10.1, hero);
    expect(vfx.light.intensity).toBe(0);
    vfx.root.traverse((o) => {
      if (o !== vfx.light && o !== vfx.root && o.parent === vfx.root) expect(o.visible, o.name || o.children[0]?.name).toBe(false);
    });
    vfx.dispose();
  });

  it('the glaive spins, and its trail restarts at a bounce', () => {
    const vfx = createCombatVfx({ heightAt: () => 0 } as unknown as HeightField);
    const glaive = vfx.root.getObjectByName('ThrownGlaive')!;
    const hero = new Vector3();
    vfx.update(1, hero);
    vfx.glaiveStart(3, 0, 0);
    vfx.glaiveAt(3, 2, 0);
    vfx.update(1.05, hero);
    const spin = glaive.rotation.y;
    vfx.glaiveAt(3, 4, 0);
    vfx.update(1.1, hero);
    expect(glaive.rotation.y).toBeGreaterThan(spin);
    expect(glaive.position.x).toBeCloseTo(4);
    expect(glaive.position.y).toBeGreaterThan(0.8);
    vfx.glaiveAt(3, 4, 2); // bounced: now flying towards +z
    vfx.glaiveEnd(3);
    vfx.update(1.15, hero);
    expect(glaive.visible).toBe(false);
    vfx.dispose();
  });
});
