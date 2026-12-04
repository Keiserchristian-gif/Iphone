// Renders the four look-dev approval shots to docs/lookdev/shot_N.png (1912x880) and records
// what rendered them (backend, draw calls, triangles) in docs/lookdev/bench.json, then the four game
// shots docs/gameplay/fight_1..4.png (956x440 CSS px, DPR 2, WebGL2), staged through the `?debug=1` hooks.
// Usage: npm run screenshots   (needs a fresh `npm run build`)
import { spawn } from 'node:child_process';
import { mkdirSync, writeFileSync } from 'node:fs';
import { chromium } from '@playwright/test';

const PORT = 4173;
const OUT = new URL('../docs/lookdev/', import.meta.url).pathname;
const GAME_OUT = new URL('../docs/gameplay/', import.meta.url).pathname;
mkdirSync(OUT, { recursive: true });
mkdirSync(GAME_OUT, { recursive: true });

/** The four gameplay shots. A phone in landscape has ~59 px of Dynamic Island / home-bar inset: emulated by
 *  the safe-area custom properties the controls and the HUD read. */
async function gameShots(browser) {
  const context = await browser.newContext({ viewport: { width: 956, height: 440 }, deviceScaleFactor: 2, hasTouch: true });
  const open = async () => {
    const page = await context.newPage();
    page.on('pageerror', (e) => {
      throw e;
    });
    await page.goto(`http://localhost:${PORT}/?webgl=1&debug=1&simspeed=8&seed=3`);
    await page.waitForFunction(() => window.__game?.ready === true, null, { timeout: 120_000 });
    await page.evaluate(() => {
      window.__gameDebug.timeScale(1); // `simspeed` only raised the tick budget; the stills run in real time
      const root = document.documentElement.style;
      root.setProperty('--safe-left', '59px');
      root.setProperty('--safe-right', '59px');
      root.setProperty('--safe-bottom', '21px');
    });
    await page.waitForTimeout(800); // the loading screen fades out
    return page;
  };
  const shoot = async (page, name) => {
    const bench = await page.evaluate(() => window.__bench);
    if (bench.backend !== 'webgl2' || bench.error) throw new Error(`${name}: ${JSON.stringify(bench)}`);
    await page.screenshot({ path: `${GAME_OUT}${name}.png` });
    console.log(`${name}.png`, JSON.stringify({ drawCalls: bench.drawCalls, triangles: bench.triangles }));
    await page.close();
  };
  const simTime = (page) => page.evaluate(() => window.__gameDebug.game.world.time);
  const untilSim = (page, t) =>
    page.waitForFunction((t) => window.__gameDebug.game.world.time >= t, t, { timeout: 120_000, polling: 'raf' });
  const freeze = (page) => page.evaluate(() => window.__gameDebug.timeScale(0));

  /** Fells the first `count` enemies fast: they are left with 1 HP and a scripted hero walks up to each, with the
   *  game at 8x. Afterwards the game runs in real time again and the hero is as the staging wants it. */
  const fell = async (page, count) => {
    await page.evaluate((count) => {
      const dbg = window.__gameDebug;
      const w = dbg.game.world;
      const mine = w.enemies.slice(0, count);
      for (const e of mine) e.entity.hp = 1;
      dbg.bot((world) => {
        const cmd = { move: { x: 0, z: 0 }, cameraYaw: 0, ability: null, target: null };
        const h = world.hero;
        const live = mine.filter((e) => e.entity.alive);
        if (!live.length) return cmd;
        const d = (e) => Math.hypot(e.entity.pos.x - h.pos.x, e.entity.pos.z - h.pos.z);
        const near = live.reduce((a, b) => (d(a) < d(b) ? a : b));
        const dx = near.entity.pos.x - h.pos.x, dz = near.entity.pos.z - h.pos.z;
        world.heroState.rage = 100;
        h.hp = h.maxHp; // staging only: the hero must not fall while it fells the rest
        if (d(near) > 2) cmd.move = { x: dx / d(near), z: -dz / d(near) };
        else if (world.time >= world.heroState.gcdUntil) cmd.ability = 'shield_bash';
        cmd.target = near.entity.id;
        return cmd;
      });
      dbg.timeScale(8);
    }, count);
    await page.waitForFunction((count) => window.__gameDebug.game.world.enemies.slice(0, count).every((e) => !e.entity.alive), count, {
      timeout: 240_000,
      polling: 250,
    });
    await page.evaluate(() => {
      window.__gameDebug.bot(null);
      window.__gameDebug.timeScale(1);
    });
  };

  // 1 Running along the beach, thumb on the floating joystick (a real touch drag).
  let page = await open();
  const cdp = await page.context().newCDPSession(page);
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [{ x: 130, y: 330, id: 1 }] });
  for (let i = 1; i <= 6; i++) {
    await cdp.send('Input.dispatchTouchEvent', { type: 'touchMove', touchPoints: [{ x: 130 + i * 2, y: 330 - i * 10, id: 1 }] });
  }
  await page.waitForFunction(() => window.__game.heroPos.x > -6.6, null, { timeout: 60_000, polling: 100 });
  await page.waitForTimeout(150);
  await shoot(page, 'fight_1');

  // 2 Donnerhieb amid the three crabs of the first group.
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
  let t0 = await simTime(page);
  await page.keyboard.press('2');
  await untilSim(page, t0 + 0.45 + 0.28);
  await freeze(page);
  await page.waitForTimeout(700);
  await shoot(page, 'fight_2');

  // 3 Schildwurf towards a thug: the first throw has landed (its number is still rising), the second is in flight.
  page = await open();
  await fell(page, 6); // the crabs first, so nothing hits the hero while the shot is staged
  await page.evaluate(() => {
    const w = window.__gameDebug.game.world;
    window.__gameDebug.teleport(1.8, 1.9);
    w.hero.hp = w.hero.maxHp;
    w.heroState.cooldowns.shield_bash = 0;
    w.heroState.gcdUntil = 0;
    window.__gameDebug.setRage(100);
  });
  await page.waitForTimeout(1500);
  const thug = await page.evaluate(() => window.__game.enemyIds[6]);
  await page.evaluate((id) => {
    window.__gameDebug.command({ move: { x: 0, z: 0 }, cameraYaw: 0, ability: null, target: id });
  }, thug);
  await page.waitForFunction((id) => window.__game.target === id, thug);
  await page.evaluate((id) => {
    // face the thug, so the follow camera settles behind the hero looking at it
    const w = window.__gameDebug.game.world;
    const e = w.entities.get(id);
    w.hero.yaw = w.hero.prevYaw = Math.atan2(e.pos.x - w.hero.pos.x, e.pos.z - w.hero.pos.z);
    window.__gameDebug.command(null);
  }, thug);
  await page.waitForTimeout(3000);
  t0 = await simTime(page);
  await page.keyboard.press('3');
  await page.waitForFunction((id) => window.__gameDebug.game.world.entities.get(id).hp < 110, thug, { timeout: 60_000, polling: 'raf' });
  await page.evaluate(() => {
    const w = window.__gameDebug.game.world;
    w.heroState.cooldowns.shield_throw = 0;
    w.heroState.gcdUntil = 0;
    w.heroState.rage = 100;
  });
  await page.keyboard.press('3');
  await page.waitForFunction(() => window.__gameDebug.game.world.projectiles.length > 0, null, { timeout: 30_000, polling: 'raf' });
  t0 = await simTime(page);
  await untilSim(page, t0 + 0.2);
  await freeze(page);
  await page.waitForTimeout(700);
  await shoot(page, 'fight_3');

  // 4 The beach is cleared: all nine felled by the scripted hero (enemies at 1 HP), the banner is up.
  page = await open();
  await fell(page, 9);
  await page.evaluate(() => {
    window.__gameDebug.game.world.hero.hp = 171;
  });
  await page.waitForSelector('.hud-cleared:not([hidden])');
  await page.waitForTimeout(1500);
  await shoot(page, 'fight_4');
  await context.close();
}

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
  const context = await browser.newContext({ viewport: { width: 956, height: 440 }, deviceScaleFactor: 2 });
  const record = {};
  for (let shot = 1; shot <= 4; shot++) {
    const page = await context.newPage();
    await page.goto(`http://localhost:${PORT}/?webgl=1&shot=${shot}`);
    await page.waitForFunction(() => window.__bench?.ready === true, null, { timeout: 120_000 });
    const bench = await page.evaluate(() => window.__bench);
    // The shots are only comparable when all come from the backend that was asked for.
    if (bench.backend !== 'webgl2') throw new Error(`shot ${shot}: expected backend webgl2, got ${bench.backend}`);
    if (bench.error) throw new Error(`shot ${shot}: ${bench.error}`);
    record[`shot_${shot}`] = { backend: bench.backend, drawCalls: bench.drawCalls, triangles: bench.triangles };
    await page.screenshot({ path: `${OUT}shot_${shot}.png` });
    console.log(`shot_${shot}.png`, JSON.stringify(bench));
    await page.close();
  }
  writeFileSync(`${OUT}bench.json`, `${JSON.stringify(record, null, 2)}\n`);
  await context.close();
  await gameShots(browser);
  await browser.close();
} finally {
  stop();
}
process.exit(0);

