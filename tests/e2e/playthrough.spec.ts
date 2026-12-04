import { expect, test, type Page } from '@playwright/test';
import { botBrain, installBot, type BotResult } from './support/bot';

// The whole encounter at 16x sim speed on the software rasteriser; 240 s of sim time is the budget, at most
// one death. SEED=n picks the seed (default 11).
test.setTimeout(600_000);
test.use({ viewport: { width: 956, height: 440 } });

const SIM_BUDGET = 240;

async function open(page: Page): Promise<string[]> {
  const errors: string[] = [];
  page.on('pageerror', (e) => errors.push(e.message));
  page.on('console', (m) => m.type() === 'error' && errors.push(m.text()));
  await page.goto(`/?webgl=1&map=grotto&debug=1&simspeed=16&seed=${process.env.SEED ?? 11}`);
  await page.waitForFunction(() => window.__game?.ready === true, null, { timeout: 120_000 });
  return errors;
}

test('a bot clears all three groups within 240 s of sim time', async ({ page }) => {
  const errors = await open(page);
  await page.evaluate(([install, brain]) => new Function(`return (${install})`)()(brain), [installBot.toString(), botBrain.toString()] as const);
  const result = await page
    .waitForFunction(() => {
      const r = window.__bot!;
      return r.clearedAt !== null || r.time > 240 ? r : false;
    }, null, { timeout: 540_000, polling: 500 })
    .then((h) => h.jsonValue() as Promise<BotResult>);
  console.log('play-through', JSON.stringify(result));
  expect(result.clearedAt, JSON.stringify(result)).not.toBeNull();
  expect(result.clearedAt!).toBeLessThanOrEqual(SIM_BUDGET);
  expect(result.deaths).toBeLessThanOrEqual(1);
  await expect(page.locator('.hud-cleared')).toBeVisible();
  await expect(page.locator('.hud-cleared .hud-banner')).toHaveText('Der Strand ist gesäubert');
  expect((await page.evaluate(() => window.__game!.enemiesAlive))).toBe(0);
  expect(errors).toEqual([]);
});

test('standing still among the thugs ends in death and a respawn with the encounter reset', async ({ page }) => {
  const errors = await open(page);
  await page.evaluate(() => {
    const dbg = window.__gameDebug!;
    const log = { died: false, respawned: false, at: 0 };
    (window as unknown as { __log: typeof log }).__log = log;
    dbg.bot((world) => {
      for (const ev of world.events) {
        if (ev.type === 'heroDeath') log.died = true;
        if (ev.type === 'respawn') (log.respawned = true), (log.at = world.time);
      }
      return { move: { x: 0, z: 0 }, cameraYaw: 0, attack: false, ability: null };
    });
    dbg.teleport(8, 3.4); // inside camp_thugs' aggro radius; the hero never moves or fights back
  });
  await page.waitForFunction(() => (window as unknown as { __log: { respawned: boolean } }).__log.respawned, null, { timeout: 480_000, polling: 500 });
  const after = await page.evaluate(() => {
    const w = window.__gameDebug!.game.world;
    const log = (window as unknown as { __log: { died: boolean } }).__log;
    return {
      died: log.died,
      hero: { x: w.hero.pos.x, z: w.hero.pos.z, hp: w.hero.hp, maxHp: w.hero.maxHp, alive: w.hero.alive },
      spawn: w.heroSpawn.pos,
      enemies: w.enemies.map((e) => ({ alive: e.entity.alive, hp: e.entity.hp, maxHp: e.entity.maxHp, state: e.state, dx: e.entity.pos.x - e.home.x, dz: e.entity.pos.z - e.home.z })),
    };
  });
  expect(after.died).toBe(true);
  expect(Math.hypot(after.hero.x - after.spawn.x, after.hero.z - after.spawn.z)).toBeLessThan(0.5);
  expect(after.hero.hp).toBe(after.hero.maxHp);
  expect(after.enemies).toHaveLength(9);
  for (const e of after.enemies) {
    expect(e.alive).toBe(true);
    expect(e.hp).toBe(e.maxHp);
    expect(e.state).toBe('idle');
    expect(Math.hypot(e.dx, e.dz)).toBeLessThan(0.5);
  }
  expect(errors).toEqual([]);
});
