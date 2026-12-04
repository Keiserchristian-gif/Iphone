import { describe, expect, it } from 'vitest';
import { World } from '../../src/sim/world';
import { dealDamage } from '../../src/sim/combat';
import { TICK, type AbilityId, type Command, type EntityId, type SimEvent } from '../../src/sim/types';
import { testGrid } from './fixtures';

const idle = (o: Partial<Command> = {}): Command => ({ move: { x: 0, z: 0 }, cameraYaw: 0, ability: null, target: null, ...o });
const press = (ability: AbilityId, o: Partial<Command> = {}) => idle({ ability, ...o });

/** Hero at (-6, 6) facing +z: open floor on the test grid. */
function setup(pos = { x: -6, z: 6 }, yaw = 0): World {
  return new World(testGrid(), 7, { pos, yaw });
}
const enemy = (w: World, x: number, z: number, hp = 100) => {
  const e = w.addEntity('crab', { x, z }, { maxHp: 100, radius: 0.5 });
  e.hp = hp;
  return e;
};

/** Steps `ticks` times with `cmd` on the first tick and idle afterwards; returns all events with their time. */
function run(w: World, ticks: number, first: Command = idle(), rest: Command = idle()) {
  const out: Array<SimEvent & { t: number }> = [];
  for (let i = 0; i < ticks; i++) {
    w.step(i === 0 ? first : rest);
    for (const e of w.events) out.push({ ...e, t: w.time });
  }
  return out;
}
const ticksFor = (s: number) => Math.ceil(s / TICK - 1e-6);
const hints = (ev: SimEvent[]) => ev.filter((e) => e.type === 'hint').map((e) => (e as { text: string }).text);
const damageTo = (ev: SimEvent[], id: EntityId) =>
  ev.filter((e): e is Extract<SimEvent, { type: 'damage' }> => e.type === 'damage' && e.target === id);

