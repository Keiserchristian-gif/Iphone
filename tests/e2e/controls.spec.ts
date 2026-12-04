import { expect, test, type Page } from '@playwright/test';

test.use({ hasTouch: true, viewport: { width: 956, height: 440 } });

import type { InputFrame } from '../../src/input/frame';

declare global {
  interface Window {
    __controls: { log: InputFrame[]; last: InputFrame; reset(): void };
  }
}

async function open(page: Page): Promise<void> {
  await page.goto('/?controls=test');
  await page.waitForFunction(() => window.__controls !== undefined);
  await page.evaluate(() => document.documentElement.style.setProperty('--safe-right', '47px'));
}

/** A synthetic touch pointer event on whatever element is at (x, y), or on `target`. */
async function touch(page: Page, type: string, id: number, x: number, y: number, target?: string): Promise<void> {
  await page.evaluate(
    ([type, id, x, y, target]) => {
      const el = (target ? document.querySelector(target) : document.elementFromPoint(x as number, y as number))!;
      el.dispatchEvent(
        new PointerEvent(type as string, {
          pointerId: id as number,
          pointerType: 'touch',
          isPrimary: false,
          clientX: x as number,
          clientY: y as number,
          bubbles: true,
          cancelable: true,
          composed: true,
        }),
      );
    },
    [type, id, x, y, target ?? ''] as const,
  );
}

const countPressed = (page: Page, id: string) =>
  page.evaluate((id) => window.__controls.log.filter((f) => (f.pressed as string[]).includes(id)).length, id);

test('joystick and camera swipe work at the same time (real multi-touch)', async ({ page }) => {
  await open(page);
  const cdp = await page.context().newCDPSession(page);
  await cdp.send('Input.dispatchTouchEvent', {
    type: 'touchStart',
    touchPoints: [
      { x: 120, y: 300, id: 1 },
      { x: 700, y: 200, id: 2 },
    ],
  });
  for (let i = 1; i <= 6; i++) {
    await cdp.send('Input.dispatchTouchEvent', {
      type: 'touchMove',
      touchPoints: [
        { x: 120, y: 300 - i * 12, id: 1 },
        { x: 700 + i * 20, y: 200, id: 2 },
      ],
    });
  }
  await page.waitForTimeout(100);
  const both = await page.evaluate(() =>
    window.__controls.log.some((f) => f.move.z > 0.5 && f.cameraYawDelta !== 0),
  );
  expect(both).toBe(true);
  const last = await page.evaluate(() => window.__controls.last);
  expect(last.move.z).toBeGreaterThan(0.5);
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] });
  await page.waitForTimeout(100);
  expect((await page.evaluate(() => window.__controls.last)).move).toEqual({ x: 0, z: 0 });
});

test('pointercancel releases the joystick', async ({ page }) => {
  await open(page);
  await touch(page, 'pointerdown', 11, 120, 300);
  await touch(page, 'pointermove', 11, 120, 240);
  await page.waitForFunction(() => window.__controls.last.move.z > 0.9);
  await touch(page, 'pointercancel', 11, 120, 240);
  await page.waitForFunction(() => window.__controls.last.move.z === 0 && window.__controls.last.move.x === 0);
});

test('tapping a slot reports its ability exactly once', async ({ page }) => {
  await open(page);
  const box = (await page.locator('[data-ability=shield_bash]').boundingBox())!;
  const x = box.x + box.width / 2;
  const y = box.y + box.height / 2;
  await touch(page, 'pointerdown', 21, x, y);
  await touch(page, 'pointerup', 21, x, y);
  await page.waitForTimeout(150);
  expect(await countPressed(page, 'shield_bash')).toBe(1);
  expect(await page.evaluate(() => window.__controls.log.every((f) => f.tap === null))).toBe(true);
});

test('a locked slot does nothing', async ({ page }) => {
  await open(page);
  const slot = page.locator('[data-ability=slot5]');
  await expect(slot).toHaveAttribute('data-locked', '');
  const box = (await slot.boundingBox())!;
  const x = box.x + box.width / 2;
  const y = box.y + box.height / 2;
  await touch(page, 'pointerdown', 31, x, y);
  await touch(page, 'pointerup', 31, x, y);
  await page.waitForTimeout(150);
  expect(await page.evaluate(() => window.__controls.log.length)).toBe(0);
});

test('a short tap on the right half is reported once; a long one is not', async ({ page }) => {
  await open(page);
  await touch(page, 'pointerdown', 41, 500, 100);
  await touch(page, 'pointerup', 41, 502, 101);
  await page.waitForTimeout(150);
  const taps = await page.evaluate(() => window.__controls.log.filter((f) => f.tap).map((f) => f.tap));
  expect(taps).toHaveLength(1);
  expect(taps[0]!.x).toBeCloseTo(502, 0);
  await page.evaluate(() => window.__controls.reset());
  await touch(page, 'pointerdown', 42, 500, 100);
  await page.waitForTimeout(400);
  await touch(page, 'pointerup', 42, 500, 100);
  await page.waitForTimeout(100);
  expect(await page.evaluate(() => window.__controls.log.filter((f) => f.tap).length)).toBe(0);
});

test('every button lies inside the safe area', async ({ page }) => {
  await open(page);
  const vp = page.viewportSize()!;
  const buttons = page.locator('#controls button');
  expect(await buttons.count()).toBe(8);
  for (const b of await buttons.all()) {
    const box = (await b.boundingBox())!;
    expect(box.x).toBeGreaterThanOrEqual(0);
    expect(box.y).toBeGreaterThanOrEqual(0);
    expect(box.x + box.width).toBeLessThanOrEqual(vp.width - 47);
    expect(box.y + box.height).toBeLessThanOrEqual(vp.height - 20);
  }
  const boxes = await Promise.all((await buttons.all()).map((b) => b.boundingBox()));
  for (let i = 0; i < boxes.length; i++)
    for (let j = i + 1; j < boxes.length; j++) {
      const a = boxes[i]!;
      const c = boxes[j]!;
      // the slots are discs: they must not overlap
      expect(Math.hypot(a.x - c.x, a.y - c.y)).toBeGreaterThanOrEqual(60);
    }
});

test('keyboard: WASD, number keys, space, R', async ({ page }) => {
  await open(page);
  await page.keyboard.down('w');
  await page.keyboard.press('1');
  await page.keyboard.press('Space');
  await page.keyboard.press('r');
  await page.waitForTimeout(100);
  expect(await page.evaluate(() => window.__controls.last.move.z)).toBe(1);
  await page.keyboard.up('w');
  for (const id of ['shield_bash', 'roll', 'potion']) expect(await countPressed(page, id)).toBe(1);
});
