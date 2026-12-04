import { describe, expect, it } from 'vitest';
import { World } from '../../src/sim/world';
import { dealDamage } from '../../src/sim/combat';
import { furyForSwing } from '../../src/sim/fury';
import { ABILITIES, BASIC, FURY, HERO, HINTS } from '../../src/data/demonHunter';
import { TICK, type AbilityId, type Command, type SimEvent } from '../../src/sim/types';
import { idle, run, testGrid, ticksFor } from './fixtures';

const press = (ability: AbilityId, o: Partial<Command> = {}) => idle({ ability, ...o });
const hold = (o: Partial<Command> = {}) => idle({ attack: true, ...o });
/** Stick towards world direction (x, z) with cameraYaw 0. */
const stick = (x: number, z: number) => ({ move: { x, z: -z } });
const of = <T extends SimEvent['type']>(ev: SimEvent[], type: T) => ev.filter((e): e is Extract<SimEvent, { type: T }> => e.type === type);

/** Hero at (-6, 6) facing +z; rng fixed at 0.5 (30 damage, no crit). */
function setup(pos = { x: -6, z: 6 }): World {
  const w = new World(testGrid(), 7, { pos, yaw: 0 });
  w.rng = () => 0.5;
  return w;
}
const enemy = (w: World, x: number, z: number, hp = 10_000) => w.addEntity('crab', { x, z }, { maxHp: hp, radius: 0.5, body: 0.5 });
/** One swing, up to and including its hit. */
const swing = (w: World) => run(w, ticksFor(BASIC.impact) + 1, hold());

describe('Zorn', () => {
  it('starts empty; a swing that hits gives 6, +2 per further enemy up to 12; a miss gives nothing', () => {
    expect([0, 1, 2, 3, 4, 9].map(furyForSwing)).toEqual([0, 6, 8, 10, 12, 12]);
    const w = setup();
    expect(w.heroState.fury).toBe(0);
    swing(w);
    expect(w.heroState.fury).toBe(0); // nobody there
    enemy(w, -6, 7.5);
    run(w, ticksFor(0.3));
    swing(w);
    expect(w.heroState.fury).toBe(6);
    enemy(w, -5.2, 7.3);
    enemy(w, -6.8, 7.3);
    run(w, ticksFor(0.3));
    swing(w);
    expect(w.heroState.fury).toBe(6 + 10);
  });

  it('holding the attack on one enemy pays for a Zorngleve within 2 s; it never exceeds 100', () => {
    const w = setup();
    enemy(w, -6, 7.5);
    run(w, ticksFor(2), hold(), hold());
    expect(w.heroState.fury).toBeGreaterThanOrEqual(ABILITIES.glaive.cost);
    run(w, ticksFor(10), hold(), hold());
    expect(w.heroState.fury).toBe(FURY.max);
  });

  it('every enemy a Schattensprung cuts through gives 4', () => {
    const w = setup({ x: -8, z: -8 });
    enemy(w, -8, -6);
    enemy(w, -7.5, -3);
    run(w, ticksFor(0.45), press('dash', stick(0, 1)));
    expect(w.heroState.fury).toBe(2 * FURY.perDashHit);
  });

  it('every hit she takes gives 3', () => {
    const w = setup({ x: -8, z: -8 });
    w.spawnEncounter([{ id: 'g', aggroRadius: 30, members: [{ kind: 'thug', spawn: 0 }] }], [{ x: -6.5, z: -8 }]);
    const ev = run(w, ticksFor(1.5));
    const taken = of(ev, 'damage').filter((d) => d.target === w.hero.id && d.amount > 0).length;
    expect(taken).toBeGreaterThanOrEqual(1);
    expect(w.heroState.fury).toBe(taken * FURY.perHitTaken);
  });

  it('the Zorngleve costs 40: without it the press only hints, with it the glaive flies and the Zorn is gone', () => {
    const w = setup({ x: -8, z: -8 });
    w.heroState.fury = 39;
    const no = run(w, ticksFor(0.5), press('glaive', stick(1, 0)));
    expect(of(no, 'ability')).toEqual([]);
    expect(of(no, 'projectile')).toEqual([]);
    expect(of(no, 'hint')).toEqual([expect.objectContaining({ text: HINTS.noFury })]);
    expect(w.heroState.cooldowns.glaive).toBe(0);
    w.heroState.fury = 100;
    w.heroState.lastCombatAt = w.time; // in combat: no drain
    const yes = run(w, ticksFor(0.3), press('glaive', stick(1, 0)));
    expect(of(yes, 'ability')).toEqual([expect.objectContaining({ ability: 'glaive' })]);
    expect(of(yes, 'projectile')).toHaveLength(1);
    expect(w.heroState.fury).toBe(60);
    // a full bar is two throws in a row (0.8 s apart), not three
    run(w, ticksFor(0.6));
    w.heroState.lastCombatAt = w.time;
    expect(of(run(w, 2, press('glaive', stick(1, 0))), 'ability')).toHaveLength(1);
    expect(w.heroState.fury).toBe(20);
    run(w, ticksFor(0.9));
    expect(of(run(w, 2, press('glaive', stick(1, 0))), 'ability')).toEqual([]);
  });

  it('out of combat for 5 s it drains by 10 a second', () => {
    const w = setup();
    const e = enemy(w, -6, 9);
    dealDamage(w, w.hero.id, e.id, 1); // in combat now
    w.heroState.fury = 50;
    run(w, ticksFor(4.9));
    expect(w.heroState.fury).toBe(50);
    run(w, ticksFor(2.1));
    expect(w.heroState.fury).toBeGreaterThan(50 - 10 * 2.1 - 1);
    expect(w.heroState.fury).toBeLessThan(50 - 10 * 2.1 + 1);
    run(w, ticksFor(10));
    expect(w.heroState.fury).toBe(0);
  });

  it('a respawn starts her with none', () => {
    const w = setup();
    const e = enemy(w, -6, 9);
    w.heroState.fury = 80;
    dealDamage(w, e.id, w.hero.id, 10_000);
    run(w, ticksFor(3.2));
    expect(w.hero.alive).toBe(true);
    expect(w.heroState.fury).toBe(0);
    expect(w.heroState.dashCharges).toBe(ABILITIES.dash.charges);
  });
});