describe('abilities', () => {
  it('shield_bash with 20 Wut on a target at 2 m: 30 damage at 0.25 s, Wut 5, GCD 1 s, cooldown 6 s', () => {
    const w = setup();
    const e = enemy(w, -6, 8);
    w.heroState.rage = 20;
    const ev = run(w, 1, press('shield_bash'));
    const t0 = w.time;
    expect(ev).toContainEqual(expect.objectContaining({ type: 'ability', ability: 'shield_bash', target: e.id }));
    expect(e.hp).toBe(100); // not at the press
    expect(w.heroState.rage).toBe(5);
    expect(w.heroState.gcdUntil).toBeCloseTo(t0 + 1.0, 6);
    expect(w.heroState.cooldowns.shield_bash).toBeCloseTo(t0 + 6, 6);
    expect(w.heroState.target).toBe(e.id); // auto-selected target starts auto-attack
    expect(w.hero.anim).toEqual({ clip: 'shield_bash', startedAt: t0 });
    run(w, ticksFor(0.25) - 1);
    expect(e.hp).toBe(100);
    const hit = run(w, 1);
    expect(e.hp).toBe(70);
    expect(damageTo(hit, e.id)).toEqual([
      expect.objectContaining({ source: w.hero.id, amount: 30, blocked: false, crit: false }),
    ]);
    expect(w.heroState.rage).toBe(5);
  });

  it('pressing thunder_clap during the GCD does nothing and hints „Noch nicht bereit“', () => {
    const w = setup();
    enemy(w, -6, 8);
    w.heroState.rage = 60;
    run(w, 1, press('shield_bash'));
    const before = structuredClone(w.heroState);
    const ev = run(w, 1, press('thunder_clap'));
    expect(hints(ev)).toEqual(['Noch nicht bereit']);
    expect(ev.some((e) => e.type === 'ability')).toBe(false);
    expect(w.heroState.rage).toBe(before.rage);
    expect(w.heroState.cooldowns.thunder_clap).toBe(0);
    expect(w.heroState.gcdUntil).toBe(before.gcdUntil);
  });

  it('no target spends nothing', () => {
    const w = setup();
    const e = enemy(w, -6, 10 - 0.1); // 3.9 m away
    w.heroState.rage = 20;
    const before = structuredClone(w.heroState);
    const ev = run(w, 1, press('shield_bash'));
    expect(hints(ev)).toEqual(['Kein Ziel in Reichweite']);
    expect(w.heroState).toEqual(before);
    run(w, 30);
    expect(e.hp).toBe(100);
  });

  it('not enough rage spends nothing', () => {
    const w = setup();
    const e = enemy(w, -6, 8);
    w.heroState.rage = 10;
    const before = structuredClone(w.heroState);
    const ev = run(w, 1, press('shield_bash'));
    expect(hints(ev)).toEqual(['Nicht genug Wut']);
    expect(w.heroState).toEqual(before);
    expect(w.hero.anim.clip).toBe('idle');
    run(w, 30);
    expect(e.hp).toBe(100);
  });

  it('thunder_clap damages the three enemies within 5 m and not the one at 6 m', () => {
    const w = setup();
    const near = [enemy(w, -6, 8), enemy(w, -3, 6), enemy(w, -6 - 3.2, 6 - 3.2)]; // 2, 3, ~4.5 m
    const far = enemy(w, -6, 0); // 6 m behind
    w.heroState.rage = 20;
    const ev = run(w, 1 + ticksFor(0.5), press('thunder_clap'));
    const claps = ev.filter((e) => e.type === 'damage' && e.amount === 18);
    expect(claps.map((e) => (e as { target: number }).target).sort()).toEqual(near.map((e) => e.id).sort());
    for (const e of near) expect(e.hp).toBeLessThanOrEqual(82);
    expect(far.hp).toBe(100);
    // 20 Wut spent; the auto-selected target's auto-attack hit (+8) lands at ~0.38 s
    const autoHits = ev.filter((e) => e.type === 'damage' && e.amount !== 18).length;
    expect(autoHits).toBe(1);
    expect(w.heroState.rage).toBe(8);
    expect(w.heroState.cooldowns.thunder_clap).toBeGreaterThan(7.9);
  });

  it('shield_wall, roll and potion work during the GCD and do not start it', () => {
    const w = setup();
    enemy(w, -6, 8);
    w.heroState.rage = 20;
    run(w, 1, press('shield_bash'));
    const gcd = w.heroState.gcdUntil;
    w.hero.hp = 100;
    for (const a of ['shield_wall', 'roll', 'potion'] as const) {
      const ev = run(w, 1, press(a));
      expect(hints(ev)).toEqual([]);
      expect(ev).toContainEqual(expect.objectContaining({ type: 'ability', ability: a }));
      expect(w.heroState.gcdUntil).toBe(gcd);
      expect(w.heroState.cooldowns[a]).toBeGreaterThan(w.time);
    }
    expect(w.heroState.shieldWallUntil).toBeGreaterThan(w.time + 7);
    expect(w.hero.hp).toBe(196);
    expect(w.heroState.potions).toBe(2);
  });

  it('potion heals 96 HP, not above max; a fourth potion hints „Keine Tränke mehr“', () => {
    const w = setup();
    w.hero.hp = 100;
    let ev = run(w, 1, press('potion'));
    expect(w.hero.hp).toBe(196);
    expect(ev).toContainEqual({ type: 'heal', target: w.hero.id, amount: 96, t: w.time });
    expect(w.hero.anim).toEqual({ clip: 'drink', startedAt: w.time });
    expect(w.heroState.cooldowns.potion).toBeCloseTo(w.time + 30, 6);
    // on cooldown
    ev = run(w, 1, press('potion'));
    expect(hints(ev)).toEqual(['Noch nicht bereit']);
    w.hero.hp = 230;
    run(w, ticksFor(30));
    ev = run(w, 1, press('potion'));
    expect(w.hero.hp).toBe(240);
    expect(ev).toContainEqual(expect.objectContaining({ type: 'heal', amount: 10 }));
    run(w, ticksFor(30));
    w.hero.hp = 200;
    run(w, 1, press('potion'));
    expect(w.heroState.potions).toBe(0);
    run(w, ticksFor(30));
    const hpBefore = w.hero.hp;
    ev = run(w, 1, press('potion'));
    expect(hints(ev)).toEqual(['Keine Tränke mehr']);
    expect(w.hero.hp).toBe(hpBefore);
    expect(w.heroState.potions).toBe(0);
  });

  it('potion at full HP hints „Gesundheit ist voll“ and spends nothing', () => {
    const w = setup();
    const before = structuredClone(w.heroState);
    const ev = run(w, 1, press('potion'));
    expect(hints(ev)).toEqual(['Gesundheit ist voll']);
    expect(ev.filter((e) => e.type === 'ability' || e.type === 'heal')).toEqual([]);
    expect(w.heroState).toEqual(before);
    expect(w.hero.anim.clip).toBe('idle');
  });

  it('roll stops at the walkable edge', () => {
    // block is x in [-1, 1), z in [-2, 2); hero at (0, 5) facing -z rolls into it
    const w = setup({ x: 0, z: 5 }, Math.PI);
    const start = { ...w.hero.pos };
    run(w, 1, press('roll'));
    const t0 = w.time;
    expect(w.heroState.rollUntil).toBeCloseTo(t0 + 0.5, 6);
    expect(w.heroState.cooldowns.roll).toBeCloseTo(t0 + 6, 6);
    expect(w.hero.anim).toEqual({ clip: 'roll', startedAt: t0 });
    for (let i = 0; i < ticksFor(0.6); i++) {
      w.step(idle());
      expect(w.nav.walkable(w.hero.pos.x, w.hero.pos.z)).toBe(true);
    }
    const d = Math.hypot(w.hero.pos.x - start.x, w.hero.pos.z - start.z);
    expect(d).toBeLessThanOrEqual(6 + 1e-6);
    expect(d).toBeGreaterThan(2); // it did roll up to the block
    expect(w.hero.pos.z).toBeGreaterThanOrEqual(2 + 0.4 - 1e-3);
    expect(w.heroState.cooldowns.roll).toBeCloseTo(t0 + 6, 6);
  });

  it('roll covers 6 m in 0.5 s in the stick direction and ignores stick movement meanwhile', () => {
    const w = setup({ x: -6, z: -6 }, 0);
    const stick = idle({ move: { x: 1, z: 0 } }); // right with cameraYaw 0 = +x
    run(w, ticksFor(0.5), { ...stick, ability: 'roll' }, stick);
    expect(w.hero.pos.x).toBeCloseTo(0, 5);
    expect(w.hero.pos.z).toBeCloseTo(-6, 5);
    run(w, 1, stick); // normal movement again after the roll
    expect(w.hero.pos.x).toBeCloseTo(4.5 * TICK, 5);
  });

  it('roll without stick goes along the facing', () => {
    const w = setup({ x: -6, z: -6 }, 0); // facing +z
    run(w, ticksFor(0.5) + 3, press('roll'));
    expect(w.hero.pos.z).toBeCloseTo(0, 5);
    expect(w.hero.pos.x).toBeCloseTo(-6, 5);
  });

  it('shield_throw: projectile at 20 m/s released at 0.3 s, 20 damage on arrival', () => {
    const w = setup();
    const e = enemy(w, -6, 6 + 10 * 0.39); // 3.9 m: out of melee range
    w.heroState.rage = 10;
    const ev = run(w, ticksFor(1), press('shield_throw'));
    const t0 = ev.find((x) => x.type === 'ability')!.t;
    const proj = ev.find((x) => x.type === 'projectile') as Extract<SimEvent, { type: 'projectile' }> & { t: number };
    expect(proj).toBeTruthy();
    expect(proj.t - t0).toBeGreaterThanOrEqual(0.3 - 1e-6);
    expect(proj.t - t0).toBeLessThan(0.3 + TICK);
    expect(proj).toMatchObject({ to: e.id, speed: 20, from: { x: -6, z: 6 } });
    const hit = damageTo(ev, e.id) as Array<SimEvent & { t: number }>;
    expect(hit).toHaveLength(1);
    expect(hit[0]).toMatchObject({ amount: 20, source: w.hero.id });
    const end = ev.find((x) => x.type === 'projectileEnd') as { id: number; t: number };
    expect(end.id).toBe(proj.id);
    expect(end.t).toBe(hit[0].t);
    expect(w.projectiles).toEqual([]);
    expect(w.heroState.rage).toBe(0);
    expect(w.heroState.cooldowns.shield_throw).toBeCloseTo(t0 + 10, 6);
  });

  it('projectile ignores dead or reset target', () => {
    for (const kill of ['dead', 'removed'] as const) {
      const w = setup();
      const e = enemy(w, -6, 6 + 15);
      const other = w.addEntity('thug', { x: -6, z: 4 }, { maxHp: 100, radius: 0.4 });
      w.heroState.rage = 10;
      const ev = run(w, ticksFor(0.35), press('shield_throw'));
      const proj = ev.find((x) => x.type === 'projectile') as { id: number };
      expect(proj).toBeTruthy();
      if (kill === 'dead') dealDamage(w, other.id, e.id, 1000);
      else w.entities.delete(e.id);
      const after = run(w, ticksFor(2));
      expect(after.filter((x) => x.type === 'damage' && x.source === w.hero.id)).toEqual([]);
      expect(after).toContainEqual(expect.objectContaining({ type: 'projectileEnd', id: proj.id }));
      expect(w.projectiles).toEqual([]);
    }
  });
});

