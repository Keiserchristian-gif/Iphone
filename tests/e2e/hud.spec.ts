import { expect, test, type Page } from '@playwright/test';
import type { HudTestHooks } from '../../src/ui/testPage';

test.use({ hasTouch: true, viewport: { width: 956, height: 440 } });

declare global {
  interface Window {
    __hudTest: HudTestHooks;
  }
}

async function open(page: Page): Promise<void> {
  await page.goto('/?hud=test');
  await page.waitForFunction(() => window.__hudTest !== undefined);
}

test('health bar width matches hp / maxHp', async ({ page }) => {
  await open(page);
  for (const hp of [240, 180, 60, 1]) {
    await page.evaluate((v) => window.__hudTest.setHp(v), hp);
    const [track, fill] = await Promise.all([
      page.locator('.hud-hero .hud-hp .hud-track').boundingBox(),
      page.locator('.hud-hero .hud-hp .hud-fill').boundingBox(),
    ]);
    expect(Math.abs(fill!.width - (track!.width * hp) / 240)).toBeLessThanOrEqual(1);
  }
  await page.evaluate(() => window.__hudTest.setHp(60));
  await expect(page.locator('.hud-hero .hud-hp .hud-num')).toHaveText('60 / 240');
  await page.evaluate(() => window.__hudTest.setRage(37.9));
  await expect(page.locator('.hud-hero .hud-rage .hud-num')).toHaveText('37');
});

test('target frame is hidden without a target and shows name and health', async ({ page }) => {
  await open(page);
  await expect(page.locator('.hud-target')).toBeHidden();
  await page.evaluate(() => window.__hudTest.setTarget('crab', 15));
  await expect(page.locator('.hud-target')).toBeVisible();
  await expect(page.locator('.hud-target .hud-name')).toHaveText('Krabbenwesen');
  const [track, fill] = await Promise.all([
    page.locator('.hud-target .hud-track').boundingBox(),
    page.locator('.hud-target .hud-fill').boundingBox(),
  ]);
  const maxHp = await page.evaluate(() => window.__hudTest.targetMaxHp());
  expect(Math.abs(fill!.width - (track!.width * 15) / maxHp)).toBeLessThanOrEqual(1);
  await page.evaluate(() => window.__hudTest.setTarget('thug'));
  await expect(page.locator('.hud-target .hud-name')).toHaveText('Schmuggler-Schläger');
  await page.evaluate(() => window.__hudTest.setTarget(null));
  await expect(page.locator('.hud-target')).toBeHidden();
});

test('a hint appears once even when emitted on three ticks in a row, and goes after 1.2 s', async ({ page }) => {
  await open(page);
  const hint = { type: 'hint', text: 'Nicht genug Wut' } as const;
  await page.evaluate((h) => {
    window.__hudTest.emit([h]);
    window.__hudTest.advance(1 / 30);
    window.__hudTest.emit([h]);
    window.__hudTest.advance(1 / 30);
    window.__hudTest.emit([h, h]);
  }, hint);
  await expect(page.locator('.hud-hint:visible', { hasText: 'Nicht genug Wut' })).toHaveCount(1);
  await page.evaluate(() => window.__hudTest.advance(1.0));
  await expect(page.locator('.hud-hint:visible')).toHaveCount(1);
  await page.evaluate(() => window.__hudTest.advance(0.3));
  await expect(page.locator('.hud-hint:visible')).toHaveCount(0);
});

test('cooldown shows 5 one second after a 6 s cooldown started; GCD greys and low Wut dims', async ({ page }) => {
  await open(page);
  const slot = page.locator('[data-ability="shield_bash"]');
  await page.evaluate(() => window.__hudTest.startCooldown('shield_bash', 6));
  await expect(slot.locator('.hud-cd-text')).toHaveText('6');
  await page.evaluate(() => window.__hudTest.advance(1));
  await expect(slot.locator('.hud-cd-text')).toHaveText('5');
  await expect(slot.locator('.hud-cd-text')).toBeVisible();
  await page.evaluate(() => window.__hudTest.advance(4.5));
  await expect(slot.locator('.hud-cd-text')).toBeHidden(); // 0.5 s left: no number
  await page.evaluate(() => window.__hudTest.advance(1));
  await expect(slot).not.toHaveAttribute('data-cooldown', /.*/);

  await page.evaluate(() => window.__hudTest.startGcd(1));
  await expect(page.locator('[data-ability="thunder_clap"]')).toHaveAttribute('data-gcd', '');
  await expect(page.locator('[data-ability="roll"]')).not.toHaveAttribute('data-gcd', '');
  await page.evaluate(() => window.__hudTest.advance(1.1));
  await expect(page.locator('[data-ability="thunder_clap"]')).not.toHaveAttribute('data-gcd', '');

  await page.evaluate(() => window.__hudTest.setRage(16));
  await expect(page.locator('[data-ability="shield_bash"]')).not.toHaveAttribute('data-norage', '');
  await expect(page.locator('[data-ability="thunder_clap"]')).toHaveAttribute('data-norage', '');
  await expect(page.locator('[data-ability="potion"]')).not.toHaveAttribute('data-norage', '');
});

