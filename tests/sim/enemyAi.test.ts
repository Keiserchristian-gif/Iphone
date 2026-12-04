import { describe, expect, it } from 'vitest';
import { World } from '../../src/sim/world';
import { dealDamage } from '../../src/sim/combat';
import { inTelegraph, knockEnemy } from '../../src/sim/enemyAi';
import { ENEMIES, ENEMY_AI, type EncounterGroup, type EnemyKind } from '../../src/data/enemies';
import { grottoEntrance } from '../../src/data/encounters/grottoEntrance';
import { TICK, type SimEvent } from '../../src/sim/types';
import { NavGrid, type Vec2 } from '../../src/sim/navGrid';
import { grottoGrid, idle, run, testGrid, ticksFor } from './fixtures';

/** A group of `kind` members, one per spawn index. */
function group(id: string, kind: EnemyKind, spawns: number[], aggroRadius = 9): EncounterGroup {
  return { id, members: spawns.map((spawn) => ({ kind, spawn })), aggroRadius };
}

function setup(hero: Vec2, groups: EncounterGroup[], spawns: Vec2[], yaw = 0): World {
  const w = new World(testGrid(), 11, { pos: hero, yaw });
  w.spawnEncounter(groups, spawns);
  return w;
}

const dist = (a: Vec2, b: Vec2) => Math.hypot(a.x - b.x, a.z - b.z);
const aggros = (ev: SimEvent[]) => ev.filter((e) => e.type === 'aggro').map((e) => (e as { group: string }).group);

describe('enemy definitions', () => {
  it('crab and thug use the brief values and carry German names', () => {
    expect(ENEMIES.crab).toEqual({
      kind: 'crab', name: 'Krabbenwesen', maxHp: 60, speed: 2.2, radius: 0.5, bodyRadius: 1.0,
      attack: { min: 16, max: 22, range: 2.0, reach: 2.6, arc: 2.0, windup: 0.66, active: 0.2, recovery: 1.0 },
      interruptChance: 0.4, knockbackTaken: 1,
    });
    expect(ENEMIES.thug).toEqual({
      kind: 'thug', name: 'Schmuggler-Schläger', maxHp: 110, speed: 2.5, radius: 0.4, bodyRadius: 0.45,
      attack: { min: 22, max: 28, range: 1.5, reach: 2.1, arc: 2.0, windup: 0.66, active: 0.2, recovery: 1.0 },
      interruptChance: 0.15, knockbackTaken: 0.5,
    });
    // melee enemies move at well under half of the hero's 7 m/s: she can always reposition
    for (const k of ['crab', 'thug'] as const) expect(ENEMIES[k].speed / 7).toBeLessThan(0.5);
  });

  it('spawnEncounter creates full-HP idle enemies at their spawns', () => {
    const spawns = [{ x: 4, z: -8 }, { x: 4, z: -6 }];
    const w = setup({ x: -8, z: -8 }, [group('a', 'crab', [0]), group('b', 'thug', [1])], spawns);
    expect(w.enemies).toHaveLength(2);
    const [c, t] = w.enemies;
    expect(c.entity).toMatchObject({ kind: 'crab', hp: 60, maxHp: 60, radius: 0.5, alive: true, pos: { x: 4, z: -8 } });
    expect(t.entity).toMatchObject({ kind: 'thug', hp: 110, maxHp: 110, radius: 0.4, alive: true, pos: { x: 4, z: -6 } });
    expect(c.state).toBe('idle');
    expect(c.group.id).toBe('a');
    expect(w.entities.get(c.entity.id)).toBe(c.entity);
  });

  it('members sharing a spawn are offset around it on fitting cells, deterministically', () => {
    const spawns = [{ x: -6, z: 6 }];
    const make = () => setup({ x: -8, z: -8 }, [group('a', 'crab', [0, 0, 0])], spawns);
    const w = make();
    const ps = w.enemies.map((e) => e.entity.pos);
    for (const p of ps) {
      expect(w.nav.canStand(p, 0.5)).toBe(true);
      // three bodies of 1.0 m (+ 0.05 m each) on a ring: 1.05 / sin(60 deg) x 1.05 = 1.27 m
      expect(dist(p, spawns[0])).toBeLessThanOrEqual(1.28);
    }
    const need = 2 * ENEMIES.crab.bodyRadius + ENEMY_AI.spawnClearance;
    for (let i = 0; i < ps.length; i++) for (let k = i + 1; k < ps.length; k++) expect(dist(ps[i], ps[k])).toBeGreaterThanOrEqual(need - 1e-9);
    expect(make().enemies.map((e) => e.entity.pos)).toEqual(ps);
  });

  it('on the committed grotto grid every two enemies stand with their drawn bodies apart at spawn (and stay so idle)', () => {
    const nav = grottoGrid();
    const hs = nav.heroSpawn!;
    const w = new World(nav, 3, { pos: { x: hs.x, z: hs.z }, yaw: hs.yaw });
    w.spawnEncounter(grottoEntrance, nav.enemySpawns);
    const check = () => {
      const es = w.enemies;
      for (let i = 0; i < es.length; i++) {
        expect(nav.canStand(es[i].entity.pos, es[i].def.radius), es[i].group.id).toBe(true);
        for (let k = i + 1; k < es.length; k++) {
          const need = es[i].def.bodyRadius + es[k].def.bodyRadius;
          expect(dist(es[i].entity.pos, es[k].entity.pos), `${es[i].group.id}#${i} - ${es[k].group.id}#${k}`).toBeGreaterThanOrEqual(need);
        }
      }
    };
    check();
    const homes = w.enemies.map((e) => ({ ...e.entity.pos }));
    run(w, ticksFor(2)); // idle: separation must not shove anybody off home
    expect(w.enemies.map((e) => e.entity.pos)).toEqual(homes);
    check();
  });
});