describe('Schattensprung charges', () => {
  it('two dashes back to back, the third has to wait; charges come back one after the other, 3 s each', () => {
    const w = setup({ x: -9, z: -9 });
    const ev = run(w, 1, press('dash', stick(1, 0)));
    const t0 = w.time;
    // pressed again during the first: it waits and fires when the first ends
    ev.push(...run(w, ticksFor(0.45), press('dash', stick(1, 0))));
    expect(ev.filter((e) => e.type === 'ability' && e.ability === 'dash')).toHaveLength(2);
    expect(w.heroState.dashCharges).toBe(0);
    expect(w.heroState.cooldowns.dash).toBeCloseTo(t0 + 3, 6); // the button shows the wait for the next charge
    ev.push(...run(w, ticksFor(0.5)));
    expect(of(run(w, ticksFor(0.5), press('dash')), 'ability')).toEqual([]);
    expect(w.heroState.dashCharges).toBe(0);
    // first charge 3 s after the first dash, second 3 s later
    run(w, ticksFor(t0 + 3 - w.time) - 1);
    expect(w.heroState.dashCharges).toBe(0);
    run(w, 1);
    expect(w.heroState.dashCharges).toBe(1);
    expect(w.heroState.cooldowns.dash).toBe(0);
    run(w, ticksFor(3) - 1);
    expect(w.heroState.dashCharges).toBe(1);
    run(w, 1);
    expect(w.heroState.dashCharges).toBe(2);
    expect(w.heroState.dashRechargeAt).toBe(0);
    // travelled: twice 7.5 m
    expect(w.hero.pos.x).toBeCloseTo(-9 + 2 * ABILITIES.dash.distance, 4);
    expect(w.hero.pos.z).toBeCloseTo(-9, 6);
  });
});