test('the potion slot shows how many potions are left', async ({ page }) => {
  await open(page);
  const badge = page.locator('[data-ability="potion"] .hud-badge');
  await expect(badge).toHaveText('3');
  await expect(badge).not.toHaveAttribute('data-empty', '');
  // inside the viewport, on the slot's upper right
  const [b, slot] = await Promise.all([badge.boundingBox(), page.locator('[data-ability="potion"]').boundingBox()]);
  expect(b!.x + b!.width).toBeGreaterThan(slot!.x + slot!.width / 2);
  expect(b!.y).toBeLessThan(slot!.y + slot!.height / 2);
  expect(b!.y).toBeGreaterThanOrEqual(0);
  await page.evaluate(() => window.__hudTest.setPotions(1));
  await expect(badge).toHaveText('1');
  await page.evaluate(() => window.__hudTest.setPotions(0));
  await expect(badge).toHaveText('0');
  await expect(badge).toHaveAttribute('data-empty', '');
});

test('floating numbers, death overlay and cleared banner', async ({ page }) => {
  await open(page);
  const { hero, enemy } = await page.evaluate(() => window.__hudTest.ids());
  await page.evaluate(
    ([hero, enemy]) =>
      window.__hudTest.emit([
        { type: 'damage', source: hero, target: enemy, amount: 30, blocked: false, crit: false },
        { type: 'damage', source: enemy, target: hero, amount: 7, blocked: true, crit: false },
        { type: 'heal', target: hero, amount: 96 },
      ]),
    [hero, enemy],
  );
  await expect(page.locator('.hud-float:visible')).toHaveCount(3);
  await expect(page.locator('.hud-float.dealt:visible')).toHaveText('30');
  await expect(page.locator('.hud-float.taken:visible')).toHaveText('7 Geblockt');
  await expect(page.locator('.hud-float.heal:visible')).toHaveText('96');
  await page.evaluate(() => window.__hudTest.advance(1));
  await expect(page.locator('.hud-float:visible')).toHaveCount(0);

  await expect(page.locator('.hud-death')).toBeHidden();
  await page.evaluate(() => window.__hudTest.killHero());
  await expect(page.locator('.hud-death')).toBeVisible();
  await expect(page.locator('.hud-death')).toContainText('Du bist gefallen');
  await expect(page.locator('.hud-death .hud-count')).toHaveText('3');
  await page.evaluate(() => window.__hudTest.advance(1.2));
  await expect(page.locator('.hud-death .hud-count')).toHaveText('2');
  await page.evaluate(() => window.__hudTest.respawnHero());
  await expect(page.locator('.hud-death')).toBeHidden();

  await expect(page.locator('.hud-cleared')).toBeHidden();
  await page.evaluate(() => window.__hudTest.emit([{ type: 'cleared' }]));
  await expect(page.locator('.hud-cleared')).toContainText('Der Strand ist gesäubert');
  await page.getByRole('button', { name: 'Erneut spielen' }).click();
  expect(await page.evaluate(() => window.__hudTest.restarts())).toBe(1);
  await expect(page.locator('.hud-cleared')).toBeHidden();
});

test('the HUD does not take touches meant for the game', async ({ page }) => {
  await open(page);
  await page.evaluate(() => window.__hudTest.setTarget('crab', 10));
  const hit = await page.evaluate(() => {
    const els = [document.querySelector('.hud-hero'), document.querySelector('.hud-target')] as HTMLElement[];
    return els.map((el) => {
      const r = el.getBoundingClientRect();
      const top = document.elementFromPoint(r.left + r.width / 2, r.top + r.height / 2);
      return !!top && !top.closest('.hud');
    });
  });
  expect(hit).toEqual([true, true]);
});

test('floating numbers on one entity do not overlap; a lone one is centred on its anchor', async ({ page }) => {
  await open(page);
  const { hero, enemy } = await page.evaluate(() => window.__hudTest.ids());
  await page.evaluate(
    ([hero, enemy]) =>
      window.__hudTest.emit([
        { type: 'damage', source: enemy, target: hero, amount: 7, blocked: true, crit: false },
        { type: 'damage', source: enemy, target: hero, amount: 9, blocked: false, crit: false },
        { type: 'damage', source: enemy, target: hero, amount: 6, blocked: true, crit: false },
        { type: 'heal', target: hero, amount: 96 },
      ]),
    [hero, enemy],
  );
  const boxes = await page.locator('.hud-float:visible').evaluateAll((els) =>
    els.map((e) => {
      const r = e.getBoundingClientRect();
      return { l: r.left, r: r.right, t: r.top, b: r.bottom };
    }),
  );
  expect(boxes.length).toBe(4);
  for (let i = 0; i < boxes.length; i++)
    for (let j = i + 1; j < boxes.length; j++) {
      const a = boxes[i], b = boxes[j];
      const apart = a.r <= b.l || b.r <= a.l || a.b <= b.t || b.b <= a.t;
      expect(apart, `numbers ${i} and ${j} overlap`).toBe(true);
    }

  await page.evaluate(() => window.__hudTest.advance(1));
  await page.evaluate(([hero, enemy]) => window.__hudTest.emit([{ type: 'damage', source: hero, target: enemy, amount: 30, blocked: false, crit: false }]), [hero, enemy]);
  const [box, ax] = await Promise.all([page.locator('.hud-float:visible').boundingBox(), page.evaluate(() => window.__hudTest.anchorX('enemy'))]);
  expect(Math.abs(box!.x + box!.width / 2 - ax)).toBeLessThanOrEqual(2);
});