describe('group pull', () => {
  it('an idle group ignores the hero at 12 m and pulls entirely when the hero comes within 9 m of one crab', () => {
    const spawns = [{ x: 4, z: -8 }, { x: 4.5, z: -6.8 }, { x: 5, z: -8.5 }];
    const w = setup({ x: -8, z: -8 }, [group('a', 'crab', [0, 1, 2])], spawns);
    const ev = run(w, ticksFor(2));
    expect(aggros(ev)).toEqual([]);
    for (const e of w.enemies) {
      expect(e.state).toBe('idle');
      expect(e.entity.pos).toEqual(e.home);
    }
    // walk towards +x until the group pulls
    let pulledAt: number | null = null;
    let prevD = dist(w.hero.pos, spawns[0]);
    for (let i = 0; i < ticksFor(2) && pulledAt === null; i++) {
      w.step(idle({ move: { x: 1, z: 0 } }));
      const d = dist(w.hero.pos, spawns[0]);
      if (aggros(w.events).length) {
        expect(aggros(w.events)).toEqual(['a']);
        expect(d).toBeLessThanOrEqual(9);
        expect(prevD).toBeGreaterThan(9);
        pulledAt = w.time;
      }
      prevD = d;
    }
    expect(pulledAt).not.toBeNull();
    for (const e of w.enemies) expect(e.state).not.toBe('idle');
    expect(w.groups[0].aggroed).toBe(true);
    expect(aggros(run(w, ticksFor(2)))).toEqual([]); // once
  });

  it('damaging one member at 15 m pulls its whole group but not another group', () => {
    const spawns = [{ x: -8, z: 7 }, { x: -7, z: 7.5 }, { x: -9, z: 7.5 }, { x: 8, z: -8 }, { x: 8, z: -6.5 }, { x: 7.5, z: -9 }];
    const w = setup({ x: -8, z: -8 }, [group('a', 'crab', [0, 1, 2]), group('b', 'crab', [3, 4, 5])], spawns);
    const target = w.enemies[0].entity;
    dealDamage(w, w.hero.id, target.id, 20);
    const ev = run(w, ticksFor(2));
    expect(aggros(ev)).toEqual(['a']);
    for (const e of w.enemies.slice(0, 3)) expect(e.state).not.toBe('idle');
    for (const e of w.enemies.slice(3)) {
      expect(e.state).toBe('idle');
      expect(e.entity.pos).toEqual(e.home);
    }
  });

  it('pullGroup pulls a group by id (emits aggro once)', () => {
    const w = setup({ x: -8, z: -8 }, [group('a', 'crab', [0])], [{ x: 8, z: 8 }]);
    w.pullGroup('a');
    w.pullGroup('a');
    const ev = run(w, 1);
    expect(aggros(ev)).toEqual(['a']);
    expect(w.enemies[0].state).toBe('chase');
  });
});

