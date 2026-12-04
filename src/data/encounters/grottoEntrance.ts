/**
 * Grotto entrance (spec 6.5 step 1) plus one thug group. Spawn indices refer to the 17 `EnemySpawn_*`
 * of src/data/nav/grotto_nav.json (glTF x/z; HeroSpawn (-9.5, -0.5) facing +x).
 *
 * Layout constraints: every spawn lies east of HeroSpawn and spawns 0-4 are within 9 m of it (a group
 * there would start the game in combat). No three spawns are 12 m apart pairwise (the best triple of
 * any spawns is 11.3 m; with every member beyond its aggro radius 10.55 m before members are spread
 * out), so the anchors below maximise the smallest group distance instead:
 * - beach_crabs_1 around spawn 5 (0.6, 4.6): nearest member 10.1 m from HeroSpawn, in plain view ahead,
 * - beach_crabs_2 around spawn 10 (5.7, -6.5), the north-east shore,
 * - camp_thugs around spawn 14 (11.125, 3.875), the smugglers' corner at the east end.
 * Members sharing a spawn stand on a ring around it, wide enough for their drawn bodies (three crabs
 * ~1.27 m; World.spawnEncounter). Spawn 10 sits in a pocket of the shore too small for three crabs, so one
 * crab stands at the spawn and two at the pocket's mouth. Spawn 14 is against the east wall, so the thugs'
 * ring centre moves a little west; all three thugs share it (spawn 15, 1.06 m away, has no room for a third
 * body next to them). Group centroids (members as placed): crabs_1-crabs_2 10.6 m, crabs_2-thugs 10.6 m,
 * crabs_1-thugs 10.06 m. Spawns 6 and 8 sit next to spawn 5 but would pull beach_crabs_1 to within 10 m of
 * the thugs, so the crabs share spawn 5.
 * Action combat (2026-12-04): every group pulls at 7 m (Runenmark's sight radius), so the hero starts out of
 * combat with room to look around, and a fight near one group does not drag in the next (>= 10 m apart).
 */
import type { EncounterGroup } from '../enemies';

export const grottoEntrance: EncounterGroup[] = [
  {
    id: 'beach_crabs_1',
    aggroRadius: 7,
    members: [{ kind: 'crab', spawn: 5 }, { kind: 'crab', spawn: 5 }, { kind: 'crab', spawn: 5 }],
  },
  {
    id: 'beach_crabs_2',
    aggroRadius: 7,
    members: [{ kind: 'crab', spawn: 10 }, { kind: 'crab', spawn: 10 }, { kind: 'crab', spawn: 10 }],
  },
  {
    id: 'camp_thugs',
    aggroRadius: 7,
    members: [{ kind: 'thug', spawn: 14 }, { kind: 'thug', spawn: 14 }, { kind: 'thug', spawn: 14 }],
  },
];