describe('auto-attack', () => {
  it('hits a live target at 2 m every 2.0 s; on death the target clears and swings stop', () => {
    const w = setup();
    const e = enemy(w, -6, 8, 33); // exactly three hits of 12..16
    const ev = run(w, ticksFor(8), idle({ target: e.id }));
    const set = 1 * TICK;
    const hits = damageTo(ev, e.id) as Array<Extract<SimEvent, { type: 'damage' }> & { t: number }>;
    expect(hits.length).toBe(3);
    expect(hits[0].t - set).toBeGreaterThanOrEqual(0.35 - 1e-6);
    expect(hits[0].t - set).toBeLessThan(0.35 + TICK);
    for (let i = 1; i < hits.length; i++) expect(hits[i].t - hits[i - 1].t).toBeCloseTo(2.0, 5);
    for (const h of hits) {
      expect(h.amount).toBeGreaterThanOrEqual(12);
      expect(h.amount).toBeLessThanOrEqual(16);
      expect(h.blocked).toBe(false);
    }
    expect(ev).toContainEqual(expect.objectContaining({ type: 'death', entity: e.id }));
    expect(e.alive).toBe(false);
    expect(e.hp).toBe(0);
    expect(w.heroState.target).toBeNull();
    expect(w.heroState.rage).toBe(24); // +8 per hit
    const deathT = ev.find((x) => x.type === 'death')!.t;
    expect(ev.filter((x) => x.type === 'damage' && x.t > deathT)).toEqual([]);
    expect(w.hero.anim.clip).toBe('attack');
    expect(w.hero.anim.startedAt).toBeLessThan(deathT);
  });

  it('no swing while the target is out of range; starts when it comes within 2.5 m', () => {
    const w = setup();
    const e = enemy(w, -6, 9);
    let ev = run(w, ticksFor(3), idle({ target: e.id }));
    expect(damageTo(ev, e.id)).toEqual([]);
    e.pos = { x: -6, z: 8.4 };
    ev = run(w, ticksFor(0.5));
    expect(damageTo(ev, e.id)).toHaveLength(1);
  });

  it('keeps swinging during the GCD', () => {
    const w = setup();
    const e = enemy(w, -6, 8);
    w.heroState.rage = 15;
    const ev = run(w, ticksFor(1), press('shield_bash', { target: e.id }));
    expect(damageTo(ev, e.id).map((d) => d.amount).filter((a) => a !== 30)).toHaveLength(1);
  });
});

