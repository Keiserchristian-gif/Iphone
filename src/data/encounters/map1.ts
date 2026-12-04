/**
 * Map 1 „Echo-Grotte“ (entrance wing, tools/blender/build_map1.py): eight packs (47 enemies) along the path from the
 * beach to the boss arena. Spawn indices refer to the 27 `EnemySpawn_*` of src/data/nav/map1_nav.json
 * (in the order of build_map1.py's SECTIONS packs; glTF x/z).
 *
 *  0- 2 beach_crabs      Strand: by the tide pools, 9 m and more from HeroSpawn (-51, 12)
 *  3- 5 camp_thugs_west  Lager, west half
 *  6- 8 camp_thugs_east  Lager, east half by the tunnel mouth
 *  9-11 hideout_thugs    Versteck: the side loop north of the camp (optional)
 * 12-15 cave_thugs       Stollen: the crystal cave
 * 16-18 terrace_crabs    Halle: the west terrace by the water
 * 19-22 island_crabs     Halle: the island in the middle of the causeway
 * 23-26 arena_guard      Arena mouth: the last pack before the boss
 *
 * Packs of 4-8 (the heroine kills crabs in two hits): they escalate from 4 crabs to 8 mixed guards
 * at the arena mouth; members beyond a pack's spawns share them (the sim offsets them).
 * Every pack centre is >= 10 m from every other and from
 * the boss, and no member stands within its aggro radius (7 m) of HeroSpawn (tests/data/map1.test.ts).
 * The boss is not in this list: it stands at MAP1_BOSS_SPAWN (arena centre, facing the entrance, -x).
 */
import nav from '../nav/map1_nav.json';
import type { EncounterGroup, EnemyKind } from '../enemies';

const pack = (id: string, members: EncounterGroup['members']): EncounterGroup => ({ id, aggroRadius: 7, members });
/** `n` members of `kind` spread over `spawns` (round robin): members sharing a spawn are offset around it. */
const many = (kind: EnemyKind, n: number, spawns: number[]): EncounterGroup['members'] =>
  Array.from({ length: n }, (_, i) => ({ kind, spawn: spawns[i % spawns.length] }));

export const map1Encounter: EncounterGroup[] = [
  pack('beach_crabs', many('crab', 4, [0, 1, 2])),
  pack('camp_thugs_west', many('thug', 5, [3, 4, 5])),
  pack('camp_thugs_east', many('thug', 5, [6, 7, 8])),
  pack('hideout_thugs', many('thug', 6, [9, 10, 11])),
  pack('cave_thugs', many('thug', 6, [12, 13, 14, 15])),
  pack('terrace_crabs', many('crab', 6, [16, 17, 18])),
  pack('island_crabs', many('crab', 7, [19, 20, 21, 22])),
  pack('arena_guard', [...many('thug', 4, [23, 25, 24, 26]), ...many('crab', 4, [24, 26, 23, 25])]),
];

/** Where the boss stands: the arena centre, facing the entrance (glTF x/z, yaw as heroSpawn). */
export const MAP1_BOSS_SPAWN: { x: number; z: number; yaw: number } = nav.bossSpawn;

/** Sealed gates to the next wing (glTF x/z; yaw = facing out of this wing). */
export const MAP1_WING_EXITS: ReadonlyArray<{ name: string; x: number; z: number; yaw: number }> = nav.wingExits;
