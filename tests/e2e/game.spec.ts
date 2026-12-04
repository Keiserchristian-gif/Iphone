import { expect, test, type Page } from '@playwright/test';
import type { GameInfo } from '../../src/game/gameScene';

// The game renders on the software rasteriser here: loading takes a while and frames are slow, so the
// sim runs slower than real time (at most 3 ticks per frame).
test.setTimeout(180_000);
test.use({ hasTouch: true, viewport: { width: 956, height: 440 } });

type Info = Omit<GameInfo, 'screenPos'>;
const info = (page: Page) => page.evaluate(() => JSON.parse(JSON.stringify(window.__game)) as Info);
const screenOf = (page: Page, id: number) => page.evaluate((id) => window.__game!.screenPos(id), id);

/** Opens the game; most tests here play the old grotto (`map=grotto`), whose layout they know. */
async function open(page: Page, query = '&map=grotto'): Promise<string[]> {
  const errors: string[] = [];
  page.on('pageerror', (e) => errors.push(e.message));
  await page.goto(`/?webgl=1&seed=7${query}`);
  await page.waitForFunction(() => window.__game?.ready === true, null, { timeout: 120_000 });
  return errors;
}

test('the game starts, walks screen-relative and fights with the attack held', async ({ page }) => {
  const errors = await open(page);
  await expect(page.locator('#loading')).toHaveCount(0, { timeout: 10_000 });
  await expect(page.locator('.hud-hero')).toBeVisible();
  await expect(page.locator('#controls [data-ability="attack"]')).toBeVisible();
  const start = await info(page);
  expect(start.enemiesAlive).toBe(9);

  // The hero (entity 1) stands in the middle of the screen.
  const heroAt = await page.evaluate(() => window.__game!.screenPos(1));
  expect(heroAt).not.toBeNull();
  expect(Math.abs(heroAt!.x - 478)).toBeLessThan(80);
  expect(Math.abs(heroAt!.y - 220)).toBeLessThan(110);

  // Hold the joystick to the right for 2 s: the hero walks to the right of the screen (+x).
  const cdp = await page.context().newCDPSession(page);
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [{ x: 150, y: 300, id: 1 }] });
  for (let i = 1; i <= 6; i++) {
    await cdp.send('Input.dispatchTouchEvent', { type: 'touchMove', touchPoints: [{ x: 150 + i * 12, y: 300, id: 1 }] });
  }
  await page.waitForTimeout(2000);
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] });
  const walked = await info(page);
  expect(walked.heroPos.x - start.heroPos.x).toBeGreaterThan(1);
  expect(Math.abs(walked.heroPos.z - start.heroPos.z)).toBeLessThan((walked.heroPos.x - start.heroPos.x) / 3);

  // On towards the first crabs (right and down the screen) with a thumb held on the right half: the attack
  // swings at whatever comes into reach and the numbers show up.
  const toward = await page.evaluate(() => {
    const h = window.__game!.heroPos;
    const dx = 0.6 - h.x, dz = 4.6 - h.z, l = Math.hypot(dx, dz);
    return { x: dx / l, y: dz / l }; // stick y down = +z on screen
  });
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [{ x: 150, y: 300, id: 1 }, { x: 640, y: 80, id: 2 }] });
  await cdp.send('Input.dispatchTouchEvent', {
    type: 'touchMove',
    touchPoints: [{ x: 150 + toward.x * 60, y: 300 + toward.y * 60, id: 1 }, { x: 640, y: 80, id: 2 }],
  });
  await expect(page.locator('.hud-float.dealt, .hud-float.crit').first()).toBeVisible({ timeout: 120_000 });
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] });

  expect(errors).toEqual([]);
  expect(await page.evaluate(() => window.__bench.error)).toBeNull();
});

test('the budget holds with all nine enemies in view (?gamecam=overview)', async ({ page }) => {
  const errors = await open(page, '&map=grotto&gamecam=overview');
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

test('map 1 (the default) loads with its packs, the hero walks and the budget holds', async ({ page }) => {
  const errors = await open(page, '');
  await expect(page.locator('#loading')).toHaveCount(0, { timeout: 10_000 });
  const start = await info(page);
  expect(start.enemiesAlive).toBeGreaterThanOrEqual(48); // 47 in packs + the Abgrundkrabbe (+ hidden brood)
  expect(start.boss).toBeTruthy(); // waiting in the arena
  expect(start.boss!.engaged).toBe(false);
  // The hero starts on the beach (map1_nav.json), not in the grotto.
  expect(Math.hypot(start.heroPos.x + 51, start.heroPos.z - 12)).toBeLessThan(1);
  await page.keyboard.down('d');
  await page.waitForTimeout(1500);
  await page.keyboard.up('d');
  const walked = await info(page);
  expect(Math.hypot(walked.heroPos.x - start.heroPos.x, walked.heroPos.z - start.heroPos.z)).toBeGreaterThan(1);
  const bench = await page.evaluate(() => window.__bench);
  expect(bench.backend).toBe('webgl2');
  expect(bench.drawCalls).toBeGreaterThan(0);
  expect(bench.drawCalls).toBeLessThanOrEqual(150);
  expect(bench.triangles).toBeLessThanOrEqual(300_000);
  expect(errors).toEqual([]);
  expect(await page.evaluate(() => window.__bench.error)).toBeNull();
});

test('look-dev pages stay on the look-dev scene; the game is the default', async ({ page }) => {
  await page.goto('/?webgl=1&bench=1');
  await page.waitForFunction(() => window.__bench?.ready === true, null, { timeout: 120_000 });
  expect(await page.evaluate(() => window.__game)).toBeUndefined();
  await expect(page.locator('#controls')).toHaveCount(0);
});