describe('enemy attacks', () => {
  it('a crab in range winds up for 0.66 s (facing locked), hits, then rests: one blow every ~1.86 s', () => {
    const w = setup({ x: -6, z: 6 }, [group('a', 'crab', [0])], [{ x: -6, z: 7.5 }]);
    w.rng = () => 0.5;
    const crab = w.enemies[0];
    const windups: number[] = [];
    const hits: Array<Extract<SimEvent, { type: 'damage' }> & { t: number }> = [];
    for (let i = 0; i < ticksFor(6); i++) {
      w.step(idle());
      if (crab.windupAt === w.time) windups.push(w.time);
      if (crab.hitAt !== null) expect(crab.entity.yaw).toBe(crab.attackYaw);
      for (const e of w.events) if (e.type === 'damage' && e.target === w.hero.id) hits.push({ ...e, t: w.time });
    }
    expect(windups.length).toBe(4); // ~0, 1.87, 3.73, 5.6
    for (let i = 1; i < windups.length; i++) expect(windups[i] - windups[i - 1]).toBeCloseTo(0.66 + 0.2 + 1.0, 1);
    expect(hits).toHaveLength(windups.length - (windups[windups.length - 1] + 0.66 > w.time ? 1 : 0));
    for (let i = 0; i < hits.length; i++) {
      expect(hits[i].source).toBe(crab.entity.id);
      expect(hits[i].t - windups[i]).toBeCloseTo(0.66, 1);
      expect(hits[i].amount).toBe(Math.round(19 * 0.8));
    }
    // the clip's blow (0.35 s in) meets the end of the wind-up
    expect(crab.entity.anim.clip).toBe('attack');
  });

  it('the telegraph is a cone: stepping out of it (or behind the crab) before the end avoids the hit', () => {
    const w = setup({ x: -6, z: 6 }, [group('a', 'crab', [0])], [{ x: -6, z: 7.6 }]);
    const crab = w.enemies[0];
    run(w, 2);
    expect(crab.hitAt).not.toBeNull();
    expect(inTelegraph(w, crab)).toBe(true);
    // the cone points at the hero (-z); she walks out sideways, 3 m along +x in 0.57 s
    const ev = run(w, ticksFor(0.6), idle({ move: { x: 1, z: 0 } }), idle({ move: { x: 1, z: 0 } }));
    expect(ev.filter((e) => e.type === 'damage' && e.target === w.hero.id)).toEqual([]);
    expect(inTelegraph(w, crab)).toBe(false);
  });

  it('a hero hit interrupts a wind-up with 40 % chance (world rng) and the enemy rests 0.5 s', () => {
    for (const [roll, cancelled] of [[0.39, true], [0.41, false]] as const) {
      const w = setup({ x: -6, z: 6 }, [group('a', 'crab', [0])], [{ x: -6, z: 7.6 }]);
      const crab = w.enemies[0];
      run(w, 2);
      expect(crab.hitAt).not.toBeNull();
      w.rng = () => roll;
      const ev = run(w, ticksFor(0.2), idle({ attack: true }), idle({ attack: true }));
      expect(ev.some((e) => e.type === 'interrupt')).toBe(cancelled);
      if (cancelled) {
        expect(crab.hitAt).toBeNull();
        expect(crab.entity.anim.clip).toBe('hit');
        expect(crab.nextSwingAt).toBeGreaterThanOrEqual(w.time + 0.2);
      }
    }
  });

  it('knockback pushes an enemy away and is clamped by the nav grid', () => {
    const w = setup({ x: -3.4, z: 0 }, [group('a', 'thug', [0])], [{ x: -1.9, z: -3 }]);
    const thug = w.enemies[0];
    knockEnemy(w, thug, { x: -3, z: -3 }, 0.9); // shoved +x, straight at the block x in [-1, 1)
    run(w, ticksFor(1));
    expect(thug.entity.pos.x).toBeLessThanOrEqual(-1 - thug.def.radius + 1e-6);
    expect(w.nav.canStand(thug.entity.pos, thug.def.radius)).toBe(true);
    // in the open a 0.9 m push moves a thug (half knockback taken) ~0.45 m
    const w2 = setup({ x: -8, z: 8 }, [group('a', 'thug', [0])], [{ x: -5, z: 5 }]);
    const t2 = w2.enemies[0];
    const p0 = { ...t2.entity.pos };
    knockEnemy(w2, t2, { x: -6, z: 5 }, 0.9);
    w2.groups[0].aggroed = true; // so it does not walk
    t2.state = 'dead' as never;
    run(w2, ticksFor(1));
    expect(t2.entity.pos.x - p0.x).toBeCloseTo(0.45, 1);
  });

  it('no swing while the hero is dead', () => {
    const w = setup({ x: -6, z: 6 }, [group('a', 'crab', [0])], [{ x: -6, z: 7.5 }]);
    const crab = w.enemies[0].entity;
    run(w, 2);
    dealDamage(w, crab.id, w.hero.id, 10_000);
    const ev = run(w, ticksFor(2.5));
    expect(ev.filter((e) => e.type === 'damage')).toEqual([]);
    expect(crab.anim.startedAt).toBeLessThan(0.5);
  });
});

