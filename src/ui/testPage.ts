import { ENEMIES, type EnemyKind } from '../data/enemies';
import { ABILITIES, GUARDIAN } from '../data/guardian';
import { DEFAULT_BUTTONS, mountTouchControls } from '../input/touchControls';
import type { AbilityId, Entity, SimEvent } from '../sim/types';
import { mountHud, type HudWorld } from './hud';

type FakeEntity = Pick<Entity, 'id' | 'kind' | 'pos' | 'hp' | 'maxHp' | 'alive'>;

/** What `window.__hudTest` offers Playwright. Nothing runs by itself: every call updates the HUD once, at the fake time. */
export interface HudTestHooks {
  setHp(hp: number): void;
  setRage(rage: number): void;
  /** Targets a fresh enemy of that kind (hp defaults to full), or clears the target. */
  setTarget(kind: EnemyKind | null, hp?: number): void;
  targetMaxHp(): number;
  startCooldown(id: AbilityId, seconds: number): void;
  startGcd(seconds: number): void;
  setPotions(n: number): void;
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

  const hero: FakeEntity = { id: 1, kind: 'hero', pos: { x: -3, z: 1 }, hp: GUARDIAN.maxHp, maxHp: GUARDIAN.maxHp, alive: true };
  const enemy: FakeEntity = { id: 2, kind: 'crab', pos: { x: 4, z: -3 }, hp: ENEMIES.crab.maxHp, maxHp: ENEMIES.crab.maxHp, alive: true };
  const cooldowns = Object.fromEntries(Object.keys(ABILITIES).map((k) => [k, 0])) as Record<AbilityId, number>;
  const world: HudWorld = {
    time: 100,
    hero,
    entities: new Map([[hero.id, hero], [enemy.id, enemy]]),
    heroState: { rage: 40, gcdUntil: 0, cooldowns, target: null, potions: ABILITIES.potion.charges },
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
    setRage: (r) => { world.heroState.rage = r; refresh(); },
    setTarget: (kind, hp) => {
      if (kind === null) world.heroState.target = null;
      else {
        enemy.kind = kind;
        enemy.maxHp = ENEMIES[kind].maxHp;
        enemy.hp = hp ?? enemy.maxHp;
        world.heroState.target = enemy.id;
      }
      refresh();
    },
    targetMaxHp: () => enemy.maxHp,
    startCooldown: (id, s) => { cooldowns[id] = world.time + s; refresh(); },
    startGcd: (s) => { world.heroState.gcdUntil = world.time + s; refresh(); },
    setPotions: (n) => { world.heroState.potions = n; refresh(); },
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
