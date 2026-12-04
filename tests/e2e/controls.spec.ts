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

test('joystick and a held attack on the right half work at the same time (real multi-touch)', async ({ page }) => {
  await open(page);
  const cdp = await page.context().newCDPSession(page);
  await cdp.send('Input.dispatchTouchEvent', {
    type: 'touchStart',
    touchPoints: [
      { x: 120, y: 300, id: 1 },
      { x: 600, y: 100, id: 2 },
    ],
  });
  for (let i = 1; i <= 8; i++) {
    await page.waitForTimeout(20); // let a frame read in between, so both are live in the same read
    await cdp.send('Input.dispatchTouchEvent', {
      type: 'touchMove',
      touchPoints: [
        { x: 120, y: 300 - Math.min(i * 12, 70), id: 1 },
        { x: 600, y: 100, id: 2 },
      ],
    });
  }
  await page.waitForTimeout(100);
  expect(await page.evaluate(() => window.__controls.log.some((f) => f.move.z > 0.5 && f.attack))).toBe(true);
  const last = await page.evaluate(() => window.__controls.last);
  expect(last.move.z).toBeGreaterThan(0.5);
  expect(last.attack).toBe(true);
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] });
  await page.waitForTimeout(100);
  const after = await page.evaluate(() => window.__controls.last);
  expect(after.move).toEqual({ x: 0, z: 0 });
  expect(after.attack).toBe(false);
});

test('pointercancel releases the joystick', async ({ page }) => {
  await open(page);
  await touch(page, 'pointerdown', 11, 120, 300);
  await touch(page, 'pointermove', 11, 120, 240);
  await page.waitForFunction(() => window.__controls.last.move.z > 0.9);
  await touch(page, 'pointercancel', 11, 120, 240);
  await page.waitForFunction(() => window.__controls.last.move.z === 0 && window.__controls.last.move.x === 0);
});

test('the joystick reaches full deflection at 52 px and ignores the dead zone', async ({ page }) => {
  await open(page);
  await touch(page, 'pointerdown', 12, 150, 300);
  await touch(page, 'pointermove', 12, 150, 294); // 6 px: inside the dead zone (0.14 x 52 px)
  await page.waitForTimeout(80);
  expect(await page.evaluate(() => window.__controls.last.move)).toEqual({ x: 0, z: 0 });
  await touch(page, 'pointermove', 12, 202, 300);
  await page.waitForFunction(() => window.__controls.last.move.x > 0.99);
  await touch(page, 'pointerup', 12, 202, 300);
});

test('tapping an ability button reports it exactly once', async ({ page }) => {
  await open(page);
  const box = (await page.locator('[data-ability=dash]').boundingBox())!;
  const x = box.x + box.width / 2;
  const y = box.y + box.height / 2;
  await touch(page, 'pointerdown', 21, x, y);
  await touch(page, 'pointerup', 21, x, y);
  await page.waitForTimeout(150);
  expect(await countPressed(page, 'dash')).toBe(1);
  expect(await page.evaluate(() => window.__controls.log.every((f) => !f.attack))).toBe(true);
});

test('the attack button holds the attack while pressed; even a tap shorter than a frame swings once', async ({ page }) => {
  await open(page);
  const btn = page.locator('[data-ability=attack]');
  const box = (await btn.boundingBox())!;
  const x = box.x + box.width / 2;
  const y = box.y + box.height / 2;
  await touch(page, 'pointerdown', 31, x, y);
  await page.waitForTimeout(200);
  await expect(btn).toHaveAttribute('data-down', '');
  expect(await page.evaluate(() => window.__controls.last.attack)).toBe(true);
  expect(await page.evaluate(() => window.__controls.log.filter((f) => f.attack).length)).toBeGreaterThan(3);
  await touch(page, 'pointerup', 31, x, y);
  await page.waitForTimeout(100);
  expect(await page.evaluate(() => window.__controls.last.attack)).toBe(false);
  await expect(btn).not.toHaveAttribute('data-down', '');
  await page.evaluate(() => window.__controls.reset());
  // down and up between two reads
  await page.evaluate(([x, y]) => {
    const el = document.elementFromPoint(x, y)!;
    for (const type of ['pointerdown', 'pointerup'])
      el.dispatchEvent(new PointerEvent(type, { pointerId: 32, pointerType: 'touch', clientX: x, clientY: y, bubbles: true, cancelable: true }));
  }, [x, y] as const);
  await page.waitForTimeout(100);
  expect(await page.evaluate(() => window.__controls.log.filter((f) => f.attack).length)).toBe(1);
});