describe('enemy animation', () => {
  it('hit when damaged (not while attacking), death on death; dead enemies stay put', () => {
    const w = setup({ x: -8, z: -8 }, [group('a', 'crab', [0, 1])], [{ x: 4, z: -8 }, { x: -6.5, z: -8 }]);
    const far = w.enemies[0];
    dealDamage(w, w.hero.id, far.entity.id, 10);
    run(w, 1);
    expect(far.entity.anim).toEqual({ clip: 'hit', startedAt: w.time });
    expect(far.group.aggroed).toBe(true);
    // the near crab swings at once (1.5 m away); damage during the swing keeps the attack clip
    const near = w.enemies[1].entity;
    expect(near.anim.clip).toBe('attack');
    const swingAt = near.anim.startedAt;
    dealDamage(w, w.hero.id, near.id, 5);
    run(w, 1);
    expect(near.anim).toEqual({ clip: 'attack', startedAt: swingAt });
    dealDamage(w, w.hero.id, near.id, 1000);
    run(w, 1);
    expect(near.anim).toEqual({ clip: 'death', startedAt: w.time });
    expect(w.enemies[1].state).toBe('dead');
    const pos = { ...near.pos };
    run(w, ticksFor(3));
    expect(near.pos).toEqual(pos);
    expect(near.anim.clip).toBe('death');
  });
});

