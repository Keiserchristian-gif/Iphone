import { expect, test, type Page } from '@playwright/test';
import type { AbilityId } from '../../src/sim/types';

// The phone (iPhone Safari) renders with WebGPU; every other game test forces WebGL 2. Here Chromium gets a
// software WebGPU adapter (SwiftShader over Vulkan) and the game runs on the WebGPU backend while every
// effect is triggered once: a WebGPU-only shader or validation error would land in `__bench.error` or the
// console. Without an adapter the test is skipped (it says so) rather than silently running WebGL.
// The compositor must run ANGLE on (SwiftShader) Vulkan too: with ANGLE on SwiftShader GL, headless Chromium
// cannot create the canvas swap-chain image, destroys the device on the first presented frame and every
// later `popErrorScope` rejects with "Instance dropped" (a 20-line page with one canvas shows the same).
test.use({
  hasTouch: true,
  viewport: { width: 956, height: 440 },
  launchOptions: {
    args: [
      '--enable-unsafe-webgpu',
      '--use-webgpu-adapter=swiftshader',
      '--enable-features=Vulkan,DefaultANGLEVulkan,VulkanFromANGLE',
      '--use-angle=vulkan',
      '--use-vulkan=swiftshader',
    ],
  },
});
test.setTimeout(400_000);

interface Fx {
  seen: string[];
  queue: AbilityId[];
  /** The bot holds the basic attack while this is set. */
  attack: boolean;
}
declare global {
  interface Window {
    __fx: Fx;
  }
}

/** Queues an ability (its cooldown cleared first) and waits until the sim reports it. */
async function fire(page: Page, ability: AbilityId): Promise<void> {
  const before = await page.evaluate(() => window.__fx.seen.length);
  await page.evaluate((ability) => {
    const w = window.__gameDebug!.game.world;
    w.heroState.cooldowns[ability] = 0;
    w.heroState.fury = 100;
    w.heroState.dashCharges = 2;
    window.__fx.queue.push(ability);
  }, ability);
  await page.waitForFunction(
    ([ability, before]) => window.__fx.seen.slice(before as number).includes(`ability:${ability}`),
    [ability, before] as const,
    { timeout: 60_000, polling: 100 },
  );
}

/** Lets the game render at least `n` more frames (the effects of the last event are drawn and compiled). */
async function frames(page: Page, n: number): Promise<void> {
  await page.evaluate(
    (n) =>
      new Promise<void>((resolve) => {
        let left = n;
        const tick = () => (--left <= 0 ? resolve() : requestAnimationFrame(tick));
        requestAnimationFrame(tick);
      }),
    n,
  );
}

test('the game runs on WebGPU and every effect renders without an error', async ({ page }) => {
  const errors: string[] = [];
  page.on('pageerror', (e) => errors.push(e.message));
  page.on('console', (m) => m.type() === 'error' && errors.push(m.text()));

  await page.goto('/?hud=test'); // a light page on the same origin: navigator.gpu needs a secure context
  const adapter = await page.evaluate(async () => {
    const gpu = (navigator as Navigator & { gpu?: { requestAdapter(): Promise<unknown> } }).gpu;
    return gpu ? (await gpu.requestAdapter()) !== null : false;
  });
  test.skip(!adapter, 'no WebGPU adapter in this browser (navigator.gpu missing or requestAdapter() gave null)');

  await page.goto('/?perf=1&debug=1&seed=7&map=grotto');
  await page.waitForFunction(() => window.__game?.ready === true, null, { timeout: 240_000 });
  expect(await page.evaluate(() => window.__bench.backend)).toBe('webgpu');

  // A bot that logs every sim event and fires queued abilities; otherwise the hero stands still.
  await page.evaluate(() => {
    const dbg = window.__gameDebug!;
    window.__fx = { seen: [], queue: [], attack: false };
    dbg.bot((world) => {
      for (const ev of world.events) window.__fx.seen.push(ev.type === 'ability' ? `ability:${ev.ability}` : ev.type);
      return { move: { x: 0, z: 0 }, cameraYaw: 0, attack: window.__fx.attack, ability: window.__fx.queue.shift() ?? null };
    });
    dbg.timeScale(1);
  });

  // Next to the first crab group: it pulls, the crabs wind up (red cones) and hit the hero.
  await page.evaluate(() => window.__gameDebug!.teleport(-1.2, -0.6));
  await page.waitForFunction(() => window.__fx.seen.includes('damage'), null, { timeout: 120_000, polling: 200 });

  // Glevenhieb held: slash arcs, sparks, hit-stop, flashes, enemy health bars.
  await page.evaluate(() => (window.__fx.attack = true));
  await page.waitForFunction(() => window.__fx.seen.filter((t) => t === 'swingHit').length >= 2, null, { timeout: 60_000, polling: 100 });
  await page.evaluate(() => (window.__fx.attack = false));
  await frames(page, 6);
  await fire(page, 'whirl'); // Klingenwirbel: whirling blades
  await frames(page, 20);
  await fire(page, 'glaive'); // Zorngleve: spinning glaive and trail
  await page.waitForFunction(() => window.__fx.seen.includes('projectile'), null, { timeout: 60_000, polling: 100 });
  await frames(page, 6);
  await fire(page, 'dash'); // Schattensprung: ghosts
  await frames(page, 6);
  await fire(page, 'demon'); // Dämonengestalt: aura, slam ring, light
  await frames(page, 30);
  await page.evaluate(() => (window.__gameDebug!.game.world.hero.hp = 60));
  await fire(page, 'potion'); // Heiltrank: sparks
  await frames(page, 20);
  const feedback = await page.evaluate(() => window.__game!.feedback);
  expect(feedback.slashes).toBeGreaterThan(0);
  expect(feedback.sparks).toBeGreaterThan(0);
  expect(feedback.hitStops).toBeGreaterThan(0);
  expect(feedback.telegraphs).toBeGreaterThan(0);
  // a hit taken: flash on the hero, red sparks (both crab groups may be down by now: on to the thugs)
  await page.evaluate(() => window.__gameDebug!.teleport(8, 3.4));
  const hits = await page.evaluate(() => window.__fx.seen.filter((t) => t === 'damage').length);
  await page.waitForFunction((n) => window.__fx.seen.filter((t) => t === 'damage').length > n, hits, { timeout: 180_000, polling: 200 });
  await frames(page, 6);

  // Death: the hero falls, the death overlay shows, he respawns.
  await page.evaluate(() => (window.__gameDebug!.game.world.hero.hp = 0));
  await page.waitForFunction(() => window.__fx.seen.includes('heroDeath'), null, { timeout: 60_000, polling: 100 });
  await expect(page.locator('.hud-death')).toBeVisible();
  await page.waitForFunction(() => window.__fx.seen.includes('respawn'), null, { timeout: 120_000, polling: 200 });
  await frames(page, 10);

  const bench = await page.evaluate(() => window.__bench);
  expect(bench.backend).toBe('webgpu');
  expect(bench.error).toBeNull();
  expect(errors).toEqual([]);
});
