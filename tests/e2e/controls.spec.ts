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
      { x: 500, y: 100, id: 2 },
    ],
  });
  for (let i = 1; i <= 12; i++) {
    await page.waitForTimeout(20); // let a frame read in between, so both are live in the same read
    await cdp.send('Input.dispatchTouchEvent', {
      type: 'touchMove',
      touchPoints: [
        { x: 120, y: 300 - Math.min(i * 12, 70), id: 1 },
        { x: 500 + i * 20, y: 100, id: 2 },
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

test('a short tap in the joystick zone is reported as a tap; a flick or a long touch there is not', async ({ page }) => {
  await open(page);
  await touch(page, 'pointerdown', 43, 150, 200);
  await touch(page, 'pointerup', 43, 154, 203);
  await page.waitForTimeout(150);
  const log = await page.evaluate(() => window.__controls.log);
  const taps = log.filter((f) => f.tap).map((f) => f.tap!);
  expect(taps).toHaveLength(1);
  expect(taps[0].x).toBeCloseTo(154, 0);
  expect(taps[0].y).toBeCloseTo(203, 0);
  await page.evaluate(() => window.__controls.reset());
  // a quick flick of the stick that comes back to its start is a drag, not a tap
  await touch(page, 'pointerdown', 44, 150, 200);
  await touch(page, 'pointermove', 44, 150, 160);
  await page.waitForTimeout(60);
  await touch(page, 'pointerup', 44, 151, 201);
  await page.waitForTimeout(100);
  const after = await page.evaluate(() => window.__controls.log);
  expect(after.some((f) => f.move.z > 0.5)).toBe(true);
  expect(after.filter((f) => f.tap).length).toBe(0);
  await page.evaluate(() => window.__controls.reset());
  await touch(page, 'pointerdown', 45, 150, 200);
  await page.waitForTimeout(400);
  await touch(page, 'pointerup', 45, 150, 200);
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
      // the slots are discs: at least 10 px between their rims
      const gap = Math.hypot(a.x + a.width / 2 - c.x - c.width / 2, a.y + a.height / 2 - c.y - c.height / 2) - (a.width + c.width) / 2;
      expect(gap).toBeGreaterThanOrEqual(10);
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

test('roll and potion are within reach of the corner; labels are at least 9.5 px and fit', async ({ page }) => {
  await open(page);
  const vp = page.viewportSize()!;
  for (const id of ['roll', 'potion']) {
    const box = (await page.locator(`[data-ability=${id}]`).boundingBox())!;
    const d = Math.hypot(vp.width - 47 - (box.x + box.width / 2), vp.height - (box.y + box.height / 2));
    expect(d).toBeLessThanOrEqual(215);
  }
  const names = await page.$$eval('#controls .slot .name', (els) =>
    els.map((e) => ({ size: parseFloat(getComputedStyle(e).fontSize), fits: e.scrollWidth <= e.clientWidth + 1, h: e.getBoundingClientRect().height })),
  );
  expect(names).toHaveLength(6);
  for (const n of names) {
    expect(n.size).toBeGreaterThanOrEqual(9.5);
    expect(n.fits).toBe(true);
  }
});

test('blur releases a held joystick', async ({ page }) => {
  await open(page);
  await touch(page, 'pointerdown', 51, 120, 300);
  await touch(page, 'pointermove', 51, 120, 240);
  await page.waitForFunction(() => window.__controls.last.move.z > 0.9);
  await page.evaluate(() => window.dispatchEvent(new Event('blur')));
  await page.waitForFunction(() => window.__controls.last.move.z === 0 && window.__controls.last.move.x === 0);
});

test('the page going hidden releases a held joystick', async ({ page }) => {
  await open(page);
  await touch(page, 'pointerdown', 52, 120, 300);
  await touch(page, 'pointermove', 52, 120, 240);
  await page.waitForFunction(() => window.__controls.last.move.z > 0.9);
  await page.evaluate(() => {
    Object.defineProperty(document, 'visibilityState', { get: () => 'hidden', configurable: true });
    document.dispatchEvent(new Event('visibilitychange'));
  });
  await page.waitForFunction(() => window.__controls.last.move.z === 0 && window.__controls.last.move.x === 0);
});

test('lostpointercapture releases the joystick', async ({ page }) => {
  await open(page);
  await touch(page, 'pointerdown', 61, 120, 300);
  await touch(page, 'pointermove', 61, 120, 240);
  await page.waitForFunction(() => window.__controls.last.move.z > 0.9);
  await touch(page, 'lostpointercapture', 61, 120, 240);
  await page.waitForFunction(() => window.__controls.last.move.z === 0 && window.__controls.last.move.x === 0);
});

test('a real touch on a slot does not disturb a held joystick finger and presses once', async ({ page }) => {
  await open(page);
  const box = (await page.locator('[data-ability=shield_bash]').boundingBox())!;
  const sx = box.x + box.width / 2;
  const sy = box.y + box.height / 2;
  const cdp = await page.context().newCDPSession(page);
  const stickAt = (dy: number) => ({ x: 120, y: 300 - dy, id: 1 });
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [stickAt(0)] });
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchMove', touchPoints: [stickAt(60)] });
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [stickAt(60), { x: sx, y: sy, id: 2 }] });
  await page.waitForTimeout(100);
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchMove', touchPoints: [stickAt(70), { x: sx, y: sy, id: 2 }] });
  await page.waitForTimeout(150);
  expect(await countPressed(page, 'shield_bash')).toBe(1);
  expect((await page.evaluate(() => window.__controls.last)).move.z).toBeGreaterThan(0.9);
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] });
  await page.waitForFunction(() => window.__controls.last.move.z === 0);
  expect(await countPressed(page, 'shield_bash')).toBe(1);
});