test('a finger on the empty right half holds the attack; on the left half it is the joystick', async ({ page }) => {
  await open(page);
  await touch(page, 'pointerdown', 41, 640, 90);
  await page.waitForTimeout(120);
  expect(await page.evaluate(() => window.__controls.last.attack)).toBe(true);
  await touch(page, 'pointerup', 41, 640, 90);
  await page.waitForTimeout(80);
  expect(await page.evaluate(() => window.__controls.last.attack)).toBe(false);
  await page.evaluate(() => window.__controls.reset());
  await touch(page, 'pointerdown', 42, 300, 200);
  await touch(page, 'pointerup', 42, 300, 200);
  await page.waitForTimeout(100);
  expect(await page.evaluate(() => window.__controls.log.some((f) => f.attack))).toBe(false);
});

test('six round icon buttons inside the safe area: attack 92 px, skills 54 px, potion 50 px, apart', async ({ page }) => {
  await open(page);
  const vp = page.viewportSize()!;
  const buttons = page.locator('#controls button');
  expect(await buttons.count()).toBe(6);
  for (const b of await buttons.all()) {
    const box = (await b.boundingBox())!;
    expect(box.x).toBeGreaterThanOrEqual(0);
    expect(box.y).toBeGreaterThanOrEqual(0);
    expect(box.x + box.width).toBeLessThanOrEqual(vp.width - 47);
    expect(box.y + box.height).toBeLessThanOrEqual(vp.height - 10);
    expect((await b.textContent())!.trim()).toBe(''); // icons only
    expect(await b.getAttribute('aria-label')).toBeTruthy();
    expect(await b.locator('svg').count()).toBe(1);
  }
  const size = async (id: string) => (await page.locator(`[data-ability=${id}]`).boundingBox())!.width;
  expect(await size('attack')).toBeCloseTo(92, 0);
  for (const id of ['dash', 'whirl', 'glaive', 'demon']) expect(await size(id)).toBeCloseTo(54, 0);
  expect(await size('potion')).toBeCloseTo(50, 0);
  const boxes = await Promise.all((await buttons.all()).map((b) => b.boundingBox()));
  for (let i = 0; i < boxes.length; i++)
    for (let j = i + 1; j < boxes.length; j++) {
      const a = boxes[i]!;
      const c = boxes[j]!;
      // the buttons are discs: at least 4 px between their rims
      const gap = Math.hypot(a.x + a.width / 2 - c.x - c.width / 2, a.y + a.height / 2 - c.y - c.height / 2) - (a.width + c.width) / 2;
      expect(gap).toBeGreaterThanOrEqual(4);
    }
});

test('keyboard: WASD, Space held attack, Shift dash, 1-3 skills, Q potion', async ({ page }) => {
  await open(page);
  await page.keyboard.down('w');
  await page.keyboard.down('Space');
  await page.waitForTimeout(100);
  expect(await page.evaluate(() => window.__controls.last.move.z)).toBe(1);
  expect(await page.evaluate(() => window.__controls.last.attack)).toBe(true);
  await page.keyboard.up('Space');
  await page.keyboard.up('w');
  for (const key of ['Shift', '1', '2', '3', 'q']) await page.keyboard.press(key);
  await page.waitForTimeout(100);
  expect(await page.evaluate(() => window.__controls.last.attack)).toBe(false);
  for (const id of ['dash', 'whirl', 'glaive', 'demon', 'potion']) expect(await countPressed(page, id)).toBe(1);
});

test('Schattensprung and the potion are within reach of the thumb in the corner', async ({ page }) => {
  await open(page);
  const vp = page.viewportSize()!;
  for (const id of ['dash', 'potion', 'whirl', 'glaive', 'demon']) {
    const box = (await page.locator(`[data-ability=${id}]`).boundingBox())!;
    const d = Math.hypot(vp.width - 47 - (box.x + box.width / 2), vp.height - (box.y + box.height / 2));
    expect(d).toBeLessThanOrEqual(240);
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

test('a real touch on a button does not disturb a held joystick finger and presses once', async ({ page }) => {
  await open(page);
  const box = (await page.locator('[data-ability=whirl]').boundingBox())!;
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
  expect(await countPressed(page, 'whirl')).toBe(1);
  expect((await page.evaluate(() => window.__controls.last)).move.z).toBeGreaterThan(0.9);
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] });
  await page.waitForFunction(() => window.__controls.last.move.z === 0);
  expect(await countPressed(page, 'whirl')).toBe(1);
});
