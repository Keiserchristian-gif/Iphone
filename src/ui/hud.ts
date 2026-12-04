import './hud.css';
import { BOSS_HINTS } from '../data/boss';
import { ABILITIES, FURY, HERO, RESPAWN_DELAY } from '../data/demonHunter';
import type { Vec2 } from '../sim/navGrid';
import type { AbilityId, Entity, EntityId, HeroState, SimEvent } from '../sim/types';
import { FloatingTextPool, FloatingTextView, type Project } from './floatingText';

export type { Project, Vec3 } from './floatingText';

/**
 * The fields of the sim's World that the HUD reads. A real `World` satisfies it, and so does the
 * scripted fake of the `?hud=test` page.
 *
 * `project` (passed to `update`) receives a world point whose `y` is relative to the ground under
 * (x, z): the HUD anchors floating numbers and enemy health bars above the entity's feet and the caller
 * adds the terrain height itself. It returns CSS px, or null when the point is not on screen.
 */
export interface HudWorld {
  /** Sim seconds; every `...Until` / cooldown value of `heroState` is on this clock. */
  time: number;
  hero: Pick<Entity, 'id' | 'hp' | 'maxHp' | 'alive'>;
  entities: ReadonlyMap<EntityId, Pick<Entity, 'id' | 'kind' | 'pos' | 'hp' | 'maxHp' | 'alive'>>;
  heroState: Pick<HeroState, 'cooldowns' | 'potions' | 'demonUntil' | 'fury' | 'dashCharges'>;
  /** The boss of the encounter, if there is one: its bar shows at the top while it is engaged. */
  boss?: HudBoss | null;
}