describe('hero animation', () => {
  it('an auto swing does not cut an ability clip short, but still deals its damage', () => {
    const w = setup();
    const e = enemy(w, -6, 8);
    w.heroState.rage = 15;
    const ev = run(w, ticksFor(0.5), press('shield_bash'));
    const t0 = ev.find((x) => x.type === 'ability')!.t;
    expect(w.hero.anim).toEqual({ clip: 'shield_bash', startedAt: t0 });
    expect(damageTo(ev, e.id)).toHaveLength(2); // bash + the swing that started one tick later
    run(w, ticksFor(2));
    expect(w.hero.anim.clip).toBe('attack'); // the next swing plays normally
  });
});

describe('facing the target', () => {
  const yawTo = (w: World, x: number, z: number) => Math.atan2(x - w.hero.pos.x, z - w.hero.pos.z);

  it('an auto swing with the stick idle turns the hero towards the target at the normal turn rate', () => {
    const w = setup({ x: -6, z: 6 }, 0); // facing +z
    const e = enemy(w, -4, 6); // +x, 2 m: wanted yaw pi/2
    run(w, 1, idle({ target: e.id }));
    expect(w.hero.anim.clip).toBe('attack');
    expect(w.hero.yaw).toBeCloseTo(12 * TICK, 9); // HERO_TURN_RATE per tick
    run(w, 3);
    expect(w.hero.yaw).toBeCloseTo(yawTo(w, -4, 6), 9);
    run(w, ticksFor(3));
    expect(w.hero.yaw).toBeCloseTo(Math.PI / 2, 9);
  });

  it('a targeted ability with the stick idle turns the hero towards its target', () => {
    const w = setup({ x: -6, z: 6 }, 0);
    const e = enemy(w, -6 - 10, 6); // -x, 10 m (shield throw range)
    w.heroState.rage = 10;
    run(w, 1, press('shield_throw', { target: e.id }));
    expect(w.hero.yaw).toBeCloseTo(-12 * TICK, 9);
    run(w, 5);
    expect(w.hero.yaw).toBeCloseTo(-Math.PI / 2, 9);
  });

  it('the stick wins over the target', () => {
    const w = setup({ x: -6, z: 6 }, 0);
    const e = enemy(w, -4, 6);
    run(w, 10, idle({ target: e.id, move: { x: 0, z: -1 } })); // stick down = +z with cameraYaw 0
    expect(w.hero.yaw).toBeCloseTo(0, 9);
  });

  it('clearing the target stops the turning', () => {
    const w = setup({ x: -6, z: 6 }, 0);
    const e = enemy(w, -4, 6);
    run(w, 1, idle({ target: e.id }));
    expect(w.hero.yaw).toBeCloseTo(12 * TICK, 9);
    run(w, 5, idle({ target: 'clear' }));
    expect(w.faceTarget).toBeNull();
    expect(w.hero.yaw).toBeCloseTo(12 * TICK, 9);
  });

  it('no turning without a swing or a press (target out of reach, stick idle)', () => {
    const w = setup({ x: -6, z: 6 }, 0);
    const e = enemy(w, -6 + 8, 6); // 8 m: no auto swing
    run(w, 10, idle({ target: e.id }));
    expect(w.hero.yaw).toBe(0);
  });
});

