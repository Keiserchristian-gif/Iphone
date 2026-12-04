import { expect, test, type Page } from '@playwright/test';
import type { GameInfo } from '../../src/game/gameScene';

// The game renders on the software rasteriser here: loading takes a while and frames are slow, so the
// sim runs slower than real time (at most 3 ticks per frame).
test.setTimeout(180_000);
test.use({ hasTouch: true, viewport: { width: 956, height: 440 } });

type Info = Omit<GameInfo, 'screenPos'>;
const info = (page: Page) => page.evaluate(() => JSON.parse(JSON.stringify(window.__game)) as Info);
const screenOf = (page: Page, id: number) => page.evaluate((id) => window.__game!.screenPos(id), id);

async function open(page: Page, query = ''): Promise<string[]> {
  const errors: string[] = [];
  page.on('pageerror', (e) => errors.push(e.message));
  await page.goto(`/?webgl=1&seed=7${query}`);
  await page.waitForFunction(() => window.__game?.ready === true, null, { timeout: 120_000 });
  return errors;
}

test('the game starts, walks, targets by tap and fights', async ({ page }) => {
  const errors = await open(page);
  await expect(page.locator('#loading')).toHaveCount(0, { timeout: 10_000 });
  await expect(page.locator('.hud-hero')).toBeVisible();
  await expect(page.locator('#controls [data-ability="shield_bash"]')).toBeVisible();
  const start = await info(page);
  expect(start.enemiesAlive).toBe(9);
  expect(start.target).toBeNull();

  // Tap the first crab where it is drawn: it becomes the target.
  const crab = start.enemyIds[0];
  const at = await screenOf(page, crab);
  expect(at).not.toBeNull();
  expect(at!.x).toBeGreaterThan(956 * 0.45); // in the camera half, where a tap is a tap
  await page.touchscreen.tap(at!.x, at!.y);
  await expect.poll(async () => (await info(page)).target, { timeout: 20_000 }).toBe(crab);

  // Hold the joystick up for 2 s: the hero walks away from the camera (+x at the start).
  const cdp = await page.context().newCDPSession(page);
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [{ x: 150, y: 320, id: 1 }] });
  for (let i = 1; i <= 6; i++) {
    await cdp.send('Input.dispatchTouchEvent', { type: 'touchMove', touchPoints: [{ x: 150, y: 320 - i * 15, id: 1 }] });
  }
  await page.waitForTimeout(2000);
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] });
  const walked = await info(page);
  expect(walked.heroPos.x - start.heroPos.x).toBeGreaterThan(1);
  expect(Math.abs(walked.heroPos.z - start.heroPos.z)).toBeLessThan(walked.heroPos.x - start.heroPos.x);

  // The crabs come; auto-attack and their hits build Wut. Then Schildschlag: its 30 shows up.
  await expect.poll(async () => (await info(page)).rage, { timeout: 120_000, intervals: [500] }).toBeGreaterThanOrEqual(15);
  const button = await page.locator('#controls [data-ability="shield_bash"]').boundingBox();
  await page.touchscreen.tap(button!.x + button!.width / 2, button!.y + button!.height / 2);
  // Only Schildschlag deals exactly 30 (auto-attack 12-16, crabs 6-9).
  await expect(page.locator('.hud-float.dealt', { hasText: /^30$/ })).toBeVisible({ timeout: 20_000 });

  expect(errors).toEqual([]);
  expect(await page.evaluate(() => window.__bench.error)).toBeNull();
});

test('the budget holds with all nine enemies in view (?gamecam=overview)', async ({ page }) => {
  const errors = await open(page, '&gamecam=overview');
  await page.waitForTimeout(500);
  const { enemyIds } = await info(page);
  expect(enemyIds).toHaveLength(9);
  for (const id of enemyIds) {
    const p = await screenOf(page, id);
    expect(p, `enemy ${id} on screen`).not.toBeNull();
    expect(p!.x).toBeGreaterThan(0);
    expect(p!.x).toBeLessThan(956);
    expect(p!.y).toBeGreaterThan(0);
    expect(p!.y).toBeLessThan(440);
  }
  const bench = await page.evaluate(() => window.__bench);
  expect(bench.backend).toBe('webgl2');
  expect(bench.drawCalls).toBeGreaterThan(0);
  expect(bench.drawCalls).toBeLessThanOrEqual(150);
  expect(bench.triangles).toBeGreaterThan(0);
  expect(bench.triangles).toBeLessThanOrEqual(300_000);
  expect(errors).toEqual([]);
});

test('look-dev pages stay on the look-dev scene; the game is the default', async ({ page }) => {
  await page.goto('/?webgl=1&bench=1');
  await page.waitForFunction(() => window.__bench?.ready === true, null, { timeout: 120_000 });
  expect(await page.evaluate(() => window.__game)).toBeUndefined();
  await expect(page.locator('#controls')).toHaveCount(0);
});
