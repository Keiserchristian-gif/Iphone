// Renders the four look-dev approval shots to docs/lookdev/shot_N.png (1912x880) and records
// what rendered them (backend, draw calls, triangles) in docs/lookdev/bench.json, then the four game
// shots docs/gameplay/fight_1..4.png (956x440 CSS px, DPR 2, WebGL2), staged through the `?debug=1` hooks.
// Usage: npm run screenshots   (needs a fresh `npm run build`)
//        SHOTS=fight_1,fight_3 npm run screenshots   (only those; `lookdev` names the four look-dev shots)
import { spawn } from 'node:child_process';
import { mkdirSync, writeFileSync } from 'node:fs';
import { chromium } from '@playwright/test';

const PORT = 4173;
const OUT = new URL('../docs/lookdev/', import.meta.url).pathname;
const GAME_OUT = new URL('../docs/gameplay/', import.meta.url).pathname;
const ONLY = process.env.SHOTS ? process.env.SHOTS.split(',') : null;
const want = (name) => !ONLY || ONLY.includes(name);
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
  let page;
  let t0;

  /** Fells the first `count` enemies fast: they are left with 1 HP and a scripted hero walks up to each with the
   *  attack held, with the game at 8x. Afterwards the game runs in real time again. */
  const fell = async (page, count) => {
    await page.evaluate((count) => {
      const dbg = window.__gameDebug;
      const w = dbg.game.world;
      const mine = w.enemies.slice(0, count);
      for (const e of mine) e.entity.hp = 1;
      dbg.bot((world) => {
        const cmd = { move: { x: 0, z: 0 }, cameraYaw: 0, attack: false, ability: null };
        const h = world.hero;
        const live = mine.filter((e) => e.entity.alive);
        if (!live.length) return cmd;
        const d = (e) => Math.hypot(e.entity.pos.x - h.pos.x, e.entity.pos.z - h.pos.z);
        const near = live.reduce((a, b) => (d(a) < d(b) ? a : b));
        const dx = near.entity.pos.x - h.pos.x, dz = near.entity.pos.z - h.pos.z;
        h.hp = h.maxHp; // staging only: the hero must not fall while it fells the rest
        if (d(near) > 1.6) cmd.move = { x: dx / d(near), z: -dz / d(near) };
        cmd.attack = d(near) < 3;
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

  // 1 Running along the beach towards the first crabs, thumb on the floating joystick (a real touch drag), the
  //   pad and the HUD in view; no group pulled yet.
  if (want('fight_1')) {
    page = await open();
    const cdp = await page.context().newCDPSession(page);
    await cdp.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [{ x: 170, y: 320, id: 1 }] });
    for (let i = 1; i <= 6; i++) {
      await cdp.send('Input.dispatchTouchEvent', { type: 'touchMove', touchPoints: [{ x: 170 + i * 8, y: 320 - i * 3, id: 1 }] });
    }
    await page.waitForFunction(() => window.__game.heroPos.x > -6.2, null, { timeout: 60_000, polling: 'raf' });
    await freeze(page);
    await page.waitForTimeout(500);
    const pulled = await page.evaluate(() => window.__gameDebug.game.world.groups.filter((g) => g.aggroed).map((g) => g.id));
    if (pulled.length) throw new Error(`fight_1: ${pulled.join(', ')} pulled`);
    await shoot(page, 'fight_1');
  }

  // 2 Klingenwirbel amid the three crabs of the first group: the blades whirl, the second hit's sparks fly.
  if (want('fight_2')) {
    page = await open();
    await page.evaluate(() => window.__gameDebug.teleport(-1.2, 1.2));
    await page.waitForFunction(
      () => {
        const w = window.__gameDebug.game.world;
        const h = w.hero.pos;
        return w.enemies.slice(0, 3).filter((e) => Math.hypot(e.entity.pos.x - h.x, e.entity.pos.z - h.z) < 2.6).length >= 3;
      },
      null,
      { timeout: 120_000, polling: 'raf' },
    );
    t0 = await simTime(page);
    await page.keyboard.press('1');
    await untilSim(page, t0 + 0.4 + 0.05);
    await freeze(page);
    await page.waitForTimeout(700);
    await shoot(page, 'fight_2');
  }

  // 3 Gleve werfen among the thugs: the glaive has struck one and is on its way to the next while a thug winds
  //   up (its red cone on the sand).
  if (want('fight_3')) {
    page = await open();
    await fell(page, 6); // the crabs first, so nothing else joins in
    // staged: the hero in the camp facing east, two thugs ahead of her (the glaive's first two targets) and the
    // third beside her, below on screen, about to strike: it is outside her aim, so its red cone stays up
    await page.evaluate(() => {
      const dbg = window.__gameDebug;
      const w = dbg.game.world;
      dbg.teleport(7.6, 3.6);
      w.hero.hp = w.hero.maxHp;
      w.hero.yaw = w.hero.prevYaw = Math.PI / 2;
      const spots = [{ x: 9.5, z: 3.1 }, { x: 11.3, z: 4.4 }, { x: 7.5, z: 5.2 }];
      w.enemies.slice(6).forEach((e, i) => {
        const p = w.nav.nearestWalkable(spots[i], e.entity.radius);
        e.entity.pos = { x: p.x, z: p.z };
        e.entity.prevPos = { x: p.x, z: p.z };
        e.entity.yaw = e.entity.prevYaw = Math.atan2(7.6 - p.x, 3.6 - p.z);
      });
      w.pullGroup('camp_thugs');
    });
    // wait until the thug beside her has just begun to wind up
    await page.waitForFunction(
      () => {
        const w = window.__gameDebug.game.world;
        w.hero.hp = w.hero.maxHp;
        const e = w.enemies[8];
        return e.hitAt !== null && e.hitAt - w.time > 0.5;
      },
      null,
      { timeout: 120_000, polling: 'raf' },
    );
    await page.evaluate(() => window.__gameDebug.timeScale(0.12));
    await page.keyboard.press('2');
    await page.waitForFunction(
      () => {
        const w = window.__gameDebug.game.world;
        const p = w.projectiles[0];
        if (!p || p.hit.length < 1 || !p.target) return false;
        const t = w.entities.get(p.target);
        const last = w.entities.get(p.hit[p.hit.length - 1]);
        // past half way from the thug it struck to the next one (sim position), clear of the first hit's flash
        return Math.hypot(p.pos.x - last.pos.x, p.pos.z - last.pos.z) > 0.5 * Math.hypot(t.pos.x - last.pos.x, t.pos.z - last.pos.z);
      },
      null,
      { timeout: 60_000, polling: 'raf' },
    );
    await page.waitForTimeout(150); // the drawn glaive catches up with the tick (interpolation)
    await freeze(page);
    await page.waitForTimeout(700);
    await shoot(page, 'fight_3');
  }

  // 4 The beach is cleared: all nine felled by the scripted hero (enemies at 1 HP), the banner is up.
  if (want('fight_4')) {
    page = await open();
    await fell(page, 9);
    await page.evaluate(() => {
      window.__gameDebug.game.world.hero.hp = 171;
    });
    await page.waitForSelector('.hud-cleared:not([hidden])');
    await page.waitForTimeout(1500);
    await shoot(page, 'fight_4');
  }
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
  for (let shot = 1; shot <= 4 && want('lookdev'); shot++) {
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
  if (want('lookdev')) writeFileSync(`${OUT}bench.json`, `${JSON.stringify(record, null, 2)}\n`);
  await context.close();
  await gameShots(browser);
  await browser.close();
} finally {
  stop();
}
process.exit(0);

