import './hud.css';
import { ABILITIES, GUARDIAN, RESPAWN_DELAY } from '../data/guardian';
import { ENEMIES } from '../data/enemies';
import type { Vec2 } from '../sim/navGrid';
import type { AbilityId, Entity, EntityId, HeroState, SimEvent } from '../sim/types';
import { FloatingTextPool, FloatingTextView, type Project } from './floatingText';

export type { Project, Vec3 } from './floatingText';

/**
 * The fields of the sim's World that the HUD reads. A real `World` satisfies it, and so does the
 * scripted fake of the `?hud=test` page.
 *
 * `project` (passed to `update`) receives a world point whose `y` is relative to the ground under
 * (x, z): the HUD anchors floating numbers at y = 2.0 m above the entity's feet and the caller adds
 * the terrain height itself. It returns CSS px, or null when the point is not on screen.
 */
export interface HudWorld {
  /** Sim seconds; every `...Until` / cooldown value of `heroState` is on this clock. */
  time: number;
  hero: Pick<Entity, 'id' | 'hp' | 'maxHp' | 'alive'>;
  entities: ReadonlyMap<EntityId, Pick<Entity, 'id' | 'kind' | 'pos' | 'hp' | 'maxHp' | 'alive'>>;
  heroState: Pick<HeroState, 'rage' | 'gcdUntil' | 'cooldowns' | 'target' | 'potions'>;
}

export interface Hud {
  /** Call once per rendered frame with the events of the sim ticks that ran since the last call. */
  update(world: HudWorld, events: readonly SimEvent[], project: Project): void;
  dispose(): void;
}

export interface HudOptions {
  /** The „Erneut spielen“ button. */
  restart?: () => void;
}

/** Height above the ground (m) where floating numbers start ... */
const TEXT_ANCHOR_Y = 2.0;
/** ... except damage the hero takes: lower and beside him (px to the left), clear of the numbers over the
 *  enemies he fights, which stand in front of him and so higher on screen. */
const HERO_TAKEN_Y = 1.2;
const HERO_TAKEN_DX = -46;
const HINT_SECONDS = 1.2;
const MAX_HINTS = 3;
const ABILITY_IDS = Object.keys(ABILITIES) as AbilityId[];

function el<K extends keyof HTMLElementTagNameMap>(tag: K, cls: string, text?: string): HTMLElementTagNameMap[K] {
  const e = document.createElement(tag);
  e.className = cls;
  if (text !== undefined) e.textContent = text;
  return e;
}

interface Bar {
  root: HTMLElement;
  fill: HTMLElement;
  num: HTMLElement;
}
function makeBar(cls: string, withNum: boolean): Bar {
  const root = el('div', `hud-bar ${cls}`);
  const track = el('div', 'hud-track');
  const fill = el('div', 'hud-fill');
  track.append(fill);
  const num = el('span', 'hud-num');
  root.append(track);
  if (withNum) track.append(num);
  return { root, fill, num };
}
const setBar = (b: Bar, frac: number): void => {
  b.fill.style.width = `${(Math.min(1, Math.max(0, frac)) * 100).toFixed(2)}%`;
};
const setText = (e: HTMLElement, s: string): void => {
  if (e.textContent !== s) e.textContent = s;
};

interface SlotView {
  slot: HTMLElement;
  sweep: HTMLElement;
  text: HTMLElement;
}

