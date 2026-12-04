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
 * - camp_thugs at spawns 14 (11.125, 3.875) and 15 (10.375, 3.125), the smugglers' corner at the east end.
 * Group centroids (members as placed by World.spawnEncounter): crabs_1-crabs_2 12.0 m, crabs_2-thugs
 * 11.25 m, crabs_1-thugs 10.1 m. Spawns 6 and 8 sit next to spawn 5 but would pull beach_crabs_1 to within
 * 10 m of the thugs, so the crabs share spawn 5 (offset on a 1.2 m ring); likewise at spawns 10 and 14.
 * camp_thugs pull at 8 m (R13), below the 10.1 m gap to beach_crabs_1, so fighting the crabs near their
 * spawn does not drag the thugs in.
 */
import type { EncounterGroup } from '../enemies';

export const grottoEntrance: EncounterGroup[] = [
  {
    id: 'beach_crabs_1',
    aggroRadius: 9,
    members: [{ kind: 'crab', spawn: 5 }, { kind: 'crab', spawn: 5 }, { kind: 'crab', spawn: 5 }],
  },
  {
    id: 'beach_crabs_2',
    aggroRadius: 9,
    members: [{ kind: 'crab', spawn: 10 }, { kind: 'crab', spawn: 10 }, { kind: 'crab', spawn: 10 }],
  },
  {
    id: 'camp_thugs',
    aggroRadius: 8,
    members: [{ kind: 'thug', spawn: 14 }, { kind: 'thug', spawn: 14 }, { kind: 'thug', spawn: 15 }],
  },
];
