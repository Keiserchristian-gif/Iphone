import { expect, test } from '@playwright/test';

test('perf overlay is visible inside the landscape viewport', async ({ page }) => {
  await page.setViewportSize({ width: 956, height: 440 });
  await page.goto('/?perf=1&webgl=1');
  const overlay = page.locator('#perf');
  await expect(overlay).toBeVisible();
  await expect(overlay).toContainText('fps');
  const box = await overlay.boundingBox();
  expect(box).not.toBeNull();
  expect(box!.x).toBeGreaterThanOrEqual(0);
  expect(box!.y).toBeGreaterThanOrEqual(0);
});
