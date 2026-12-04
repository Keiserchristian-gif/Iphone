import { describe, expect, it } from 'vitest';
import { World } from '../../src/sim/world';
import { dealDamage } from '../../src/sim/combat';
import { autoAim, inArc } from '../../src/sim/targeting';
import { ABILITIES, BASIC, FURY, HERO } from '../../src/data/demonHunter';
import { ENEMIES } from '../../src/data/enemies';
import { TICK, type AbilityId, type Command, type EntityId, type SimEvent } from '../../src/sim/types';
import { idle, run, testGrid, ticksFor } from './fixtures';

const press = (ability: AbilityId, o: Partial<Command> = {}) => idle({ ability, ...o });
const hold = (o: Partial<Command> = {}) => idle({ attack: true, ...o });
/** Stick towards world direction (x, z) with cameraYaw 0: world (x, z) = stick (x, -z). */
const stick = (x: number, z: number) => ({ move: { x, z: -z } });

/** Hero at (-6, 6) facing +z on open floor of the test grid; rng fixed at 0.5 (30 damage, no crit, no interrupt). */
function setup(pos = { x: -6, z: 6 }, yaw = 0): World {
  const w = new World(testGrid(), 7, { pos, yaw });
  w.rng = () => 0.5;
  return w;
}
/** A bare enemy entity (no AI) with a drawn body. */
const enemy = (w: World, x: number, z: number, hp = 100, body = 0.5) => {
  const e = w.addEntity('crab', { x, z }, { maxHp: 100, radius: 0.5, body });
  e.hp = hp;
  return e;
};
const damageTo = (ev: SimEvent[], id: EntityId) =>
  ev.filter((e): e is Extract<SimEvent, { type: 'damage' }> => e.type === 'damage' && e.target === id);
const of = <T extends SimEvent['type']>(ev: SimEvent[], type: T) => ev.filter((e): e is Extract<SimEvent, { type: T }> => e.type === type);

