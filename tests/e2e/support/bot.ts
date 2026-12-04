/**
 * The play-through bot. `installBot` is serialised into the page (page.evaluate), so it must not touch
 * anything outside itself. It plays the Wächter through `window.__gameDebug.bot`, one command per sim tick:
 * groups one at a time (never walks into the next one while fighting), Donnerhieb when two or more
 * enemies are in range, Schildschlag in melee, Schildwurf on the way in, potion below 35 % HP.
 * Results land in `window.__bot`.
 */
export interface BotResult {
  /** Sim time of the `cleared` event, null before it. */
  clearedAt: number | null;
  deaths: number;
  potionsUsed: number;
  minHp: number;
  /** Sim seconds the bot has played. */
  time: number;
}

declare global {
  interface Window {
    __bot?: BotResult;
  }
}

export function installBot(): void {
  const dbg = window.__gameDebug!;
  const world = dbg.game.world;
  const res: BotResult = { clearedAt: null, deaths: 0, potionsUsed: 0, minHp: world.hero.hp, time: 0 };
  window.__bot = res;
  const IDLE = { x: 0, z: 0 };
  const CLAP_RANGE = 5, BASH_RANGE = 2.5, THROW_RANGE = 20, MELEE = 2.0;
  let lastPotions = world.heroState.potions;

  dbg.bot((w) => {
    const hero = w.hero;
    const hs = w.heroState;
    res.time = w.time;
    for (const ev of w.events) {
      if (ev.type === 'cleared' && res.clearedAt === null) res.clearedAt = w.time;
      if (ev.type === 'heroDeath') res.deaths++;
    }
    if (hs.potions < lastPotions) res.potionsUsed += lastPotions - hs.potions;
    lastPotions = hs.potions;
    res.minHp = Math.min(res.minHp, hero.hp);
    const cmd = { move: IDLE, cameraYaw: 0, ability: null as null | 'shield_bash' | 'thunder_clap' | 'shield_throw' | 'potion' | 'shield_wall', target: null as null | number };
    if (!hero.alive) return cmd;

    const live = w.enemies.filter((e) => e.entity.alive);
    if (!live.length) return cmd;
    const dist = (e: (typeof live)[number]) => Math.hypot(e.entity.pos.x - hero.pos.x, e.entity.pos.z - hero.pos.z);
    const engaged = live.filter((e) => e.group.aggroed);
    const ready = (id: 'shield_bash' | 'thunder_clap' | 'shield_throw' | 'potion' | 'shield_wall', rage: number) =>
      w.time >= hs.cooldowns[id] && (id === 'potion' || w.time >= hs.gcdUntil) && hs.rage >= rage;
    const walk = (x: number, z: number, stopAt: number) => {
      const dx = x - hero.pos.x, dz = z - hero.pos.z;
      const d = Math.hypot(dx, dz);
      // cameraYaw 0: world direction (x, z) = stick (x, -z)
      if (d > stopAt) cmd.move = { x: dx / d, z: -dz / d };
    };
    const byDist = (list: typeof live) => list.slice().sort((a, b) => dist(a) - dist(b));

    // A potion heals 40 %: drink as soon as it is ready and HP is down to 60 % in a fight (90 % between fights).
    const hpFrac = hero.hp / hero.maxHp;
    if (hs.potions > 0 && ready('potion', 0) && hpFrac <= (engaged.length ? 0.6 : 0.9)) cmd.ability = 'potion';
    // Schildwall (-60 % damage taken, 8 s) once a pack has taken a fifth of the HP.
    else if (engaged.length >= 2 && hpFrac < 0.8 && w.time >= hs.cooldowns.shield_wall) cmd.ability = 'shield_wall';

    if (engaged.length) {
      const near = byDist(engaged)[0];
      if (hs.target !== near.entity.id || !near.entity.alive) cmd.target = near.entity.id;
      walk(near.entity.pos.x, near.entity.pos.z, MELEE);
      if (!cmd.ability) {
        const inClap = engaged.filter((e) => dist(e) <= CLAP_RANGE).length;
        const d = dist(near);
        if (inClap >= 2 && ready('thunder_clap', 20)) cmd.ability = 'thunder_clap';
        else if (d <= BASH_RANGE && ready('shield_bash', 15)) cmd.ability = 'shield_bash';
        else if (d <= THROW_RANGE && d > BASH_RANGE && ready('shield_throw', 10)) cmd.ability = 'shield_throw';
        else if (inClap >= 1 && ready('thunder_clap', 20) && hs.rage >= 60) cmd.ability = 'thunder_clap';
      }
      return cmd;
    }
    // Nobody pulled: walk to the first group that still has a live member (groups in encounter order).
    // Between fights the potion cooldown is the only way to heal: wait for it rather than pull hurt.
    if (hpFrac < 0.9 && hs.potions > 0) return cmd;
    const next = w.groups.find((g) => g.members.some((m) => m.entity.alive))!;
    // The thugs hit hardest: go in with Schildwall ready.
    if (next.id === 'camp_thugs' && w.time < hs.cooldowns.shield_wall) return cmd;
    const target = byDist(next.members.filter((m) => m.entity.alive))[0];
    walk(target.entity.pos.x, target.entity.pos.z, 0.5);
    return cmd;
  });
}