describe('targeting commands', () => {
  it('target sets only a live non-hero entity; clear clears; null keeps', () => {
    const w = setup();
    const e = enemy(w, -6, 12);
    const dead = enemy(w, -6, 13);
    dead.alive = false;
    run(w, 1, idle({ target: w.hero.id }));
    expect(w.heroState.target).toBeNull();
    run(w, 1, idle({ target: dead.id }));
    expect(w.heroState.target).toBeNull();
    run(w, 1, idle({ target: 999 }));
    expect(w.heroState.target).toBeNull();
    run(w, 1, idle({ target: e.id }));
    expect(w.heroState.target).toBe(e.id);
    run(w, 1, idle({ target: null }));
    expect(w.heroState.target).toBe(e.id);
    run(w, 1, idle({ target: 'clear' }));
    expect(w.heroState.target).toBeNull();
  });
});

describe('damage path', () => {
  it('shield wall: an enemy hit of 20 is reduced to 8 (blocked hits to 4)', () => {
    const w = setup();
    const crab = enemy(w, -6, 8);
    run(w, 1, press('shield_wall'));
    w.rng = () => 0.99; // no block
    expect(dealDamage(w, crab.id, w.hero.id, 20)).toBe(8);
    expect(w.events.at(-1)).toEqual({ type: 'damage', source: crab.id, target: w.hero.id, amount: 8, blocked: false, crit: false });
    w.rng = () => 0; // block
    expect(dealDamage(w, crab.id, w.hero.id, 20)).toBe(4);
    expect(w.events.at(-1)).toMatchObject({ amount: 4, blocked: true });
    expect(w.hero.hp).toBe(240 - 12);
    run(w, ticksFor(8) + 1);
    w.rng = () => 0.99;
    expect(dealDamage(w, crab.id, w.hero.id, 20)).toBe(20); // wall over
  });

  it('hero takes damage: block halves, Wut +1 per 5 taken (fractional), combat time updates', () => {
    const w = setup();
    const crab = enemy(w, -6, 8);
    run(w, 30);
    w.rng = () => 0.99;
    expect(dealDamage(w, crab.id, w.hero.id, 7)).toBe(7);
    expect(w.heroState.rage).toBeCloseTo(1.4, 9);
    expect(w.heroState.lastCombatAt).toBe(w.time);
    w.rng = () => 0.19; // < 20 % -> blocked
    expect(dealDamage(w, crab.id, w.hero.id, 9)).toBe(5); // 4.5 rounds to 5
    expect(w.heroState.rage).toBeCloseTo(2.4, 9);
    expect(w.hero.hp).toBe(240 - 12);
  });

  it('only the hero blocks; enemies take full damage', () => {
    const w = setup();
    const crab = enemy(w, -6, 8);
    w.rng = () => 0;
    expect(dealDamage(w, w.hero.id, crab.id, 13)).toBe(13);
    expect(w.events.at(-1)).toMatchObject({ blocked: false });
  });

  it('lethal damage clamps hp at 0, kills and emits death once; dead targets take no more damage', () => {
    const w = setup();
    const crab = enemy(w, -6, 8, 10);
    w.heroState.target = crab.id;
    dealDamage(w, w.hero.id, crab.id, 30);
    expect(crab.hp).toBe(0);
    expect(crab.alive).toBe(false);
    expect(w.events.filter((e) => e.type === 'death')).toEqual([{ type: 'death', entity: crab.id }]);
    expect(w.heroState.target).toBeNull();
    expect(dealDamage(w, w.hero.id, crab.id, 30)).toBe(0);
    expect(w.events.filter((e) => e.type === 'death')).toHaveLength(1);
  });

  it('Wut decay: 50 Wut, 4 s without combat, then 2 s -> 44', () => {
    const w = setup();
    w.heroState.rage = 50;
    w.heroState.lastCombatAt = w.time;
    run(w, ticksFor(4));
    expect(w.heroState.rage).toBeCloseTo(50, 6);
    run(w, ticksFor(2));
    expect(w.heroState.rage).toBeCloseTo(44, 6);
    run(w, ticksFor(30));
    expect(w.heroState.rage).toBe(0);
  });

  it('rage never exceeds 100', () => {
    const w = setup();
    const crab = enemy(w, -6, 8);
    w.heroState.rage = 99;
    w.rng = () => 0.99;
    dealDamage(w, crab.id, w.hero.id, 50);
    expect(w.heroState.rage).toBe(100);
  });
});

describe('determinism', () => {
  it('same seed and commands give the same events', () => {
    const go = () => {
      const w = setup();
      const e = enemy(w, -6, 8);
      w.heroState.rage = 100;
      const out: unknown[] = [];
      out.push(...run(w, 10, idle({ target: e.id })));
      out.push(...run(w, 40, press('thunder_clap')));
      for (let i = 0; i < 20; i++) dealDamage(w, e.id, w.hero.id, 11);
      out.push(w.hero.hp, e.hp, w.heroState.rage);
      return out;
    };
    expect(go()).toEqual(go());
  });
});
