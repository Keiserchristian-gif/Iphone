// Renders the game screenshots to docs/gameplay/game_{start,fight,overview}.png (956x440 CSS px, DPR 2,
// WebGL2) and prints what rendered them. Staged through the `?debug=1` hooks: the fight shot targets
// the first crab, puts the hero next to its group, waits for the crabs, uses Donnerhieb and freezes
// the game 0.28 s after the impact.
// Usage: npm run build && node tools/game_screenshots.mjs
import { spawn } from 'node:child_process';
import { mkdirSync } from 'node:fs';
import { chromium } from '@playwright/test';

const PORT = 4175;
const OUT = new URL('../docs/gameplay/', import.meta.url).pathname;
mkdirSync(OUT, { recursive: true });

const server = spawn('node_modules/.bin/vite', ['preview', '--port', String(PORT), '--strictPort'], {
  stdio: ['ignore', 'pipe', 'inherit'],
});
const stop = () => server.kill('SIGTERM');
process.on('exit', stop);

try {
  await new Promise((resolve, reject) => {
    server.on('exit', (code) => reject(new Error(`vite preview exited early (${code})`)));
    server.stdout.on('data', (chunk) => /localhost:\d+/.test(String(chunk)) && resolve());
  });
  const browser = await chromium.launch();
  const context = await browser.newContext({ viewport: { width: 956, height: 440 }, deviceScaleFactor: 2, hasTouch: true });

  const open = async (query = '') => {
    const page = await context.newPage();
    page.on('pageerror', (e) => {
      throw e;
    });
    await page.goto(`http://localhost:${PORT}/?webgl=1&map=grotto&debug=1&seed=3${query}`);
    await page.waitForFunction(() => window.__game?.ready === true, null, { timeout: 120_000 });
    await page.waitForTimeout(800); // the loading screen fades out
    return page;
  };
  const shoot = async (page, name) => {
    const bench = await page.evaluate(() => window.__bench);
    if (bench.backend !== 'webgl2' || bench.error) throw new Error(`${name}: ${JSON.stringify(bench)}`);
    await page.screenshot({ path: `${OUT}${name}.png` });
    console.log(`${name}.png`, JSON.stringify({ drawCalls: bench.drawCalls, triangles: bench.triangles }));
    await page.close();
  };

  // 1 Start: the hero at the entrance, seen from behind.
  let page = await open();
  await page.waitForTimeout(1500);
  await shoot(page, 'game_start');

  // 2 Mid-fight: Donnerhieb amid the first crab group.
  page = await open();
  const crab = await page.evaluate(() => window.__game.enemyIds[0]);
  const at = await page.evaluate((id) => window.__game.screenPos(id), crab);
  await page.touchscreen.tap(at.x, at.y);
  await page.waitForFunction((id) => window.__game.target === id, crab);
  await page.evaluate(() => window.__gameDebug.teleport(-1.2, -0.6));
  await page.waitForFunction(
    () => {
      const w = window.__gameDebug.game.world;
      const h = w.hero.pos;
      return w.enemies.slice(0, 3).filter((e) => Math.hypot(e.entity.pos.x - h.x, e.entity.pos.z - h.z) < 2.6).length >= 2;
    },
    null,
    { timeout: 120_000, polling: 200 },
  );
  await page.waitForTimeout(600);
  await page.evaluate(() => window.__gameDebug.setRage(100));
  const t0 = await page.evaluate(() => window.__gameDebug.game.world.time);
  await page.keyboard.press('2');
  await page.waitForFunction((t0) => window.__gameDebug.game.world.time >= t0 + 0.45 + 0.28, t0, { timeout: 60_000, polling: 'raf' });
  await page.evaluate(() => window.__gameDebug.timeScale(0));
  await page.waitForTimeout(700);
  await shoot(page, 'game_fight');

  // 3 Overview: the fixed debug camera of the budget test, all nine enemies in view.
  page = await open('&gamecam=overview');
  await shoot(page, 'game_overview');

  await browser.close();
} finally {
  stop();
}
process.exit(0);
