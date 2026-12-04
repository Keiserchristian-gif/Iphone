import {
  AnimationMixer,
  Vector3,
  type AnimationAction,
  type AnimationClip,
  type Color,
  type Object3D,
  type Skeleton,
  type SkinnedMesh,
} from 'three';
import type { GLTF } from 'three/addons/loaders/GLTFLoader.js';
import { clone as cloneSkinned } from 'three/addons/utils/SkeletonUtils.js';
import { hasModel, modelUrl } from '../assets/models';
import { bindFlash, setAmbient } from '../scenes/bakedLight';
import type { AnimPose } from './animController';

/**
 * The Dämonenjägerin's own file once it is built (tools/blender/build_demon_hunter.py); until then the
 * guardian stands in for her, his clips mapped onto hers (CLIP_STAND_INS).
 */
export const HERO_MODEL = hasModel('hero_demon_hunter') ? 'hero_demon_hunter' : 'hero_guardian';

/** The figure files, by role. */
export const FIGURE_URLS = {
  hero: modelUrl(HERO_MODEL),
  crab: modelUrl('enemy_crab'),
  thug: modelUrl('enemy_thug'),
  /** The Abgrundkrabbe: the crab at BOSS.scale with its own darker materials (bossLook). */
  boss: modelUrl('enemy_crab'),
} as const;

/** A clip the file does not have plays this one instead (the guardian standing in for the Dämonenjägerin). */
export const CLIP_STAND_INS: Readonly<Record<string, string>> = {
  attack_1: 'attack',
  attack_2: 'shield_bash',
  attack_3: 'attack',
  spin: 'thunder_clap',
  dash: 'roll',
  leap_slam: 'thunder_clap',
  throw_glaive: 'shield_throw',
};

/** Radius (m) of a figure's blob shadow. */
export const BLOB_RADIUS: Readonly<Record<'hero' | 'crab' | 'thug' | 'boss', number>> = { hero: 0.85, thug: 0.8, crab: 1.3, boss: 3.1 };

/** A copy of a skinned model: its own bones, sharing geometry and materials with the file. */
export interface FigureClone {
  root: Object3D;
  /** Frees the clone's skeletons and takes it out of the scene (geometries and materials stay with the file). */
  dispose(): void;
}

/**
 * Clones a skinned glTF scene. SkeletonUtils gives every skinned primitive a skeleton of its own; the
 * primitives of one glTF mesh share their bones, so they are bound to one skeleton again here (one bone
 * update per figure instead of one per primitive).
 */
export function cloneFigure(source: GLTF): FigureClone {
  const root = cloneSkinned(source.scene);
  const shared = new Map<string, Skeleton>();
  const skeletons = new Set<Skeleton>();
  const dropped: Skeleton[] = [];
  root.traverse((node) => {
    const mesh = node as SkinnedMesh;
    if (!mesh.isSkinnedMesh) return;
    const key = mesh.skeleton.bones.map((b) => b.uuid).join();
    const first = shared.get(key);
    if (first) {
      dropped.push(mesh.skeleton);
      mesh.bind(first, mesh.bindMatrix);
    } else {
      shared.set(key, mesh.skeleton);
      skeletons.add(mesh.skeleton);
    }
  });
  for (const s of dropped) s.dispose();
  return {
    root,
    dispose(): void {
      for (const s of skeletons) s.dispose();
      root.removeFromParent();
    },
  };
}

/**
 * A figure in the game: a clone of its file, an animation mixer that is set to an exact pose every
 * frame (no mixer clock), a per-figure ambient colour and hit flash.
 */
export class FigureView {
  readonly root: Object3D;
  /** Ambient light the figure is shaded with (linear RGB; change in place). */
  readonly ambient: Vector3;
  /** Hit flash, 0..1. */
  readonly flash: { value: number };
  private readonly clone: FigureClone;
  private readonly mixer: AnimationMixer;
  private readonly actions = new Map<string, AnimationAction>();
  private current: { clip: string; action: AnimationAction; since: number; fade: number; time: number } | null = null;
  private previous: AnimationAction | null = null;
  /** Bones shrunk to nothing after every pose (a glaive in flight is drawn by the effects, not in the hand). */
  private readonly hidden = new Set<Object3D>();

  constructor(source: GLTF, ambient: Color) {
    this.clone = cloneFigure(source);
    this.root = this.clone.root;
    this.ambient = setAmbient(this.root, ambient);
    this.flash = bindFlash(this.root);
    this.mixer = new AnimationMixer(this.root);
    // Every action up front: nothing is allocated when a clip first plays.
    for (const clip of source.animations as AnimationClip[]) this.actions.set(clip.name, this.mixer.clipAction(clip));
    for (const [wanted, standIn] of Object.entries(CLIP_STAND_INS)) {
      const action = this.actions.get(standIn);
      if (!this.actions.has(wanted) && action) this.actions.set(wanted, action);
    }
  }

  /**
   * Shows `pose` at render time `now` (s, any steady clock). A new clip, or a one-shot that started
   * again, cross-fades in over `pose.fade` from whatever played before.
   */
  pose(pose: AnimPose, now: number): void {
    const action = this.actions.get(pose.clip) ?? this.actions.get('idle');
    if (!action) return;
    const cur = this.current;
    const restarted = !cur || cur.clip !== pose.clip || (!pose.loop && pose.time < cur.time - 1e-4);
    if (restarted) {
      if (this.previous) this.previous.stop();
      this.previous = cur && cur.action !== action ? cur.action : null;
      // A one-shot that started again snaps to its start; it cannot blend with itself.
      this.current = { clip: pose.clip, action, since: cur && cur.action !== action ? now : -Infinity, fade: pose.fade, time: pose.time };
      action.play();
    }
    const c = this.current!;
    c.time = pose.time;
    const duration = action.getClip().duration;
    action.time = pose.loop ? ((pose.time % duration) + duration) % duration : Math.min(pose.time, duration);
    const w = c.fade > 0 ? Math.min(1, Math.max(0, (now - c.since) / c.fade)) : 1;
    action.setEffectiveWeight(w);
    if (this.previous) {
      if (w >= 1) {
        this.previous.stop();
        this.previous = null;
      } else {
        this.previous.setEffectiveWeight(1 - w);
      }
    }
    this.mixer.update(0);
    for (const bone of this.hidden) bone.scale.setScalar(1e-4);
  }

  /** Hides (or shows again) the bone `name` and everything on it, from the next `pose` on. False if the file has no such bone. */
  hideBone(name: string, hide: boolean): boolean {
    const bone = this.root.getObjectByName(name);
    if (!bone) return false;
    if (hide) this.hidden.add(bone);
    else this.hidden.delete(bone);
    return true;
  }

  dispose(): void {
    this.mixer.stopAllAction();
    this.mixer.uncacheRoot(this.root);
    this.clone.dispose();
  }
}
