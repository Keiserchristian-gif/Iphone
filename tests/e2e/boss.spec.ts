import { expect, test, type Page } from '@playwright/test';
import type { GameInfo } from '../../src/game/gameScene';

// `?boss=1` puts the Abgrundkrabbe alone in the grotto hall (BOSS_GROTTO_TEST_SPAWN). The software
// rasteriser loads slowly, so the timeouts are generous.
test.setTimeout(180_000);
test.use({ hasTouch: true, viewport: { width: 956, height: 440 } });

type Info = Omit<GameInfo, 'screenPos'>;
const info = (page: Page) => page.evaluate(() => JSON.parse(JSON.stringify(window.__game)) as Info);

test('the boss bar shows once the Abgrundkrabbe is pulled', async ({ page }) => {
  const errors: string[] = [];
  page.on('pageerror', (e) => errors.push(e.message));
  await page.goto('/?webgl=1&boss=1&debug=1&seed=7&map=grotto');
  await page.waitForFunction(() => window.__game?.ready === true, null, { timeout: 120_000 });

  // Before the pull: the boss stands in the hall, no bar.
  const before = await info(page);
  expect(before.boss).toBeTruthy();
  expect(before.boss!.engaged).toBe(false);
  expect(before.boss!.hp).toBe(before.boss!.maxHp);
  await expect(page.locator('.hud-boss')).toBeHidden();

  // Step into its aggro radius (it stands at 0, -1): it pulls, the bar comes up with its name.
  await page.evaluate(() => window.__gameDebug!.teleport(-5, -1));
  await expect(page.locator('.hud-boss')).toBeVisible({ timeout: 30_000 });
  await expect(page.locator('.hud-boss')).toContainText('Abgrundkrabbe');
  const pulled = await info(page);
  expect(pulled.boss!.engaged).toBe(true);
  expect(errors).toEqual([]);
});