describe('movement', () => {
  it('enemy paths around an obstacle: reaches the hero within 10 s, never on a blocked cell', () => {
    // block x in [-1, 1), z in [-2, 2) between the crab at (0, 4) and the hero at (0, -4)
    const w = setup({ x: 0, z: -4 }, [group('a', 'crab', [0])], [{ x: 0, z: 4 }]);
    const e = w.enemies[0];
    let reachedAt: number | null = null;
    for (let i = 0; i < ticksFor(10) && reachedAt === null; i++) {
      w.step(idle());
      expect(w.nav.walkable(e.entity.pos.x, e.entity.pos.z)).toBe(true);
      if (dist(e.entity.pos, w.hero.pos) <= ENEMIES.crab.attack.range + 1e-9) reachedAt = w.time;
    }
    expect(reachedAt).not.toBeNull();
    run(w, ticksFor(1));
    expect(e.state).toBe('attack');
  });

  it('two crabs chasing the same hero keep their drawn bodies apart (2 x bodyRadius 1.0 m)', () => {
    const w = setup({ x: -6, z: -6 }, [group('a', 'crab', [0, 1])], [{ x: 1, z: -6.5 }, { x: 1, z: -5.5 }]);
    const [a, b] = w.enemies.map((e) => e.entity);
    let min = Infinity;
    for (let i = 0; i < ticksFor(5); i++) {
      w.step(idle());
      min = Math.min(min, dist(a.pos, b.pos));
      expect(w.nav.walkable(a.pos.x, a.pos.z) && w.nav.walkable(b.pos.x, b.pos.z)).toBe(true);
    }
    expect(min).toBeGreaterThanOrEqual(2 * ENEMIES.crab.bodyRadius - 0.05);
    for (const c of [a, b]) {
      expect(dist(c.pos, w.hero.pos)).toBeLessThanOrEqual(ENEMIES.crab.attack.range + 1e-9);
      expect(dist(c.pos, w.hero.pos)).toBeGreaterThanOrEqual(ENEMIES.crab.bodyRadius + w.hero.radius - 1e-9);
    }
  });

  it('dead enemies are not pushed and do not block', () => {
    const w = setup({ x: -6, z: -6 }, [group('a', 'crab', [0, 1])], [{ x: -6, z: -4.4 }, { x: -6, z: -3 }]);
    const [dead, live] = w.enemies.map((e) => e.entity);
    dealDamage(w, w.hero.id, dead.id, 1000);
    const deadPos = { ...dead.pos };
    run(w, ticksFor(3));
    expect(dead.pos).toEqual(deadPos);
    // the live crab walked through the corpse to melee range
    expect(dist(live.pos, w.hero.pos)).toBeLessThanOrEqual(ENEMIES.crab.attack.range + 1e-9);
  });

  it('replans are staggered: at most 3 findPath calls per tick with all 9 grotto enemies chasing', () => {
    const nav = grottoGrid();
    const hs = nav.heroSpawn!;
    const w = new World(nav, 3, { pos: { x: hs.x, z: hs.z }, yaw: hs.yaw });
    w.spawnEncounter(grottoEntrance, nav.enemySpawns);
    let calls = 0;
    const orig = nav.findPath.bind(nav);
    nav.findPath = (a, b, r) => { calls++; return orig(a, b, r); };
    for (const g of grottoEntrance) w.pullGroup(g.id);
    let max = 0, total = 0;
    for (let i = 0; i < ticksFor(3); i++) {
      calls = 0;
      w.step(idle({ move: { x: 0, z: i % 60 < 30 ? 1 : -1 } }));
      max = Math.max(max, calls);
      total += calls;
    }
    expect(max).toBeLessThanOrEqual(3);
    expect(total).toBeGreaterThan(9); // everybody planned, more than once
  });

  it('replan rate: 9 chasing enemies with a moving hero plan at most ~30 paths per second', () => {
    const nav = grottoGrid();
    const hs = nav.heroSpawn!;
    const w = new World(nav, 3, { pos: { x: hs.x, z: hs.z }, yaw: hs.yaw });
    w.spawnEncounter(grottoEntrance, nav.enemySpawns);
    let calls = 0;
    const orig = nav.findPath.bind(nav);
    nav.findPath = (a, b, r) => { calls++; return orig(a, b, r); };
    for (const g of grottoEntrance) w.pullGroup(g.id);
    run(w, ticksFor(1)); // the initial plans
    calls = 0;
    // run in a ~3 m circle so the hero moves > 1 m every 0.22 s and most enemies keep chasing
    const secs = 4;
    let chasing = 0;
    for (let i = 0; i < ticksFor(secs); i++) {
      const a = (i * 2 * Math.PI) / ticksFor(4);
      w.step(idle({ move: { x: Math.cos(a), z: Math.sin(a) } }));
      chasing += w.enemies.filter((e) => e.state === 'chase').length;
    }
    expect(chasing / ticksFor(secs)).toBeGreaterThan(6);
    expect(calls / secs).toBeLessThanOrEqual(30);
  });
});

/** 20 m x 20 m at 0.1 m cells, all walkable except a wall at z in [-3, 1) with a dead-end slot 0.9 m wide
 *  (x in [-0.45, 0.45)) cut 3.5 m deep into it from z = 1 down to z = -2.5. */
function slotGrid(): NavGrid {
  const n = 200, cell = 0.1, o = -10;
  const cells = new Uint8Array(n * n).fill(1);
  for (let iz = 0; iz < n; iz++) {
    const z = o + (iz + 0.5) * cell;
    for (let ix = 0; ix < n; ix++) {
      const x = o + (ix + 0.5) * cell;
      const wall = z >= -3 && z < 1;
      const slot = x >= -0.45 && x < 0.45 && z >= -2.5 && z < 1;
      if (wall && !slot) cells[iz * n + ix] = 0;
    }
  }
  return NavGrid.fromCells(o, o, cell, n, n, cells);
}

