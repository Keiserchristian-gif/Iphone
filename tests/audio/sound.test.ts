import { describe, expect, it } from 'vitest';
import { sfxForEvents } from '../../src/audio/sound';
import type { SimEvent } from '../../src/sim/types';

const kinds: Record<number, string> = { 1: 'hero', 2: 'crab', 3: 'thug', 4: 'boss' };
const kindOf = (id: number) => kinds[id];

describe('sound: sim events to effects', () => {
  it('a swing slashes, a landed blow hits (crit louder), a crab also hisses', () => {
    const ev: SimEvent[] = [
      { type: 'swing', combo: 0, yaw: 0, target: 2 },
      { type: 'damage', source: 1, target: 2, amount: 20, crit: false, kind: 'basic' as never },
      { type: 'damage', source: 1, target: 3, amount: 40, crit: true, kind: 'basic' as never },
    ];
    expect(sfxForEvents(ev, 1, kindOf)).toEqual(['slash', 'hit', 'crab_hit', 'crit']);
  });

  it('the hero taking damage grunts; abilities have their own sounds', () => {
    const ev: SimEvent[] = [
      { type: 'damage', source: 3, target: 1, amount: 10, crit: false, kind: 'basic' as never },
      { type: 'ability', ability: 'dash' },
      { type: 'ability', ability: 'whirl' },
      { type: 'ability', ability: 'glaive' },
      { type: 'ability', ability: 'demon' },
      { type: 'ability', ability: 'potion' },
    ];
    expect(sfxForEvents(ev, 1, kindOf)).toEqual(['hurt', 'dash', 'spin', 'throw', 'demon', 'potion']);
  });

  it('enemies die with a crunch, the boss roars on aggro and on death; the hero dying is silent here', () => {
    const ev: SimEvent[] = [
      { type: 'death', entity: 2 },
      { type: 'death', entity: 1 },
      { type: 'aggro', group: 'boss_arena' },
      { type: 'aggro', group: 'beach_crabs_1' },
      { type: 'death', entity: 4 },
    ];
    expect(sfxForEvents(ev, 1, kindOf)).toEqual(['enemy_death', 'boss_roar', 'boss_roar']);
  });
});