export interface HudBoss {
  name: string;
  hp: number;
  maxHp: number;
  alive: boolean;
  /** Pulled and fighting (not idle, not walking home after a leash). */
  engaged: boolean;
  phase: 1 | 2;
  /** Share of max HP where phase 2 starts (a mark on the bar). */
  phase2At: number;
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

/** Height above the ground (m) where floating numbers start, by kind ... */
const TEXT_ANCHOR_Y: Record<Entity['kind'], number> = { hero: 2.0, crab: 1.6, thug: 2.3, boss: 3.4 };
/** ... and where an enemy's health bar sits. */
const BAR_ANCHOR_Y: Record<Entity['kind'], number> = { hero: 2.2, crab: 1.45, thug: 2.15, boss: 3.2 };
/** Damage the hero takes: lower and beside her (px to the left), clear of the numbers over the enemies. */
const HERO_TAKEN_Y = 1.2;
const HERO_TAKEN_DX = -46;
const HINT_SECONDS = 1.2;
const MAX_HINTS = 3;
/** Enemy health bars: at most this many on screen; a bar shows once an enemy is hurt and fades this long
 *  (s) after its death. */
const MAX_BARS = 12;
const BAR_FADE = 0.4;
/** Below this share of HP the screen's edge pulses red. */
const LOW_HP = 0.3;
const HURT_FLASH = 0.35;
/** The boss's victory banner stays this long (s). */
const VICTORY_SECONDS = 5;
/** The boss's phase-2 announcement stays longer than a hint. */
const PHASE2_HINT_SECONDS = 3;
const VICTORY_TEXT = 'Abgrundkrabbe besiegt!';
const CLEARED_TEXT = 'Der Strand ist gesäubert';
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
const setBar = (b: Pick<Bar, 'fill'>, frac: number): void => {
  const w = `${(Math.min(1, Math.max(0, frac)) * 100).toFixed(2)}%`;
  if (b.fill.style.width !== w) b.fill.style.width = w;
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

  // Screen edge: red flash on a hit taken, pulsing at low HP.
  const vignette = el('div', 'hud-vignette');

  // Top left: hero.
  const heroFrame = el('div', 'hud-hero');
  const heroHp = makeBar('hud-hp', true);
  // Zorn: fills as she fights; the mark shows what one Zorngleve costs.
  const furyBar = makeBar('hud-fury', true);
  furyBar.root.setAttribute('aria-label', FURY.name);
  const furyMark = el('span', 'hud-fury-mark');
  furyMark.style.left = `${((ABILITIES.glaive.cost / FURY.max) * 100).toFixed(1)}%`;
  furyBar.fill.parentElement!.append(furyMark);
  const demonBar = makeBar('hud-demon', false);
  demonBar.root.hidden = true;
  heroFrame.append(el('div', 'hud-name', HERO.name), heroHp.root, furyBar.root, demonBar.root);

  // Small health bars over hurt enemies.
  const barBox = el('div', 'hud-enemy-bars');
  const enemyBars: Array<{ root: HTMLElement; fill: HTMLElement }> = [];
  for (let i = 0; i < MAX_BARS; i++) {
    const r = el('div', 'hud-ebar');
    const fill = el('div', 'hud-ebar-fill');
    r.append(fill);
    r.hidden = true;
    barBox.append(r);
    enemyBars.push({ root: r, fill });
  }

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
  const clearedBanner = el('div', 'hud-banner', CLEARED_TEXT);
  cleared.append(clearedBanner, again);

  // Top centre: the boss's health bar while it is engaged, with a mark where phase 2 starts.
  const bossFrame = el('div', 'hud-boss');
  bossFrame.hidden = true;
  const bossName = el('div', 'hud-boss-name');
  const bossTrack = el('div', 'hud-boss-track');
  const bossLag = el('div', 'hud-boss-lag');
  const bossFill = el('div', 'hud-boss-fill');
  const bossMark = el('div', 'hud-boss-mark');
  const bossNum = el('span', 'hud-boss-num');
  bossTrack.append(bossLag, bossFill, bossMark, bossNum);
  bossFrame.append(bossName, bossTrack);
  /** The boss's victory banner (not a pause: the fight around it goes on). */
  const victory = el('div', 'hud-victory');
  victory.hidden = true;
  victory.append(el('div', 'hud-banner', VICTORY_TEXT));
  // The button is the only thing that takes touches; keep them from reaching the game's controls.
  for (const t of ['pointerdown', 'pointermove', 'pointerup', 'pointercancel'])
    again.addEventListener(t, (e) => e.stopPropagation());
  again.addEventListener('click', () => {
    cleared.hidden = true;
    o.restart?.();
  });

  hud.append(vignette, barBox, heroFrame, bossFrame, floats, hintBox, victory, death, cleared);
  root.append(hud);

  const view = new FloatingTextView(floats);
  const pool = new FloatingTextPool();
  let slots = new Map<AbilityId, SlotView>();
  /** Potions left, a small badge on the potion button; Schattensprung charges left, one on the dash button. */
  let potionBadge: HTMLElement | null = null;
  let dashBadge: HTMLElement | null = null;
  let deathAt: number | null = null;
  let hurtAt = -1e3;
  /** Enemies whose bar shows (hurt at least once), with their death time (Infinity while alive). */
  const shownBars = new Map<EntityId, number>();
  /** Time of the boss's death while its banner shows, else null. */
  let victoryAt: number | null = null;
  /** The boss bar's trailing "damage taken" part (share of max HP), easing down to the HP. */
  let bossLagFrac = 1;

  /** The touch controls own the buttons; this adds a sweep and a number inside each. Looked up again until all are there. */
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
      } else if (id === 'dash') {
        dashBadge = el('span', 'hud-badge hud-charges');
        slot.append(dashBadge);
      }
    }
  }

  const setFlag = (e: HTMLElement, name: string, on: boolean): void => {
    if (on) {
      if (!(name in e.dataset)) e.dataset[name] = '';
    } else if (name in e.dataset) delete e.dataset[name];
  };

  function showHint(text: string, now: number, seconds = HINT_SECONDS): void {
    // The same text that is still showing is refreshed, not stacked.
    let i = hintEls.findIndex((h, k) => !h.hidden && hintUntil[k] > now && h.textContent === text);
    if (i < 0) {
      i = hintEls.findIndex((h, k) => h.hidden || hintUntil[k] <= now);
      if (i < 0) i = hintUntil.indexOf(Math.min(...hintUntil)); // all busy: reuse the oldest
      hintEls[i].textContent = text;
      hintEls[i].hidden = false;
    }
    hintUntil[i] = Math.max(hintUntil[i], now + seconds);
  }

  function onEvent(world: HudWorld, ev: SimEvent, project: Project): void {
    const now = world.time;
    switch (ev.type) {
      case 'damage': {
        const victim = world.entities.get(ev.target);
        if (!victim) return;
        const hurtHero = ev.target === world.hero.id;
        if (hurtHero) {
          pool.spawn(String(Math.round(ev.amount)), 'taken', anchor(victim.pos, HERO_TAKEN_Y), now, ev.target, project, HERO_TAKEN_DX);
          if (ev.amount > 0) hurtAt = now;
          return;
        }
        // the boss has its bar at the top
        if (victim.kind !== 'boss' && !shownBars.has(ev.target)) shownBars.set(ev.target, Infinity);
        const kind = ev.crit ? 'crit' : ev.kind === 'aura' ? 'minor' : 'dealt';
        pool.spawn(ev.crit ? `${Math.round(ev.amount)}!` : String(Math.round(ev.amount)), kind, anchor(victim.pos, TEXT_ANCHOR_Y[victim.kind]), now, ev.target, project);
        return;
      }
      case 'death':
        if (shownBars.has(ev.entity)) shownBars.set(ev.entity, now);
        return;
      case 'heal': {
        const e = world.entities.get(ev.target);
        if (e && ev.amount > 0) pool.spawn(`+${Math.round(ev.amount)}`, 'heal', anchor(e.pos, TEXT_ANCHOR_Y.hero), now, ev.target, project);
        return;
      }
      case 'hint':
        showHint(ev.text, now);
        return;
      case 'boss':
        if (ev.what === 'defeated') victoryAt = now;
        if (ev.what === 'phase2') showHint(BOSS_HINTS.phase2, now, PHASE2_HINT_SECONDS);
        return;
      case 'heroDeath':
        deathAt = now;
        return;
      case 'respawn':
        deathAt = null;
        victoryAt = null;
        shownBars.clear();
        pool.clear();
        return;
      case 'cleared':
        // the boss was the last: its victory is the encounter's
        setText(clearedBanner, victoryAt !== null ? VICTORY_TEXT : CLEARED_TEXT);
        victoryAt = null;
        cleared.hidden = false;
        return;
    }
  }
  const anchor = (pos: Vec2, y: number) => ({ x: pos.x, y, z: pos.z });

  return {
    update(world, events, project) {
      findSlots();
      const now = world.time;
      for (const ev of events) onEvent(world, ev, project);

      // Hero.
      const h = world.hero;
      setBar(heroHp, h.hp / h.maxHp);
      setText(heroHp.num, `${Math.ceil(h.hp)} / ${h.maxHp}`);
      const fury = Math.min(FURY.max, Math.max(0, world.heroState.fury));
      setBar(furyBar, fury / FURY.max);
      setText(furyBar.num, `${FURY.name} ${Math.floor(fury + 1e-6)}`);
      const canThrow = fury >= ABILITIES.glaive.cost - 1e-6;
      setFlag(furyBar.root, 'ready', canThrow);
      const demonLeft = world.heroState.demonUntil - now;
      const demon = demonLeft > 0;
      if (demonBar.root.hidden === demon) demonBar.root.hidden = !demon;
      if (demon) setBar(demonBar, demonLeft / ABILITIES.demon.duration);
      setFlag(heroFrame, 'demon', demon);

      // Edge of the screen.
      const low = h.alive && h.hp / h.maxHp < LOW_HP;
      setFlag(vignette, 'low', low);
      const hurt = Math.max(0, 1 - (now - hurtAt) / HURT_FLASH);
      const op = hurt > 0 ? hurt.toFixed(2) : '';
      if (vignette.style.opacity !== op) vignette.style.opacity = op;

      // Ability buttons.
      for (const [id, v] of slots) {
        const total = ABILITIES[id].cooldown;
        const rem = world.heroState.cooldowns[id] - now;
        const cooling = rem > 1e-6;
        setFlag(v.slot, 'cooldown', cooling);
        v.sweep.style.setProperty('--left', cooling ? `${Math.min(100, (rem / total) * 100).toFixed(1)}%` : '0%');
        const showNum = cooling && rem >= 1 - 1e-6;
        if (v.text.hidden === showNum) v.text.hidden = !showNum;
        if (showNum) setText(v.text, String(Math.ceil(rem - 1e-6)));
      }
      // The Zorngleve's button is dim until there is Zorn for a throw.
      const glaive = slots.get('glaive');
      if (glaive) setFlag(glaive.slot, 'starved', !canThrow);
      if (dashBadge) {
        const n = world.heroState.dashCharges;
        setText(dashBadge, String(n));
        setFlag(dashBadge, 'empty', n <= 0);
      }
      if (potionBadge) {
        const n = world.heroState.potions;
        setText(potionBadge, String(n));
        setFlag(potionBadge, 'empty', n <= 0);
      }

      // Boss bar and victory banner.
      const boss = world.boss ?? null;
      const showBoss = !!boss && boss.alive && boss.engaged;
      if (bossFrame.hidden === showBoss) bossFrame.hidden = !showBoss;
      if (showBoss) {
        const frac = Math.max(0, boss.hp / boss.maxHp);
        setText(bossName, boss.name);
        setBar({ fill: bossFill }, frac);
        bossLagFrac = Math.max(frac, bossLagFrac - 0.0035); // the lost part drains after the hit
        setBar({ fill: bossLag }, bossLagFrac);
        const mark = `${(boss.phase2At * 100).toFixed(1)}%`;
        if (bossMark.style.left !== mark) bossMark.style.left = mark;
        setText(bossNum, `${Math.ceil(boss.hp)} / ${boss.maxHp}`);
        setFlag(bossFrame, 'phase2', boss.phase === 2);
      } else bossLagFrac = 1;
      if (victoryAt !== null && now - victoryAt > VICTORY_SECONDS) victoryAt = null;
      const won = victoryAt !== null;
      if (victory.hidden === won) victory.hidden = !won;

      // Enemy health bars.
      let b = 0;
      for (const [id, diedAt] of shownBars) {
        const e = world.entities.get(id);
        const age = now - diedAt;
        if (!e || age > BAR_FADE) {
          if (age > BAR_FADE) shownBars.delete(id);
          continue;
        }
        if (b >= enemyBars.length) break;
        const p = project({ x: e.pos.x, y: BAR_ANCHOR_Y[e.kind], z: e.pos.z });
        if (!p) continue;
        const bar = enemyBars[b++];
        if (bar.root.hidden) bar.root.hidden = false;
        bar.root.style.transform = `translate(${p.x.toFixed(1)}px, ${p.y.toFixed(1)}px) translate(-50%, -50%)`;
        bar.root.style.opacity = age > 0 ? String(1 - age / BAR_FADE) : '';
        setBar(bar, e.hp / e.maxHp);
      }
      for (; b < enemyBars.length; b++) if (!enemyBars[b].root.hidden) enemyBars[b].root.hidden = true;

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
      dashBadge?.remove();
      dashBadge = null;
      for (const v of slots.values()) {
        delete v.slot.dataset.cooldown;
        delete v.slot.dataset.starved;
      }
      slots = new Map();
      hud.remove();
    },
  };
}
