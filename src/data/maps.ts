/**
 * The playable maps: environment model, walk grid, encounter and the debug overview camera.
 * `?map=grotto` picks the old „Versunkene Grotte“; everything else plays map 1 „Echo-Grotte“.
 */
import type { EncounterGroup } from './enemies';
import { grottoEntrance } from './encounters/grottoEntrance';
import { map1Encounter, MAP1_BOSS_SPAWN } from './encounters/map1';
import grottoNav from './nav/grotto_nav.json';
import map1Nav from './nav/map1_nav.json';
import type { NavJson } from '../sim/navGrid';

export type MapId = 'map1' | 'grotto';

export interface GameMap {
  id: MapId;
  /** German name. */
  name: string;
  /** Environment model: `src/assets/models/<model>.glb`. */
  model: string;
  nav: NavJson;
  encounter: EncounterGroup[];
  /** The boss's place, when the map has one (glTF x/z, yaw as `heroSpawn`). */
  bossSpawn: { x: number; z: number; yaw: number } | null;
  /** `?boss=1` (the boss alone): where the hero starts, in front of the boss arena; null: the hero spawn. */
  bossApproach: { x: number; z: number; yaw: number } | null;
  /** `?gamecam=overview`: a fixed camera over the map (glTF world). */
  overview: { position: [number, number, number]; lookAt: [number, number, number] };
}

export const MAPS: Readonly<Record<MapId, GameMap>> = {
  map1: {
    id: 'map1',
    name: 'Echo-Grotte',
    model: 'map1',
    nav: map1Nav as NavJson,
    encounter: map1Encounter,
    bossSpawn: MAP1_BOSS_SPAWN,
    bossApproach: { x: 30, z: -14, yaw: Math.PI / 2 }, // in the gate corridor, facing the arena (+x)
    overview: { position: [-4, 62, 22], lookAt: [-4, 0, -3] },
  },
  grotto: {
    id: 'grotto',
    name: 'Versunkene Grotte',
    model: 'grotto_lookdev',
    nav: grottoNav as NavJson,
    encounter: grottoEntrance,
    bossSpawn: null,
    bossApproach: null,
    overview: { position: [0.5, 24, 10], lookAt: [0.5, 0, -0.5] },
  },
};

export function mapFromSearch(search: string): GameMap {
  return new URLSearchParams(search).get('map') === 'grotto' ? MAPS.grotto : MAPS.map1;
}

