import { ENEMIES, type EnemyKind } from '../data/enemies';
import { ABILITIES, HERO } from '../data/demonHunter';
import { DEFAULT_BUTTONS, mountTouchControls } from '../input/touchControls';
import type { AbilityId, Entity, SimEvent } from '../sim/types';
import { mountHud, type HudWorld } from './hud';

type FakeEntity = Pick<Entity, 'id' | 'kind' | 'pos' | 'hp' | 'maxHp' | 'alive'>;

/** What `window.__hudTest` offers Playwright. Nothing runs by itself: every call updates the HUD once, at the fake time. */
export interface HudTestHooks {
  setHp(hp: number): void;
  /** Makes the enemy a fresh one of that kind (hp defaults to full). */
  setEnemy(kind: EnemyKind, hp?: number): void;
  enemyMaxHp(): number;
  startCooldown(id: AbilityId, seconds: number): void;
  /** Dämonengestalt for this many seconds from now (0 ends it). */
  setDemon(seconds: number): void;
  setPotions(n: number): void;
  setFury(fury: number): void;
  setDashCharges(n: number): void;
  /** Updates the HUD with these events at the current fake time. */
  emit(events: SimEvent[]): void;
  /** Moves the fake clock on and updates the HUD without events. */
  advance(seconds: number): void;
  killHero(): void;
  respawnHero(): void;
  ids(): { hero: number; enemy: number };
  restarts(): number;
  /** Screen x (px) the test page's projection gives the entity. */
  anchorX(who: 'hero' | 'enemy'): number;
  time(): number;
}
declare global {
  interface Window {
    __hudTest: HudTestHooks;
  }
}

/** `?hud=test`: the touch controls with the HUD over them, fed by a scripted fake world; no renderer. */
export function mountHudTestPage(body: HTMLElement): void {
  const stage = document.createElement('div');
  stage.id = 'stage';
  body.append(stage);
  mountTouchControls(stage, DEFAULT_BUTTONS);

  const hero: FakeEntity = { id: 1, kind: 'hero', pos: { x: -3, z: 1 }, hp: HERO.maxHp, maxHp: HERO.maxHp, alive: true };
  const enemy: FakeEntity = { id: 2, kind: 'crab', pos: { x: 4, z: -3 }, hp: ENEMIES.crab.maxHp, maxHp: ENEMIES.crab.maxHp, alive: true };
  const cooldowns = Object.fromEntries(Object.keys(ABILITIES).map((k) => [k, 0])) as Record<AbilityId, number>;
  const world: HudWorld = {
    time: 100,
    hero,
    entities: new Map([[hero.id, hero], [enemy.id, enemy]]),
    heroState: { cooldowns, potions: ABILITIES.potion.charges, demonUntil: 0, fury: 0, dashCharges: ABILITIES.dash.charges },
  };
  let restarts = 0;
  const hud = mountHud(stage, { restart: () => void restarts++ });

  /** A flat floor seen from above at an angle: world (x, y, z) in m to px, 40 px per m. */
  const project = (p: { x: number; y: number; z: number }) => ({
    x: window.innerWidth * 0.45 + p.x * 40,
    y: window.innerHeight * 0.62 + p.z * 24 - p.y * 40,
  });
  const refresh = (events: SimEvent[] = []): void => hud.update(world, events, project);

  const hooks: HudTestHooks = {
    setHp: (hp) => { hero.hp = hp; refresh(); },
    setEnemy: (kind, hp) => {
      enemy.kind = kind;
      enemy.maxHp = ENEMIES[kind].maxHp;
      enemy.hp = hp ?? enemy.maxHp;
      enemy.alive = enemy.hp > 0;
      refresh();
    },
    enemyMaxHp: () => enemy.maxHp,
    startCooldown: (id, s) => { cooldowns[id] = world.time + s; refresh(); },
    setDemon: (s) => { world.heroState.demonUntil = world.time + s; refresh(); },
    setPotions: (n) => { world.heroState.potions = n; refresh(); },
    setFury: (fury) => { world.heroState.fury = fury; refresh(); },
    setDashCharges: (n) => { world.heroState.dashCharges = n; refresh(); },
    emit: (events) => refresh(events),
    advance: (s) => { world.time += s; refresh(); },
    killHero: () => { hero.hp = 0; hero.alive = false; refresh([{ type: 'heroDeath' }]); },
    respawnHero: () => { hero.hp = hero.maxHp; hero.alive = true; refresh([{ type: 'respawn' }]); },
    ids: () => ({ hero: hero.id, enemy: enemy.id }),
    restarts: () => restarts,
    anchorX: (who) => project({ x: (who === 'hero' ? hero : enemy).pos.x, y: 0, z: 0 }).x,
    time: () => world.time,
  };
  window.__hudTest = hooks;
  refresh();
}
