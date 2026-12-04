import { expect, test, type Page } from '@playwright/test';

// The scene renders on the software rasteriser here: loading and the first frames take a while.
test.setTimeout(120_000);

interface Bench {
  drawCalls: number;
  triangles: number;
  backend: string | null;
  ready: boolean;
}

/** Mean luma of a screenshot, 0 (black) .. 1 (white), from its sRGB pixel values. */
async function meanBrightness(page: Page): Promise<number> {
  const png = (await page.screenshot()).toString('base64');
  return page.evaluate(async (data) => {
    const image = new Image();
    image.src = `data:image/png;base64,${data}`;
    await image.decode();
    const canvas = document.createElement('canvas');
    canvas.width = image.width;
    canvas.height = image.height;
    const context = canvas.getContext('2d')!;
    context.drawImage(image, 0, 0);
    const { data: px } = context.getImageData(0, 0, canvas.width, canvas.height);
    let sum = 0;
    for (let i = 0; i < px.length; i += 4) sum += 0.2126 * px[i] + 0.7152 * px[i + 1] + 0.0722 * px[i + 2];
    return sum / (px.length / 4) / 255;
  }, png);
}

test('look-dev scene renders within the budget, neither black nor washed out', async ({ page }) => {
  await page.setViewportSize({ width: 956, height: 440 });
  await page.goto('/?webgl=1&shot=1');
  await page.waitForFunction(() => window.__bench?.ready === true, null, { timeout: 90_000 });
  await expect(page.locator('#loading')).toHaveCount(0);

  const bench = (await page.evaluate(() => window.__bench)) as Bench;
  expect(bench.backend).toBe('webgl2');
  expect(bench.drawCalls).toBeGreaterThan(0);
  expect(bench.drawCalls).toBeLessThanOrEqual(150);
  expect(bench.triangles).toBeGreaterThan(0);
  expect(bench.triangles).toBeLessThanOrEqual(300000);

  const brightness = await meanBrightness(page);
  expect(brightness).toBeGreaterThan(0.04);
  expect(brightness).toBeLessThan(0.45);
});

test('?bench=1 runs the look-dev scene in normal play', async ({ page }) => {
  await page.setViewportSize({ width: 956, height: 440 });
  await page.goto('/?webgl=1&bench=1');
  await page.waitForFunction(() => window.__bench?.ready === true, null, { timeout: 90_000 });
  const bench = (await page.evaluate(() => window.__bench)) as Bench;
  expect(bench.drawCalls).toBeGreaterThan(0);
  expect(bench.drawCalls).toBeLessThanOrEqual(150);
});

test('a missing model file shows the load error instead of the scene', async ({ page }) => {
  await page.setViewportSize({ width: 956, height: 440 });
  await page.goto('/?webgl=1&asset=missing');
  await expect(page.locator('#loading')).toHaveText(/Grafik konnte nicht geladen werden: missing\.glb/, {
    timeout: 60_000,
  });
  // The other files are still arriving; their progress must not replace the message.
  await page.waitForTimeout(1500);
  await expect(page.locator('#loading')).toHaveText(/Grafik konnte nicht geladen werden: missing\.glb/);
  expect(await page.evaluate(() => window.__bench.ready)).toBe(false);
});

test('a start-up failure other than a missing file shows a general message', async ({ page }) => {
  await page.setViewportSize({ width: 956, height: 440 });
  // A valid model that is not a grotto: the scene cannot be built from it.
  await page.goto('/?webgl=1&asset=enemy_crab');
  await expect(page.locator('#loading')).toHaveText(/Das Spiel konnte nicht gestartet werden\. \(\w*Error\)/, {
    timeout: 60_000,
  });
  expect(await page.evaluate(() => window.__bench.ready)).toBe(false);
});

test('nothing is rendered behind the portrait overlay, and the scene resumes in landscape', async ({ page }) => {
  await page.setViewportSize({ width: 440, height: 956 });
  await page.goto('/?webgl=1');
  await expect(page.locator('#rotate')).toBeVisible();
  await expect(page.locator('#loading')).toHaveText(/100 %/, { timeout: 60_000 });
  await page.waitForTimeout(1500);
  expect(await page.evaluate(() => window.__bench)).toMatchObject({ ready: false, drawCalls: 0 });

  await page.setViewportSize({ width: 956, height: 440 });
  await page.waitForFunction(() => window.__bench?.ready === true, null, { timeout: 90_000 });
  expect(await page.evaluate(() => window.__bench.drawCalls)).toBeGreaterThan(0);
});

test('a lost graphics context stops the game with a message instead of a blank screen', async ({ page }) => {
  await page.setViewportSize({ width: 956, height: 440 });
  await page.goto('/?webgl=1');
  await page.waitForFunction(() => window.__bench.ready === true, null, { timeout: 60_000 });
  await page.evaluate(() => {
    const canvas = document.getElementById('game') as HTMLCanvasElement;
    canvas.getContext('webgl2')!.getExtension('WEBGL_lose_context')!.loseContext();
  });
  await expect(page.locator('#fatal')).toHaveText('Grafik verloren – bitte Seite neu laden.');
  expect(await page.evaluate(() => window.__bench.error)).toBe('Grafik verloren – bitte Seite neu laden.');
});

test('?scale=1 keeps the full render size; the overlay shows worst frame and size', async ({ page }) => {
  await page.setViewportSize({ width: 956, height: 440 });
  await page.goto('/?webgl=1&perf=1&scale=1');
  await page.waitForFunction(() => window.__bench.ready === true, null, { timeout: 60_000 });
  await expect(page.locator('#perf')).toHaveText(/worst \d+[\s\S]*x1\.00 {2}956x440/);
  // No scaler was created, so nothing judges the frames.
  expect(await page.evaluate(() => [window.__bench.scale, window.__bench.refreshMs])).toEqual([1, 0]);
});