describe('basic attack (Glevenhieb)', () => {
  it('holding attack swings every 0.27 s on average and cycles attack_1, attack_2, attack_3', () => {
    const w = setup();
    const ev = run(w, ticksFor(2.7), hold(), hold());
    const swings = of(ev, 'swing');
    // 2.7 s / 0.27 s = 10 swings (the first at the first tick)
    expect(swings.length).toBe(10);
    expect(swings.map((s) => s.combo)).toEqual([0, 1, 2, 0, 1, 2, 0, 1, 2, 0]);
    const times = ev.filter((e) => e.type === 'swing').map((e) => e.t);
    for (let i = 1; i < times.length; i++) expect(times[i] - times[i - 1]).toBeLessThanOrEqual(0.3 + 1e-9);
    expect((times[times.length - 1] - times[0]) / (times.length - 1)).toBeCloseTo(0.27, 1);
  });

  it('never needs a target: with nobody near it swings along the facing', () => {
    const w = setup({ x: -6, z: 6 }, Math.PI / 2);
    const ev = run(w, 1, hold());
    expect(of(ev, 'swing')).toEqual([expect.objectContaining({ target: null, yaw: Math.PI / 2 })]);
    expect(w.hero.anim.clip).toBe('attack_1');
    const after = run(w, ticksFor(BASIC.impact));
    expect(of(after, 'swingHit')).toEqual([expect.objectContaining({ count: 0 })]);
  });

  it('the hit lands 0.165 s after the press on every enemy in the 149° arc within reach + body', () => {
    const w = setup();
    const front = enemy(w, -6, 7.5); // 1.5 m ahead
    const side = enemy(w, -6 + 1.5 * Math.sin(1.25), 6 + 1.5 * Math.cos(1.25)); // 72° off: inside 74.5°
    const outside = enemy(w, -6 + 1.5 * Math.sin(1.35), 6 + 1.5 * Math.cos(1.35)); // 77° off: outside
    const far = enemy(w, -6, 6 + BASIC.reach + 0.5 + 0.1); // just beyond reach + body
    const near = enemy(w, -6, 6 + BASIC.reach + 0.5 - 0.05); // just inside
    run(w, 1, hold());
    const t0 = w.time;
    run(w, ticksFor(BASIC.impact) - 1);
    expect(front.hp).toBe(100);
    const ev = run(w, 1);
    expect(w.time - t0).toBeGreaterThanOrEqual(BASIC.impact - 1e-9);
    expect(front.hp).toBe(70);
    expect(side.hp).toBe(70);
    expect(near.hp).toBe(70);
    expect(outside.hp).toBe(100);
    expect(far.hp).toBe(100);
    expect(of(ev, 'swingHit')).toEqual([expect.objectContaining({ count: 3 })]);
    expect(damageTo(ev, front.id)).toEqual([expect.objectContaining({ amount: 30, crit: false, kind: 'basic' })]);
  });

  it('inArc: 149° in total, reach plus body', () => {
    const w = setup();
    const at = (deg: number, d: number) => enemy(w, -6 + d * Math.sin((deg * Math.PI) / 180), 6 + d * Math.cos((deg * Math.PI) / 180));
    expect(inArc(w.hero.pos, 0, at(74, 1), BASIC.reach, BASIC.arc)).toBe(true);
    expect(inArc(w.hero.pos, 0, at(-74, 1), BASIC.reach, BASIC.arc)).toBe(true);
    expect(inArc(w.hero.pos, 0, at(76, 1), BASIC.reach, BASIC.arc)).toBe(false);
    expect(inArc(w.hero.pos, 0, at(180, 1), BASIC.reach, BASIC.arc)).toBe(false);
    expect(BASIC.reach).toBe(2);
    expect(inArc(w.hero.pos, 0, at(0, 2.49), BASIC.reach, BASIC.arc)).toBe(true);
    expect(inArc(w.hero.pos, 0, at(0, 2.51), BASIC.reach, BASIC.arc)).toBe(false);
  });

  it('auto-aims the nearest enemy within ±60° of the stick and snaps the facing to it', () => {
    const w = setup({ x: -6, z: 6 }, 0);
    const nearBehind = enemy(w, -6, 5); // 1 m behind (-z): nearest overall, outside the stick cone
    const right = enemy(w, -4, 6.5); // ~76° off +x stick? no: the stick points +x
    const ev = run(w, 1, hold(stick(1, 0)));
    const swing = of(ev, 'swing')[0];
    expect(swing.target).toBe(right.id);
    expect(w.hero.yaw).toBeCloseTo(Math.atan2(2, 0.5), 6);
    expect(swing.target).not.toBe(nearBehind.id);
  });

  it('autoAim: ±60° cone, else the nearest only without a stick, else nothing', () => {
    const w = setup();
    const a = enemy(w, -6 + 2 * Math.sin(1.0), 6 + 2 * Math.cos(1.0)); // 57°
    const b = enemy(w, -6 + 1.2 * Math.sin(1.2), 6 + 1.2 * Math.cos(1.2)); // 69°, nearer
    expect(autoAim(w, w.hero.pos, { x: 0, z: 1 }, 3.3, Math.PI / 3, false)?.id).toBe(a.id);
    a.alive = false;
    expect(autoAim(w, w.hero.pos, { x: 0, z: 1 }, 3.3, Math.PI / 3, false)).toBeNull();
    expect(autoAim(w, w.hero.pos, { x: 0, z: 1 }, 3.3, Math.PI / 3, true)?.id).toBe(b.id);
  });

  it('moves at 85 % while a swing is young, full speed otherwise', () => {
    expect(BASIC.swingMove).toBe(0.85);
    const w = setup();
    run(w, 1, hold(stick(1, 0)));
    const x0 = w.hero.pos.x;
    run(w, 1, hold(stick(1, 0))); // 2nd tick of the swing (0.033 s): slowed
    expect(w.hero.pos.x - x0).toBeCloseTo(HERO.speed * BASIC.swingMove * TICK, 6);
    run(w, ticksFor(BASIC.swingWindow), idle(stick(1, 0)), idle(stick(1, 0)));
    const x1 = w.hero.pos.x;
    run(w, 1, idle(stick(1, 0)));
    expect(w.hero.pos.x - x1).toBeCloseTo(HERO.speed * TICK, 6);
  });

  it('a crit is 2.4 times the hit and the Dämonengestalt bonus adds 60 %', () => {
    const w = setup();
    const e = enemy(w, -6, 7.5, 100, 0.5);
    w.rng = () => 0.01; // 26 damage, crit
    run(w, ticksFor(BASIC.impact) + 1, hold());
    expect(100 - e.hp).toBe(Math.round(26 * 2.4));
    const w2 = setup();
    const e2 = enemy(w2, -6, 7.5, 100, 0.5);
    w2.heroState.demonUntil = 100;
    w2.heroState.auraAt = 100;
    run(w2, ticksFor(BASIC.impact) + 1, hold());
    expect(100 - e2.hp).toBe(Math.round(30 * 1.6));
  });
});