export function mountHud(root: HTMLElement, o: HudOptions = {}): Hud {
  const hud = el('div', 'hud');

  // Top left: hero.
  const heroFrame = el('div', 'hud-hero');
  const heroHp = makeBar('hud-hp', true);
  const heroRage = makeBar('hud-rage', true);
  heroFrame.append(el('div', 'hud-name', 'Wächter'), heroHp.root, heroRage.root);

  // Top centre: target.
  const targetFrame = el('div', 'hud-target');
  targetFrame.hidden = true;
  const targetName = el('div', 'hud-name');
  const targetHp = makeBar('hud-hp', false);
  targetFrame.append(targetName, targetHp.root);

  const floats = el('div', 'hud-floats');
  const hintBox = el('div', 'hud-hints');
  const hintEls: HTMLElement[] = [];
  const hintUntil: number[] = [];
  for (let i = 0; i < MAX_HINTS; i++) {
    const h = el('div', 'hud-hint');
    h.hidden = true;
    hintEls.push(h);
    hintUntil.push(0);
  }
  hintBox.append(...hintEls);

  const death = el('div', 'hud-death');
  death.hidden = true;
  const deathCount = el('div', 'hud-count');
  death.append(el('div', 'hud-banner', 'Du bist gefallen'), deathCount);

  const cleared = el('div', 'hud-cleared');
  cleared.hidden = true;
  const again = el('button', 'hud-again', 'Erneut spielen');
  again.type = 'button';
  cleared.append(el('div', 'hud-banner', 'Der Strand ist gesäubert'), again);
  // The button is the only thing that takes touches; keep them from reaching the game's controls.
  for (const t of ['pointerdown', 'pointermove', 'pointerup', 'pointercancel'])
    again.addEventListener(t, (e) => e.stopPropagation());
  again.addEventListener('click', () => {
    cleared.hidden = true;
    o.restart?.();
  });

  hud.append(heroFrame, targetFrame, floats, hintBox, death, cleared);
  root.append(hud);

  const view = new FloatingTextView(floats);
  const pool = new FloatingTextPool();
  let slots = new Map<AbilityId, SlotView>();
  /** Potions left, a small badge on the potion slot. */
  let potionBadge: HTMLElement | null = null;
  let deathAt: number | null = null;

  /** Task 7 owns the slot buttons; this adds a sweep and a number inside each. Looked up again until all are there. */
  function findSlots(): void {
    if (slots.size === ABILITY_IDS.length) return;
    for (const id of ABILITY_IDS) {
      if (slots.has(id)) continue;
      const slot = document.querySelector<HTMLElement>(`#controls [data-ability="${id}"]`);
      if (!slot) continue;
      const sweep = el('span', 'hud-cd');
      const text = el('span', 'hud-cd-text');
      text.hidden = true;
      sweep.append(text);
      slot.append(sweep);
      slots.set(id, { slot, sweep, text });
      if (id === 'potion') {
        potionBadge = el('span', 'hud-badge');
        slot.append(potionBadge);
      }
    }
  }

  const setFlag = (e: HTMLElement, name: string, on: boolean): void => {
    if (on) {
      if (!(name in e.dataset)) e.dataset[name] = '';
    } else if (name in e.dataset) delete e.dataset[name];
  };

  function showHint(text: string, now: number): void {
    // The same text that is still showing is refreshed, not stacked.
    let i = hintEls.findIndex((h, k) => !h.hidden && hintUntil[k] > now && h.textContent === text);
    if (i < 0) {
      i = hintEls.findIndex((h, k) => h.hidden || hintUntil[k] <= now);
      if (i < 0) i = hintUntil.indexOf(Math.min(...hintUntil)); // all busy: reuse the oldest
      hintEls[i].textContent = text;
      hintEls[i].hidden = false;
    }
    hintUntil[i] = now + HINT_SECONDS;
  }

  function onEvent(world: HudWorld, ev: SimEvent, project: Project): void {
    const now = world.time;
    switch (ev.type) {
      case 'damage': {
        const victim = ev.target === world.hero.id ? world.hero : world.entities.get(ev.target);
        const pos = world.entities.get(ev.target)?.pos;
        if (!victim || !pos) return;
        const hurtHero = ev.target === world.hero.id;
        const text = `${Math.round(ev.amount)}${ev.blocked ? ' Geblockt' : ''}`;
        if (hurtHero) pool.spawn(text, 'taken', anchor(pos, HERO_TAKEN_Y), now, ev.target, project, HERO_TAKEN_DX);
        else pool.spawn(text, 'dealt', anchor(pos), now, ev.target, project);
        return;
      }
      case 'heal': {
        const pos = world.entities.get(ev.target)?.pos;
        if (pos) pool.spawn(String(Math.round(ev.amount)), 'heal', anchor(pos), now, ev.target, project);
        return;
      }
      case 'hint':
        showHint(ev.text, now);
        return;
      case 'heroDeath':
        deathAt = now;
        return;
      case 'respawn':
        deathAt = null;
        return;
      case 'cleared':
        cleared.hidden = false;
        return;
    }
  }
  const anchor = (pos: Vec2, y = TEXT_ANCHOR_Y) => ({ x: pos.x, y, z: pos.z });

  return {
    update(world, events, project) {
      findSlots();
      const now = world.time;
      for (const ev of events) onEvent(world, ev, project);

      // Hero.
      const h = world.hero;
      setBar(heroHp, h.hp / h.maxHp);
      setText(heroHp.num, `${Math.ceil(h.hp)} / ${h.maxHp}`);
      const rage = world.heroState.rage;
      setBar(heroRage, rage / GUARDIAN.rageMax);
      setText(heroRage.num, String(Math.floor(rage)));

      // Target.
      const t = world.heroState.target !== null ? world.entities.get(world.heroState.target) : undefined;
      const showTarget = !!t && t.alive && t.kind !== 'hero';
      if (targetFrame.hidden === showTarget) targetFrame.hidden = !showTarget;
      if (showTarget && t.kind !== 'hero') {
        setText(targetName, ENEMIES[t.kind].name);
        setBar(targetHp, t.hp / t.maxHp);
      }

      // Ability slots.
      const gcd = world.heroState.gcdUntil - now;
      for (const [id, v] of slots) {
        const def = ABILITIES[id];
        const total = def.cooldown;
        const rem = world.heroState.cooldowns[id] - now;
        const cooling = rem > 1e-6;
        setFlag(v.slot, 'cooldown', cooling);
        setFlag(v.slot, 'gcd', def.gcd && gcd > 1e-6);
        setFlag(v.slot, 'norage', rage < def.rage);
        v.sweep.style.setProperty('--left', cooling ? `${Math.min(100, (rem / total) * 100).toFixed(1)}%` : '0%');
        const showNum = cooling && rem >= 1 - 1e-6;
        if (v.text.hidden === showNum) v.text.hidden = !showNum;
        if (showNum) setText(v.text, String(Math.ceil(rem - 1e-6)));
      }

      if (potionBadge) {
        const n = world.heroState.potions;
        setText(potionBadge, String(n));
        setFlag(potionBadge, 'empty', n <= 0);
      }

      // Hints.
      for (let i = 0; i < hintEls.length; i++) {
        if (!hintEls[i].hidden && hintUntil[i] <= now) hintEls[i].hidden = true;
      }

      // Death overlay: until the respawn event, or until the hero is alive again.
      if (deathAt !== null && h.alive) deathAt = null;
      const dead = deathAt !== null;
      if (death.hidden === dead) death.hidden = !dead;
      if (dead) setText(deathCount, String(Math.max(0, Math.ceil(RESPAWN_DELAY - (now - deathAt!) - 1e-6))));

      // Floating numbers.
      pool.expire(now);
      view.render(pool, now, project);
    },
    dispose() {
      view.dispose();
      for (const v of slots.values()) v.sweep.remove();
      potionBadge?.remove();
      potionBadge = null;
      for (const v of slots.values()) for (const k of ['cooldown', 'gcd', 'norage']) delete v.slot.dataset[k];
      slots = new Map();
      hud.remove();
    },
  };
}
