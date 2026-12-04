import { HERO, HERO_CLIP_LENGTH } from '../data/demonHunter';
import { BOSS } from '../data/boss';
import { ENEMY_CLIP_LENGTH } from '../data/enemies';
import type { Entity } from '../sim/types';

/** What a figure should show: `time` is the clip time in seconds (loops are wrapped by the caller). */
export interface AnimPose {
  clip: string;
  time: number;
  loop: boolean;
  /** Cross-fade (s) to use when this pose's clip replaces another. */
  fade: number;
}

/** Below this speed (m/s) a figure idles, below RUN_SPEED it walks, else it runs. */
export const WALK_SPEED = 0.2;
export const RUN_SPEED = 3;
export const LOCOMOTION_FADE = 0.15;
/** One-shots cut in faster, so the impact pose is not blurred by the cross-fade. */
export const ONE_SHOT_FADE = 0.1;
/** Hero one-shots that repeat for as long as the sim plays them (Klingenwirbel spins on for 1.1 s). */
const LOOPED_ONE_SHOTS: ReadonlySet<string> = new Set(['spin']);
/** Enemies have no run clip: above RUN_SPEED they play walk this much faster. */
const ENEMY_RUN_RATE = 1.6;
/** The boss is the crab at BOSS.scale: its steps are that much longer, so its walk plays slower; its rush
 *  (Abgrundwelle, far above BOSS_RUSH_SPEED) plays it fast. */
const BOSS_WALK_RATE = 1 / Math.sqrt(BOSS.scale);
const BOSS_RUSH_SPEED = 6;
const BOSS_RUSH_RATE = 2.6;
/** The hero's run clip never plays faster than this (Dämonengestalt runs 8.75 m/s: 1.65). */
const HERO_RUN_RATE_MAX = 1.8;

/**
 * Playback rate of the locomotion clocks at `speed` (m/s). The caller integrates a phase per figure
 * (`phase += dt * rate`) and passes it to animController, so a rate change only changes how fast the
 * clip advances and never jumps the pose (scaling an absolute time would).
 */
export function locomotionRate(kind: Entity['kind'], speed: number): number {
  if (kind === 'boss') return speed >= BOSS_RUSH_SPEED ? BOSS_RUSH_RATE : BOSS_WALK_RATE;
  if (speed < RUN_SPEED) return 1;
  // the hero's run clip was made for HERO.runClipSpeed: faster than that it speeds up with her
  return kind === 'hero' ? Math.min(HERO_RUN_RATE_MAX, Math.max(1, speed / HERO.runClipSpeed)) : ENEMY_RUN_RATE;
}

/** How long (s) each one-shot shows: the hero's as the sim plays them, the enemies' as exported. */
const ONE_SHOT: Readonly<Record<Entity['kind'], Readonly<Record<string, number>>>> = {
  hero: HERO_CLIP_LENGTH,
  crab: ENEMY_CLIP_LENGTH,
  thug: ENEMY_CLIP_LENGTH,
  boss: ENEMY_CLIP_LENGTH,
};

/** Seconds a one-shot clip lasts, or undefined for locomotion clips. */
export function oneShotLength(kind: Entity['kind'], clip: string): number | undefined {
  return ONE_SHOT[kind][clip];
}

/**
 * Pure mapping from the sim's animation state to the clip a figure plays at `simTime` (render time on
 * the sim clock). A one-shot (attacks, abilities, `hit`, `death`, `drink`) plays from its start at its
 * own speed times the sim's `anim.rate` (the boss plays the crab's clips slower) for as long as the sim shows it (a shorter clip holds its last frame, `spin` repeats);
 * `death` holds its last frame. Otherwise, and once a one-shot is over, the figure's
 * `speed` (m/s, as rendered) picks idle / walk / run. Locomotion clips play at `phase`, the figure's
 * integrated locomotion clock (see locomotionRate); by default the sim clock offset per entity, so figures
 * of one kind do not move in step.
 */
export function animController(
  entity: Pick<Entity, 'id' | 'kind' | 'anim'>, simTime: number, speed = 0, phase = simTime + entity.id * 0.37,
): AnimPose {
  const { clip, startedAt } = entity.anim;
  const length = oneShotLength(entity.kind, clip);
  if (length !== undefined) {
    const elapsed = Math.max(0, simTime - startedAt) * (entity.anim.rate ?? 1);
    if (clip === 'death') return { clip, time: Math.min(elapsed, length), loop: false, fade: ONE_SHOT_FADE };
    if (elapsed < length) return { clip, time: elapsed, loop: LOOPED_ONE_SHOTS.has(clip), fade: ONE_SHOT_FADE };
  }
  const time = phase;
  if (!(speed >= WALK_SPEED)) return { clip: 'idle', time, loop: true, fade: LOCOMOTION_FADE };
  if (speed < RUN_SPEED || entity.kind !== 'hero') return { clip: 'walk', time, loop: true, fade: LOCOMOTION_FADE };
  return { clip: 'run', time, loop: true, fade: LOCOMOTION_FADE };
}