describe('Schattensprung', () => {
  it('glides 7.5 m in 0.4 s along the stick and takes one of her two charges, back after 3 s', () => {
    const w = setup({ x: -8, z: -8 });
    const ev = run(w, 1, press('dash', stick(0, 1)));
    expect(of(ev, 'ability')).toEqual([expect.objectContaining({ ability: 'dash' })]);
    expect(w.hero.anim.clip).toBe('dash');
    run(w, ticksFor(0.4));
    expect(w.hero.pos.z).toBeCloseTo(-8 + 7.5, 5);
    expect(w.hero.pos.x).toBeCloseTo(-8, 6);
    expect(w.heroState.dashCharges).toBe(1);
    expect(w.heroState.dashRechargeAt).toBeCloseTo(TICK + 3, 6);
    expect(w.heroState.cooldowns.dash).toBe(0); // a charge is left: the button is ready
    run(w, ticksFor(3));
    expect(w.heroState.dashCharges).toBe(2);
    expect(w.heroState.dashRechargeAt).toBe(0);
  });

  it('is clamped by the walls: it slides along rock and never ends in it', () => {
    const w = setup({ x: -4, z: 0 });
    run(w, ticksFor(0.5), press('dash', stick(1, 0))); // straight at the block x in [-1, 1)
    expect(w.hero.pos.x).toBeLessThanOrEqual(-1 - HERO.radius + 1e-6);
    expect(w.nav.canStand(w.hero.pos, HERO.radius)).toBe(true);
    // diagonally into the block face: it slides along z instead
    const w2 = setup({ x: -2, z: -4 });
    run(w2, ticksFor(0.5), press('dash', stick(1, 1)));
    expect(w2.nav.canStand(w2.hero.pos, HERO.radius)).toBe(true);
    expect(w2.hero.pos.z).toBeGreaterThan(-4 + 2);
  });

  it('makes her invulnerable for 0.55 s and hits every enemy on the path once for 2x', () => {
    const w = setup({ x: -8, z: -8 });
    const a = enemy(w, -8, -6);
    const b = enemy(w, -7.5, -3);
    const off = enemy(w, -4, -5); // 4 m off the path
    run(w, 1, press('dash', stick(0, 1)));
    expect(dealDamage(w, a.id, w.hero.id, 50)).toBe(0);
    run(w, ticksFor(0.4));
    expect(a.hp).toBe(100 - 30 * 2);
    expect(b.hp).toBe(100 - 30 * 2);
    expect(off.hp).toBe(100);
    run(w, ticksFor(0.2));
    expect(dealDamage(w, a.id, w.hero.id, 50)).toBe(Math.round(50 * HERO.damageTaken));
  });

  it('without a stick it goes for the nearest enemy within 8 m, else along the facing', () => {
    const w = setup({ x: -8, z: -8 }, 0);
    enemy(w, -3, -8);
    run(w, 1, press('dash'));
    expect(w.heroState.dashDir.x).toBeCloseTo(1, 6);
    const w2 = setup({ x: -8, z: -8 }, 0);
    run(w2, 1, press('dash'));
    expect(w2.heroState.dashDir.z).toBeCloseTo(1, 6);
  });

  it('cuts a whirl short; a whirl press during the dash waits and fires when it ends', () => {
    const w = setup({ x: -8, z: -8 });
    run(w, 1, press('whirl'));
    expect(w.heroState.whirlUntil).toBeGreaterThan(w.time);
    run(w, 1, press('dash', stick(0, 1)));
    expect(w.heroState.whirlUntil).toBe(0);
    w.heroState.cooldowns.whirl = 0;
    const ev = run(w, ticksFor(0.45), press('whirl'));
    const whirls = ev.filter((e) => e.type === 'ability' && e.ability === 'whirl');
    expect(whirls).toHaveLength(1);
    expect(whirls[0].t).toBeGreaterThanOrEqual(w.heroState.dashUntil - 1e-9);
  });
});

