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
  queue: Array<{ ability: AbilityId; target: number | null }>;
}
declare global {
  interface Window {
    __fx: Fx;
  }
}

/** Queues an ability (GCD, cooldown and Wut cleared first) and waits until the sim reports it. */
async function fire(page: Page, ability: AbilityId, target: number | null = null): Promise<void> {
  const before = await page.evaluate(() => window.__fx.seen.length);
  await page.evaluate(
    ([ability, target]) => {
      const w = window.__gameDebug!.game.world;
      w.heroState.gcdUntil = 0;
      w.heroState.cooldowns[ability as AbilityId] = 0;
      w.heroState.rage = 100;
      window.__fx.queue.push({ ability: ability as AbilityId, target: target as number | null });
    },
    [ability, target] as const,
  );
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

  await page.goto('/?perf=1&debug=1&seed=7');
  await page.waitForFunction(() => window.__game?.ready === true, null, { timeout: 240_000 });
  expect(await page.evaluate(() => window.__bench.backend)).toBe('webgpu');

  // A bot that logs every sim event and fires queued abilities; otherwise the hero stands still.
  await page.evaluate(() => {
    const dbg = window.__gameDebug!;
    window.__fx = { seen: [], queue: [] };
    dbg.bot((world) => {
      for (const ev of world.events) window.__fx.seen.push(ev.type === 'ability' ? `ability:${ev.ability}` : ev.type);
      const next = window.__fx.queue.shift();
      return { move: { x: 0, z: 0 }, cameraYaw: 0, ability: next?.ability ?? null, target: next?.target ?? null };
    });
    dbg.timeScale(1);
  });

  // Next to the first crab group: it pulls, the crabs hit the hero.
  const [crab, thug] = await page.evaluate(() => [window.__game!.enemyIds[0], window.__game!.enemyIds[6]]);
  await page.evaluate(() => window.__gameDebug!.teleport(-1.2, -0.6));
  await page.waitForFunction(() => window.__fx.seen.includes('damage'), null, { timeout: 120_000, polling: 200 });

  await fire(page, 'shield_bash', crab); // Schildschlag
  await frames(page, 12);
  await fire(page, 'thunder_clap'); // Donnerhieb: ground ring, dust, light
  await frames(page, 20);
  await fire(page, 'shield_throw', thug); // Schildwurf: flying shield and trail
  await page.waitForFunction(() => window.__fx.seen.includes('projectile'), null, { timeout: 60_000, polling: 100 });
  await frames(page, 6);
  await fire(page, 'shield_wall');
  await fire(page, 'roll');
  await frames(page, 6);
  await page.evaluate(() => (window.__gameDebug!.game.world.hero.hp = 60));
  await fire(page, 'potion'); // Heiltrank: green sparks
  await frames(page, 20);
  // a hit taken: flash on the hero (and the crabs' flashes from the hero's hits above)
  const hits = await page.evaluate(() => window.__fx.seen.filter((t) => t === 'damage').length);
  await page.waitForFunction((n) => window.__fx.seen.filter((t) => t === 'damage').length > n, hits, { timeout: 60_000, polling: 200 });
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