describe('Dämonengestalt, the power spike', () => {
  const inForm = (w: World) => {
    w.heroState.demonUntil = 1000;
    w.heroState.auraAt = 1000; // no aura ticks in these tests
  };

  it('she runs a quarter faster', () => {
    const w = setup();
    inForm(w);
    run(w, 30, idle(stick(1, 0)), idle(stick(1, 0)));
    expect(w.hero.pos.x - -6).toBeCloseTo(HERO.speed * 1.25, 4);
  });

  it('swings come every 0.216 s', () => {
    const w = setup();
    inForm(w);
    const ev = run(w, ticksFor(2.16), hold(), hold());
    expect(of(ev, 'swing')).toHaveLength(10);
  });

  it('Glevenhieb and Klingenwirbel reach 30 % further', () => {
    const far = BASIC.reach * 1.3 + 0.5 - 0.1; // beyond the normal reach + body
    const w0 = setup();
    const out = enemy(w0, -6, 6 + far);
    swing(w0);
    expect(out.hp).toBe(out.maxHp);
    const w = setup();
    inForm(w);
    const e = enemy(w, -6, 6 + far);
    swing(w);
    expect(e.maxHp - e.hp).toBe(30 * 1.6);

    const edge = ABILITIES.whirl.radius * 1.3 + 0.5 - 0.1;
    const w1 = setup({ x: -6, z: -6 });
    const out1 = enemy(w1, -6 + edge, -6);
    run(w1, ticksFor(1.2), press('whirl'));
    expect(out1.hp).toBe(out1.maxHp);
    const w2 = setup({ x: -6, z: -6 });
    inForm(w2);
    const e2 = enemy(w2, -6 + edge, -6);
    run(w2, ticksFor(1.2), press('whirl'));
    expect(e2.maxHp - e2.hp).toBe(4 * Math.round(30 * 0.6 * 1.6));
  });

  it('Zorn builds half again as fast, and the press fills the bar', () => {
    const w = setup();
    inForm(w);
    enemy(w, -6, 7.5);
    swing(w);
    expect(w.heroState.fury).toBe(6 * 1.5);
    const w2 = setup();
    enemy(w2, -6, 7.5);
    run(w2, 1, press('demon'));
    expect(w2.heroState.fury).toBe(FURY.max);
    expect(w2.heroState.demonUntil).toBeCloseTo(TICK + 12, 6);
    expect(w2.heroState.cooldowns.demon).toBeCloseTo(TICK + 35, 6);
  });
});

describe('the pace the owner asked for', () => {
  it('a pack of eight crabs around her is dead within 6 s of holding the attack and using her skills, and she lives', () => {
    for (const seed of [1, 2, 3, 4, 5]) {
      const nav = testGrid();
      const w = new World(nav, seed, { pos: { x: -6, z: 6 }, yaw: 0 });
      const spawns = [0, 1, 2, 3].map((k) => ({ x: -6 + 3 * Math.sin((k * Math.PI) / 2), z: 6 + 3 * Math.cos((k * Math.PI) / 2) }));
      w.spawnEncounter([{ id: 'pack', aggroRadius: 30, members: [0, 1, 2, 3, 0, 1, 2, 3].map((spawn) => ({ kind: 'crab' as const, spawn })) }], spawns);
      let t = 0;
      while (w.enemies.some((e) => e.entity.alive) && t < ticksFor(6)) {
        const hs = w.heroState;
        const c = hold();
        if (t === 0) c.ability = 'whirl';
        else if (hs.fury >= ABILITIES.glaive.cost && w.time >= hs.cooldowns.glaive) c.ability = 'glaive';
        w.step(c);
        t++;
      }
      expect(w.enemies.filter((e) => e.entity.alive), `seed ${seed}`).toHaveLength(0);
      expect(w.hero.alive, `seed ${seed}`).toBe(true);
    }
  });

  it('the same pack kills her when she just stands there', () => {
    const w = new World(testGrid(), 1, { pos: { x: -6, z: 6 }, yaw: 0 });
    const spawns = [0, 1, 2, 3].map((k) => ({ x: -6 + 3 * Math.sin((k * Math.PI) / 2), z: 6 + 3 * Math.cos((k * Math.PI) / 2) }));
    w.spawnEncounter([{ id: 'pack', aggroRadius: 30, members: [0, 1, 2, 3, 0, 1, 2, 3].map((spawn) => ({ kind: 'crab' as const, spawn })) }], spawns);
    const ev = run(w, ticksFor(25));
    expect(of(ev, 'heroDeath')).toHaveLength(1);
  });
});