describe('Klingenwirbel', () => {
  it('4 hits of 0.6x over 1.1 s on everything within 3.4 m + body; she keeps her full speed meanwhile', () => {
    const w = setup({ x: -6, z: -6 });
    const ring = [0, 1, 2].map((k) => enemy(w, -6 + 1.5 * Math.sin(k * 2), -6 + 1.5 * Math.cos(k * 2), 1000));
    const out = enemy(w, -6, -6 + 3.4 + 0.5 + 0.2, 1000);
    const edge = enemy(w, -6 + 3.4 + 0.5 - 0.2, -6, 1000);
    for (const e of [...ring, out, edge]) e.maxHp = 1000;
    const ev = run(w, ticksFor(1.2), press('whirl'));
    expect(w.hero.anim.clip).toBe('spin');
    for (const e of ring) expect(damageTo(ev, e.id).map((d) => d.kind)).toEqual(['whirl', 'whirl', 'whirl', 'whirl']);
    expect(damageTo(ev, out.id)).toEqual([]);
    expect(damageTo(ev, edge.id).map((d) => d.amount)).toEqual([18, 18, 18, 18]);
    const hitTimes = [...new Set(ev.filter((e) => e.type === 'damage').map((e) => e.t))];
    expect(hitTimes.length).toBe(4);
    expect(hitTimes[3] - hitTimes[0]).toBeCloseTo(0.78, 1);
    // moving while spinning: nothing lost
    const w2 = setup({ x: -6, z: -6 });
    run(w2, 1, press('whirl'));
    const x0 = w2.hero.pos.x;
    run(w2, 1, idle(stick(1, 0)));
    expect(w2.hero.pos.x - x0).toBeCloseTo(HERO.speed * TICK, 6);
  });

  it('no basic swings while spinning', () => {
    const w = setup();
    run(w, 1, press('whirl'));
    const ev = run(w, ticksFor(1.0), hold(), hold());
    expect(of(ev, 'swing')).toEqual([]);
  });
});

describe('Zorngleve', () => {
  it('bounces through up to 6 enemies, 3x decaying by 0.9 per hop', () => {
    const w = setup({ x: -9, z: -9 });
    w.heroState.fury = 100;
    const crabs = [0, 1, 2, 3, 4, 5, 6].map((k) => enemy(w, -5 + k * 2.5, -9, 1000));
    run(w, 1, press('glaive', stick(1, 0)));
    expect(w.hero.anim.clip).toBe('throw_glaive');
    const ev = run(w, ticksFor(2));
    const hits = ev.filter((e): e is Extract<SimEvent, { type: 'damage' }> & { t: number } => e.type === 'damage');
    expect(hits.map((h) => h.target)).toEqual(crabs.slice(0, 6).map((c) => c.id));
    const base = 30 * 3;
    expect(hits.map((h) => h.amount)).toEqual([0, 1, 2, 3, 4, 5].map((k) => Math.round(base * 0.9 ** k)));
    expect(hits.map((h) => h.amount)).toEqual([90, 81, 73, 66, 59, 53]);
    expect(of(ev, 'projectile')).toHaveLength(1);
    expect(of(ev, 'projectileEnd')).toHaveLength(1);
    expect(w.projectiles).toEqual([]);
  });

  it('with an AI enemy: the stun stops it and cancels its wind-up', () => {
    const w = setup({ x: -8, z: -8 });
    w.spawnEncounter([{ id: 'g', aggroRadius: 30, members: [{ kind: 'thug', spawn: 0 }] }], [{ x: -6.5, z: -8 }]);
    const thug = w.enemies[0];
    run(w, ticksFor(0.5));
    expect(thug.hitAt).not.toBeNull(); // winding up at the hero
    w.heroState.invulnUntil = 100;
    w.heroState.fury = 100;
    run(w, ticksFor(0.4), press('glaive', stick(1, 0)));
    expect(thug.hitAt).toBeNull();
    expect(thug.stunUntil).toBeGreaterThan(w.time + 0.3); // 0.6 s from the hit
    const at = { ...thug.entity.pos };
    run(w, ticksFor(0.3));
    expect(thug.hitAt).toBeNull();
    expect(Math.hypot(thug.entity.pos.x - at.x, thug.entity.pos.z - at.z)).toBeLessThan(0.3); // knockback only
  });

  it('with nobody in range it flies along the aim and ends without a hit', () => {
    const w = setup({ x: -8, z: -8 });
    w.heroState.fury = 100;
    const ev = run(w, ticksFor(1.5), press('glaive', stick(1, 0)));
    expect(of(ev, 'projectile')).toHaveLength(1);
    expect(of(ev, 'projectileEnd')).toHaveLength(1);
    expect(of(ev, 'damage')).toEqual([]);
  });
});