describe('stuck in chase', () => {
  it('a crab that cannot enter the hero\'s narrow slot still swings within 3 s', () => {
    const nav = slotGrid();
    const hero = { x: 0, z: -1.3 }; // 2.3 m deep in the 0.9 m slot: fits the hero (0.4), not a crab (0.5)
    expect(nav.canStand(hero, 0.4)).toBe(true);
    expect(nav.canStand(hero, 0.5)).toBe(false);
    const w = new World(nav, 5, { pos: hero, yaw: 0 });
    w.spawnEncounter([group('a', 'crab', [0])], [{ x: 0, z: 5 }]);
    const crab = w.enemies[0].entity;
    let swungAt: number | null = null;
    for (let i = 0; i < ticksFor(6) && swungAt === null; i++) {
      w.step(idle());
      if (crab.anim.clip === 'attack') swungAt = w.time;
    }
    expect(swungAt).not.toBeNull();
    // it arrives at the slot mouth (~2.5 m from the hero, beyond its 2.0 m stop) after ~1.2 s;
    // the stuck rule needs 0.5 s more
    expect(swungAt!).toBeLessThan(3);
    const d = dist(crab.pos, w.hero.pos);
    const { range } = ENEMIES.crab.attack;
    expect(d).toBeGreaterThan(range - ENEMY_AI.approachSlack);
    expect(d).toBeLessThanOrEqual(range + ENEMY_AI.stuckRangeSlack + 1e-6);
    expect(w.enemies[0].stuckAttack).toBe(true);
    const before = w.hero.hp;
    run(w, ticksFor(2));
    expect(w.hero.hp).toBeLessThan(before); // the swings land
  });

  it('crowding: in a corner every crab within range + 0.6 m swings within 3 s; crowded-out crabs hold still', () => {
    const hero = { x: -9.5, z: -9.5 };
    const spawns = [{ x: -4, z: -9.5 }, { x: -4, z: -8 }, { x: -5, z: -6.5 }, { x: -6.5, z: -5 }, { x: -8, z: -4 }, { x: -9.5, z: -4 }];
    const w = setup(hero, [group('a', 'crab', [0, 1, 2, 3, 4, 5])], spawns);
    const swung = new Set<number>();
    for (let i = 0; i < ticksFor(5); i++) {
      w.step(idle());
      for (const e of w.enemies) if (e.entity.anim.clip === 'attack') swung.add(e.entity.id);
    }
    const reach = ENEMIES.crab.attack.range + ENEMY_AI.stuckRangeSlack + 1e-6;
    const engaged = w.enemies.filter((e) => dist(e.entity.pos, w.hero.pos) <= reach);
    // two 1 m-radius crab bodies fit in the quarter disc round a hero in a corner (six fit in the open)
    expect(engaged.length).toBeGreaterThanOrEqual(2);
    for (const e of engaged) expect(swung.has(e.entity.id), `crab at ${dist(e.entity.pos, w.hero.pos).toFixed(2)} m`).toBe(true);
    // the rest queue behind them: the chase step and the separation push cancel, no jitter
    let maxStep = 0;
    for (let i = 0; i < ticksFor(1); i++) {
      const before = w.enemies.map((e) => ({ ...e.entity.pos }));
      w.step(idle());
      w.enemies.forEach((e, j) => { maxStep = Math.max(maxStep, dist(before[j], e.entity.pos)); });
    }
    expect(maxStep).toBeLessThan(0.005);
  });

  it('in the open six crabs ring the hero, all swing, bodies apart', () => {
    const hero = { x: -5, z: 4 }; // open floor, clear of the test grid's block and pocket
    const spawns = [0, 1, 2, 3, 4, 5].map((i) => ({ x: hero.x + 4 * Math.sin(i * 1.05), z: hero.z + 4 * Math.cos(i * 1.05) }));
    const w = setup(hero, [group('a', 'crab', [0, 1, 2, 3, 4, 5])], spawns);
    const swung = new Set<number>();
    for (let i = 0; i < ticksFor(5); i++) {
      w.step(idle());
      for (const e of w.enemies) if (e.entity.anim.clip === 'attack') swung.add(e.entity.id);
    }
    expect(swung.size).toBe(6);
    const es = w.enemies.map((e) => e.entity);
    for (let i = 0; i < es.length; i++) for (let k = i + 1; k < es.length; k++) {
      expect(dist(es[i].pos, es[k].pos)).toBeGreaterThanOrEqual(2 * ENEMIES.crab.bodyRadius - 0.05);
    }
  });
});
