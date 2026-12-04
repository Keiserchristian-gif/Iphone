import type { SimEvent } from '../sim/types';
import type { HudWorld } from '../ui/hud';

/**
 * Music and sound effects (Higgsfield-generated, src/assets/audio). Web Audio for the effects, a looping
 * <audio> element for the music (a decoded 2-minute track would cost ~50 MB on the phone).
 * iOS only plays sound after a touch: everything is fetched and started on the first pointer/key event.
 */
const urls = import.meta.glob<string>('../assets/audio/*.mp3', { query: '?url', import: 'default', eager: true });
const url = (name: string): string | undefined => urls[`../assets/audio/${name}.mp3`];

export type Sfx =
  | 'slash' | 'hit' | 'crit' | 'dash' | 'spin' | 'throw' | 'potion' | 'hurt'
  | 'crab_hit' | 'enemy_death' | 'demon' | 'boss_roar';
const SFX: readonly Sfx[] = ['slash', 'hit', 'crit', 'dash', 'spin', 'throw', 'potion', 'hurt', 'crab_hit', 'enemy_death', 'demon', 'boss_roar'];

/** Volume per effect (0..1), and the shortest gap (s) between two plays of the same effect. */
const VOLUME: Record<Sfx, number> = {
  slash: 0.45, hit: 0.55, crit: 0.7, dash: 0.5, spin: 0.55, throw: 0.5, potion: 0.6, hurt: 0.6,
  crab_hit: 0.35, enemy_death: 0.55, demon: 0.75, boss_roar: 0.9,
};
const MIN_GAP: Partial<Record<Sfx, number>> = { hit: 0.05, crab_hit: 0.25, hurt: 0.3, enemy_death: 0.1 };
const MUSIC_VOLUME = 0.35;
const MUSIC_FADE = 1.5;

export type MusicTrack = 'explore' | 'boss';

/** Which effects a frame's sim events call for (pure; the hero is `heroId`). */
export function sfxForEvents(events: readonly SimEvent[], heroId: number, kindOf: (id: number) => string | undefined): Sfx[] {
  const out: Sfx[] = [];
  for (const ev of events) {
    switch (ev.type) {
      case 'swing':
        out.push('slash');
        break;
      case 'damage':
        if (ev.target === heroId) out.push('hurt');
        else {
          out.push(ev.crit ? 'crit' : 'hit');
          const kind = kindOf(ev.target);
          if (kind === 'crab' || kind === 'boss') out.push('crab_hit');
        }
        break;
      case 'ability':
        if (ev.ability === 'dash') out.push('dash');
        else if (ev.ability === 'whirl') out.push('spin');
        else if (ev.ability === 'glaive') out.push('throw');
        else if (ev.ability === 'demon') out.push('demon');
        else if (ev.ability === 'potion') out.push('potion');
        break;
      case 'death':
        if (ev.entity !== heroId) out.push(kindOf(ev.entity) === 'boss' ? 'boss_roar' : 'enemy_death');
        break;
      case 'aggro':
        if (ev.group.includes('boss')) out.push('boss_roar');
        break;
    }
  }
  return out;
}

/** Whether the boss fight music should play: a boss is alive and hurt or in a group that pulled. */
export function musicFor(world: HudWorld, bossEngaged: boolean): MusicTrack {
  if (!bossEngaged) return 'explore';
  for (const e of world.entities.values()) if ((e.kind as string) === 'boss' && e.alive) return 'boss';
  return 'explore';
}

export interface Sound {
  /** Call once per rendered frame with the HUD's view of the world and the frame's sim events. */
  update(world: HudWorld, events: readonly SimEvent[]): void;
  muted: boolean;
  dispose(): void;
}

export function mountSound(target: EventTarget = window): Sound {
  let ctx: AudioContext | null = null;
  let master: GainNode | null = null;
  const buffers = new Map<Sfx, AudioBuffer>();
  const lastPlayed = new Map<Sfx, number>();
  const music: Record<MusicTrack, HTMLAudioElement | null> = { explore: null, boss: null };
  let track: MusicTrack = 'explore';
  let bossEngaged = false;
  let muted = false;
  let started = false;

  const start = (): void => {
    if (started) {
      void ctx?.resume();
      return;
    }
    started = true;
    const Ctor = window.AudioContext ?? (window as unknown as { webkitAudioContext?: typeof AudioContext }).webkitAudioContext;
    if (!Ctor) return;
    ctx = new Ctor();
    master = ctx.createGain();
    master.connect(ctx.destination);
    void ctx.resume();
    for (const name of SFX) {
      const u = url(name);
      if (!u) continue;
      fetch(u)
        .then((r) => r.arrayBuffer())
        .then((data) => ctx!.decodeAudioData(data))
        .then((buf) => buffers.set(name, buf))
        .catch(() => {});
    }
    for (const t of ['explore', 'boss'] as const) {
      const u = url(`music_${t}`);
      if (!u) continue;
      const el = new Audio(u);
      el.loop = true;
      el.preload = 'auto';
      el.volume = 0;
      music[t] = el;
    }
    void music.explore?.play().catch(() => {});
  };
  const events = ['pointerdown', 'touchend', 'keydown'];
  for (const e of events) target.addEventListener(e, start, { passive: true });

  const play = (name: Sfx): void => {
    if (!ctx || !master || muted) return;
    const buf = buffers.get(name);
    if (!buf) return;
    const now = ctx.currentTime;
    const gap = MIN_GAP[name] ?? 0.03;
    if (now - (lastPlayed.get(name) ?? -1) < gap) return;
    lastPlayed.set(name, now);
    const src = ctx.createBufferSource();
    src.buffer = buf;
    src.playbackRate.value = 0.94 + Math.random() * 0.12; // a little variety on repeats
    const g = ctx.createGain();
    g.gain.value = VOLUME[name];
    src.connect(g).connect(master);
    src.start();
  };

  let lastFrame = performance.now();
  return {
    update(world, evs): void {
      const kindOf = (id: number): string | undefined => world.entities.get(id)?.kind;
      for (const ev of evs) {
        if (ev.type === 'aggro' && ev.group.includes('boss')) bossEngaged = true;
        if (ev.type === 'heroDeath' || ev.type === 'respawn') bossEngaged = false;
      }
      for (const s of sfxForEvents(evs, world.hero.id, kindOf)) play(s);

      // Music: cross-fade towards the wanted track.
      const now = performance.now();
      const dt = Math.min(0.1, (now - lastFrame) / 1000);
      lastFrame = now;
      const want = musicFor(world, bossEngaged);
      if (want !== track) {
        track = want;
        void music[track]?.play().catch(() => {});
      }
      for (const t of ['explore', 'boss'] as const) {
        const el = music[t];
        if (!el) continue;
        const target = muted || t !== track ? 0 : MUSIC_VOLUME;
        const step = (MUSIC_VOLUME / MUSIC_FADE) * dt;
        el.volume = Math.max(0, Math.min(1, el.volume + Math.max(-step, Math.min(step, target - el.volume))));
        if (el.volume === 0 && t !== track && !el.paused) el.pause();
      }
    },
    get muted() {
      return muted;
    },
    set muted(m: boolean) {
      muted = m;
    },
    dispose(): void {
      for (const e of events) target.removeEventListener(e, start);
      for (const el of Object.values(music)) el?.pause();
      void ctx?.close();
    },
  };
}