describe('Dämonengestalt', () => {
  it('heals 25 %, fills her Zorn, roots for the leap, slams at 0.5 s, then +60 % damage and an aura for 12 s', () => {
    const w = setup({ x: -6, z: -6 });
    w.hero.hp = 100;
    const close = enemy(w, -6, -3, 1000); // 3 m: in the slam, outside the aura
    const hugging = enemy(w, -4, -6, 1000); // 2 m: slam and aura
    const ev = run(w, 1, press('demon', stick(1, 0)));
    expect(w.hero.hp).toBe(100 + 105);
    expect(of(ev, 'heal')).toEqual([expect.objectContaining({ amount: 105 })]);
    expect(w.heroState.fury).toBe(FURY.max);
    expect(w.hero.anim.clip).toBe('leap_slam');
    const p0 = { ...w.hero.pos };
    const leap = run(w, ticksFor(0.7), idle(stick(1, 0)), idle(stick(1, 0)));
    expect(w.hero.pos).toEqual(p0); // rooted during the leap
    const slam = damageTo(leap, close.id).filter((d) => d.kind === 'slam');
    expect(slam).toEqual([expect.objectContaining({ amount: 30 * 4.5 * 1.6 })]);
    // aura: every 0.5 s on what stands within 3.6 m
    const later = run(w, ticksFor(2.0));
    const aura = damageTo(later, hugging.id).filter((d) => d.kind === 'aura');
    expect(aura.length).toBeGreaterThanOrEqual(3);
    expect(aura[0].amount).toBe(Math.round(30 * 0.4 * 1.6));
    expect(damageTo(later, close.id).filter((d) => d.kind === 'aura').length).toBeGreaterThanOrEqual(0);
    // expiry
    run(w, ticksFor(10));
    const after = run(w, ticksFor(1.0));
    expect(damageTo(after, hugging.id)).toEqual([]);
    expect(w.time).toBeGreaterThan(w.heroState.demonUntil);
  });
});

describe('potion', () => {
  it('heals 40 % (168 HP), not above max; three charges; at full HP or empty it hints and spends nothing', () => {
    const w = setup();
    w.hero.hp = 100;
    run(w, 1, press('potion'));
    expect(w.hero.hp).toBe(268);
    expect(w.heroState.potions).toBe(2);
    w.hero.hp = 380;
    run(w, ticksFor(1.1));
    run(w, 1, press('potion'));
    expect(w.hero.hp).toBe(420);
    w.hero.hp = 420;
    run(w, ticksFor(1.1));
    const full = run(w, 1, press('potion'));
    expect(of(full, 'hint')).toEqual([expect.objectContaining({ text: 'Gesundheit ist voll' })]);
    expect(w.heroState.potions).toBe(1);
    w.heroState.potions = 0;
    w.hero.hp = 10;
    const empty = run(w, 1, press('potion'));
    expect(of(empty, 'hint')).toEqual([expect.objectContaining({ text: 'Keine Tränke mehr' })]);
  });
});

