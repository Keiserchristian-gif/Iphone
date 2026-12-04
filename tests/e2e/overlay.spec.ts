import { expect, test } from '@playwright/test';

test('perf overlay shows live stats inside the landscape viewport', async ({ page }) => {
  await page.setViewportSize({ width: 956, height: 440 });
  await page.goto('/?perf=1&webgl=1');
  const overlay = page.locator('#perf');
  await expect(overlay).toBeVisible();
  // Digits before "fps" exclude the "-- fps" placeholder, so update() must have run.
  await expect(overlay).toHaveText(/\d+ fps/);
  const box = await overlay.boundingBox();
  expect(box).not.toBeNull();
  expect(box!.x).toBeGreaterThanOrEqual(0);
  expect(box!.y).toBeGreaterThanOrEqual(0);
  expect(box!.x + box!.width).toBeLessThanOrEqual(956);
  expect(box!.y + box!.height).toBeLessThanOrEqual(440);
});

test('perf overlay is absent without ?perf=1', async ({ page }) => {
  await page.setViewportSize({ width: 956, height: 440 });
  await page.goto('/?webgl=1');
  await expect(page.locator('#game')).toBeAttached();
  await page.waitForFunction(() => document.documentElement.dataset.backend !== undefined);
  await expect(page.locator('#perf')).toHaveCount(0);
});
