import { Vector3 } from 'three';
import { describe, expect, it } from 'vitest';
import { createCombatVfx } from '../../src/game/combatVfx';
import type { HeightField } from '../../src/scenes/heightField';

function countingFloor(): HeightField & { calls: number } {
  const f = { calls: 0, heightAt: (x: number, z: number) => { f.calls++; return 0.1 * x + 0.05 * z; } };
  return f as unknown as HeightField & { calls: number };
}

describe('combat VFX', () => {
  it('the target ring is re-draped only when its target moved more than 5 cm (or the radius changed)', () => {
    const floor = countingFloor();
    const vfx = createCombatVfx(floor);
    const ring = vfx.root.getObjectByName('TargetRing')!;
    floor.calls = 0;
    vfx.setTarget(2, 3, 1.25);
    const perDrape = floor.calls;
    expect(perDrape).toBeGreaterThan(100);
    vfx.setTarget(2.03, 3.02, 1.25); // 3.6 cm: same place
    vfx.setTarget(2, 3, 1.25);
    expect(floor.calls).toBe(perDrape);
    vfx.setTarget(0, 0, 0);
    expect(ring.visible).toBe(false);
    vfx.setTarget(2, 3, 1.25); // shown again where it was: no new drape
    expect(ring.visible).toBe(true);
    expect(floor.calls).toBe(perDrape);
    vfx.setTarget(2.1, 3, 1.25);
    expect(floor.calls).toBe(2 * perDrape);
    expect(ring.position.x).toBeCloseTo(2.1);
    vfx.setTarget(2.1, 3, 0.85);
    expect(floor.calls).toBe(3 * perDrape);
    vfx.dispose();
  });

  it('reset() stops a running clap, potion, flying shield and the light', () => {
    const vfx = createCombatVfx(countingFloor());
    const hero = new Vector3();
    vfx.update(10, hero);
    vfx.thunderClap(0, 0);
    vfx.potion();
    vfx.shieldStart(7, 0, 0);
    vfx.update(10.1, hero);
    expect(vfx.root.getObjectByName('ThunderClapRing')!.visible).toBe(true);
    expect(vfx.light.intensity).toBeGreaterThan(0);
    vfx.reset();
    vfx.update(10.15, hero);
    expect(vfx.light.intensity).toBe(0);
    for (const o of vfx.root.children) if (o !== vfx.light) expect(o.visible, o.name).toBe(false);
    vfx.dispose();
  });

  it('the flying shield shows its face to the camera whatever the throw and camera direction', () => {
    const vfx = createCombatVfx({ heightAt: () => 0 } as unknown as HeightField);
    const shield = vfx.root.getObjectByName('ThrownShield')!;
    const hero = new Vector3();
    const normal = new Vector3();
    const toEye = new Vector3();
    let t = 1;
    for (const throwYaw of [0, Math.PI / 2, Math.PI, -Math.PI / 2, 0.7]) {
      for (const camYaw of [0, Math.PI / 2, Math.PI, -2.3]) {
        vfx.shieldStart(1, 0, 0);
        const sx = Math.sin(throwYaw) * 8, sz = Math.cos(throwYaw) * 8;
        vfx.shieldAt(1, sx, sz);
        // follow camera: 5.6 m behind the hero (at the origin), 2.6 m up
        const eye = new Vector3(Math.sin(camYaw) * 5.6, 2.6, Math.cos(camYaw) * 5.6);
        vfx.update((t += 0.05), hero, eye);
        shield.updateWorldMatrix(true, false);
        normal.set(0, 1, 0).transformDirection(shield.matrixWorld);
        toEye.copy(eye).sub(shield.getWorldPosition(new Vector3())).normalize();
        // |cos| of the angle between the disc's axis and the view ray: 1 = face-on, 0 = edge-on
        expect(Math.abs(normal.dot(toEye)), `throw ${throwYaw} cam ${camYaw}`).toBeGreaterThan(0.75);
        vfx.shieldEnd(1);
      }
    }
    vfx.dispose();
  });
});