describe('damage path', () => {
  it('a hit on the hero is reduced by Dämonenhaut and makes her invulnerable for 0.35 s', () => {
    const w = setup();
    const e = enemy(w, -6, 8);
    expect(dealDamage(w, e.id, w.hero.id, 20)).toBe(Math.round(20 * HERO.damageTaken));
    expect(dealDamage(w, e.id, w.hero.id, 20)).toBe(0);
    run(w, ticksFor(0.35));
    expect(dealDamage(w, e.id, w.hero.id, 20)).toBe(Math.round(20 * HERO.damageTaken));
  });

  it('a kill heals the hero by 3.5 % (Seelenernte); lethal damage emits death once', () => {
    const w = setup();
    w.hero.hp = 100;
    const e = enemy(w, -6, 7.5, 10);
    const ev = run(w, ticksFor(BASIC.impact) + 1, hold());
    expect(e.alive).toBe(false);
    expect(of(ev, 'death')).toEqual([expect.objectContaining({ entity: e.id })]);
    expect(of(ev, 'heal')).toEqual([expect.objectContaining({ target: w.hero.id, amount: Math.round(420 * 0.035) })]);
    expect(dealDamage(w, w.hero.id, e.id, 5)).toBe(0);
  });

  it('out of combat for 4 s she regenerates 3 % per second', () => {
    const w = setup();
    const e = enemy(w, -6, 9);
    w.hero.hp = 100;
    dealDamage(w, e.id, w.hero.id, 0);
    run(w, ticksFor(3.9));
    expect(w.hero.hp).toBe(100);
    run(w, ticksFor(2.1));
    expect(w.hero.hp).toBeGreaterThanOrEqual(100 + Math.floor(420 * 0.03 * 2) - 1);
    expect(w.hero.hp).toBeLessThanOrEqual(100 + Math.ceil(420 * 0.03 * 2) + 1);
  });

  it('enemy numbers: a crab dies to 2 basic hits, a thug to 4; the hero survives 20-30 enemy hits', () => {
    const avg = (BASIC.minDamage + BASIC.maxDamage) / 2;
    expect(Math.ceil(ENEMIES.crab.maxHp / avg)).toBe(2);
    expect(Math.ceil(ENEMIES.thug.maxHp / avg)).toBe(4);
    expect(HERO.critChance).toBeGreaterThanOrEqual(0.2);
    expect(HERO.critFactor).toBeGreaterThan(2);
    for (const kind of ['crab', 'thug'] as const) {
      const a = ENEMIES[kind].attack;
      const hits = HERO.maxHp / (((a.min + a.max) / 2) * HERO.damageTaken);
      expect(hits).toBeGreaterThanOrEqual(20);
      expect(hits).toBeLessThanOrEqual(30);
    }
    expect(ABILITIES.dash.charges).toBe(2);
    expect(ABILITIES.dash.cooldown).toBe(3);
  });
});

describe('determinism', () => {
  it('same seed and commands give the same events', () => {
    const play = () => {
      const w = new World(testGrid(), 3, { pos: { x: -6, z: 6 }, yaw: 0 });
      w.spawnEncounter([{ id: 'g', aggroRadius: 30, members: [{ kind: 'crab', spawn: 0 }, { kind: 'thug', spawn: 0 }] }], [{ x: -6, z: 3 }]);
      const out: string[] = [];
      for (let i = 0; i < 300; i++) {
        const c = hold(stick(Math.sin(i / 20), Math.cos(i / 20)));
        if (i === 40) c.ability = 'whirl';
        if (i === 90) c.ability = 'dash';
        if (i === 120) c.ability = 'glaive';
        if (i === 200) c.ability = 'demon';
        w.step(c);
        out.push(JSON.stringify(w.events));
      }
      return out;
    };
    expect(play()).toEqual(play());
  });
});
