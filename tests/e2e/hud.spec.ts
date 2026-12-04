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
  for (const hp of [420, 315, 105, 1]) {
    await page.evaluate((v) => window.__hudTest.setHp(v), hp);
    const [track, fill] = await Promise.all([
      page.locator('.hud-hero .hud-hp .hud-track').boundingBox(),
      page.locator('.hud-hero .hud-hp .hud-fill').boundingBox(),
    ]);
    expect(Math.abs(fill!.width - (track!.width * hp) / 420)).toBeLessThanOrEqual(1);
  }
  await page.evaluate(() => window.__hudTest.setHp(60));
  await expect(page.locator('.hud-hero .hud-hp .hud-num')).toHaveText('60 / 420');
  await expect(page.locator('.hud-hero .hud-name')).toHaveText('Dämonenjägerin');
  // health and Zorn (and the demon form's timer while it lasts); no target frame
  await expect(page.locator('.hud-hero .hud-bar:visible')).toHaveCount(2);
  await expect(page.locator('.hud-target')).toHaveCount(0);
});

test('the Zorn bar sits under the health, fills with her Zorn and lights the Zorngleve button at 40', async ({ page }) => {
  await open(page);
  const bar = page.locator('.hud-hero .hud-fury');
  const slot = page.locator('[data-ability="glaive"]');
  await expect(bar).toBeVisible();
  await expect(bar.locator('.hud-num')).toHaveText('Zorn 0');
  await expect(bar).not.toHaveAttribute('data-ready', /.*/);
  await expect(slot).toHaveAttribute('data-starved', '');
  await expect(slot).toHaveAttribute('aria-label', 'Zorngleve');
  const [hp, fury] = await Promise.all([page.locator('.hud-hero .hud-hp').boundingBox(), bar.boundingBox()]);
  expect(fury!.y).toBeGreaterThanOrEqual(hp!.y + hp!.height - 0.5);
  expect(Math.abs(fury!.width - hp!.width)).toBeLessThanOrEqual(1);
  for (const v of [39, 40, 75, 100]) {
    await page.evaluate((v) => window.__hudTest.setFury(v), v);
    await expect(bar.locator('.hud-num')).toHaveText(`Zorn ${v}`);
    // the fill eases to its width (0.12 s)
    await expect.poll(async () => {
      const [track, fill] = await Promise.all([bar.locator('.hud-track').boundingBox(), bar.locator('.hud-fill').boundingBox()]);
      return Math.abs(fill!.width - (track!.width * v) / 100);
    }).toBeLessThanOrEqual(1);
    if (v >= 40) {
      await expect(bar).toHaveAttribute('data-ready', '');
      await expect(slot).not.toHaveAttribute('data-starved', /.*/);
    } else {
      await expect(slot).toHaveAttribute('data-starved', '');
    }
  }
  // the mark of one throw's cost stands at 40 % of the track
  const [track, mark] = await Promise.all([bar.locator('.hud-track').boundingBox(), bar.locator('.hud-fury-mark').boundingBox()]);
  expect(Math.abs(mark!.x + mark!.width / 2 - (track!.x + track!.width * 0.4))).toBeLessThanOrEqual(1.5);
});

test('the dash button shows the Schattensprung charges left', async ({ page }) => {
  await open(page);
  const badge = page.locator('[data-ability="dash"] .hud-badge');
  await expect(badge).toHaveText('2');
  await page.evaluate(() => window.__hudTest.setDashCharges(1));
  await expect(badge).toHaveText('1');
  await expect(badge).not.toHaveAttribute('data-empty', /.*/);
  await page.evaluate(() => window.__hudTest.setDashCharges(0));
  await expect(badge).toHaveText('0');
  await expect(badge).toHaveAttribute('data-empty', '');
});

test('Dämonengestalt shows a draining timer bar under the health', async ({ page }) => {
  await open(page);
  await expect(page.locator('.hud-demon')).toBeHidden();
  await page.evaluate(() => window.__hudTest.setDemon(12));
  await expect(page.locator('.hud-demon')).toBeVisible();
  await expect(page.locator('.hud-hero')).toHaveAttribute('data-demon', '');
  await page.evaluate(() => window.__hudTest.advance(6));
  const [track, fill] = await Promise.all([page.locator('.hud-demon .hud-track').boundingBox(), page.locator('.hud-demon .hud-fill').boundingBox()]);
  expect(Math.abs(fill!.width - track!.width / 2)).toBeLessThanOrEqual(1);
  await page.evaluate(() => window.__hudTest.advance(6.1));
  await expect(page.locator('.hud-demon')).toBeHidden();
});

test('a hurt enemy gets a small health bar over it; it fades after the death', async ({ page }) => {
  await open(page);
  const { hero, enemy } = await page.evaluate(() => window.__hudTest.ids());
  await expect(page.locator('.hud-ebar:visible')).toHaveCount(0);
  await page.evaluate(() => window.__hudTest.setEnemy('crab', 45));
  await page.evaluate(([hero, enemy]) => window.__hudTest.emit([{ type: 'damage', source: hero, target: enemy, amount: 15, crit: false, kind: 'basic' }]), [hero, enemy]);
  await expect(page.locator('.hud-ebar:visible')).toHaveCount(1);
  const maxHp = await page.evaluate(() => window.__hudTest.enemyMaxHp());
  const [bar, fill] = await Promise.all([page.locator('.hud-ebar:visible').boundingBox(), page.locator('.hud-ebar:visible .hud-ebar-fill').boundingBox()]);
  expect(Math.abs(fill!.width - (bar!.width * 45) / maxHp)).toBeLessThanOrEqual(1);
  // centred over the enemy
  const ax = await page.evaluate(() => window.__hudTest.anchorX('enemy'));
  expect(Math.abs(bar!.x + bar!.width / 2 - ax)).toBeLessThanOrEqual(2);
  await page.evaluate((enemy) => {
    window.__hudTest.setEnemy('crab', 0);
    window.__hudTest.emit([{ type: 'death', entity: enemy }]);
  }, enemy);
  await expect(page.locator('.hud-ebar:visible')).toHaveCount(1);
  await page.evaluate(() => window.__hudTest.advance(0.5));
  await expect(page.locator('.hud-ebar:visible')).toHaveCount(0);
});

test('a hint appears once even when emitted on three ticks in a row, and goes after 1.2 s', async ({ page }) => {
  await open(page);
  const hint = { type: 'hint', text: 'Keine Tränke mehr' } as const;
  await page.evaluate((h) => {
    window.__hudTest.emit([h]);
    window.__hudTest.advance(1 / 30);
    window.__hudTest.emit([h]);
    window.__hudTest.advance(1 / 30);
    window.__hudTest.emit([h, h]);
  }, hint);
  await expect(page.locator('.hud-hint:visible', { hasText: 'Keine Tränke mehr' })).toHaveCount(1);
  await page.evaluate(() => window.__hudTest.advance(1.0));
  await expect(page.locator('.hud-hint:visible')).toHaveCount(1);
  await page.evaluate(() => window.__hudTest.advance(0.3));
  await expect(page.locator('.hud-hint:visible')).toHaveCount(0);
});

test('cooldown shows 5 one second after a 6 s cooldown started, with a sweep', async ({ page }) => {
  await open(page);
  const slot = page.locator('[data-ability="whirl"]');
  await page.evaluate(() => window.__hudTest.startCooldown('whirl', 6));
  await expect(slot.locator('.hud-cd-text')).toHaveText('6');
  await page.evaluate(() => window.__hudTest.advance(1));
  await expect(slot.locator('.hud-cd-text')).toHaveText('5');
  await expect(slot.locator('.hud-cd-text')).toBeVisible();
  await page.evaluate(() => window.__hudTest.advance(4.5));
  await expect(slot.locator('.hud-cd-text')).toBeHidden(); // 0.5 s left: no number
  await page.evaluate(() => window.__hudTest.advance(1));
  await expect(slot).not.toHaveAttribute('data-cooldown', /.*/);
  // every other button stays ready; the attack button has no cooldown at all
  for (const id of ['dash', 'glaive', 'demon', 'potion']) await expect(page.locator(`[data-ability="${id}"]`)).not.toHaveAttribute('data-cooldown', /.*/);
  await expect(page.locator('[data-ability="attack"] .hud-cd')).toHaveCount(0);
  // out of charges: the sweep shows the 3 s until the next one
  await page.evaluate(() => window.__hudTest.startCooldown('dash', 3));
  await page.evaluate(() => window.__hudTest.advance(0.75));
  const left = await page.locator('[data-ability="dash"] .hud-cd').evaluate((e) => getComputedStyle(e).getPropertyValue('--left').trim());
  expect(parseFloat(left)).toBeCloseTo(75, 0);
});

test('the potion button shows how many potions are left', async ({ page }) => {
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
        { type: 'damage', source: hero, target: enemy, amount: 30, crit: false, kind: 'basic' },
        { type: 'damage', source: hero, target: enemy, amount: 62, crit: true, kind: 'basic' },
        { type: 'damage', source: hero, target: enemy, amount: 5, crit: false, kind: 'aura' },
        { type: 'damage', source: enemy, target: hero, amount: 7, crit: false, kind: 'enemy' },
        { type: 'heal', target: hero, amount: 96 },
      ]),
    [hero, enemy],
  );
  await expect(page.locator('.hud-float:visible')).toHaveCount(5);
  await expect(page.locator('.hud-float.dealt:visible')).toHaveText('30');
  await expect(page.locator('.hud-float.crit:visible')).toHaveText('62!');
  await expect(page.locator('.hud-float.minor:visible')).toHaveText('5');
  await expect(page.locator('.hud-float.taken:visible')).toHaveText('7');
  await expect(page.locator('.hud-float.heal:visible')).toHaveText('+96');
  // a hit taken flashes the screen's edge red
  expect(Number(await page.locator('.hud-vignette').evaluate((e) => getComputedStyle(e).opacity))).toBeGreaterThan(0.5);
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
  const { hero, enemy } = await page.evaluate(() => window.__hudTest.ids());
  await page.evaluate(([hero, enemy]) => window.__hudTest.emit([{ type: 'damage', source: hero, target: enemy, amount: 15, crit: false, kind: 'basic' }]), [hero, enemy]);
  const hit = await page.evaluate(() => {
    const els = [document.querySelector('.hud-hero'), document.querySelector('.hud-ebar:not([hidden])')] as HTMLElement[];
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
        { type: 'damage', source: enemy, target: hero, amount: 7, crit: false, kind: 'enemy' },
        { type: 'damage', source: enemy, target: hero, amount: 9, crit: false, kind: 'enemy' },
        { type: 'damage', source: enemy, target: hero, amount: 6, crit: false, kind: 'enemy' },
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
  await page.evaluate(([hero, enemy]) => window.__hudTest.emit([{ type: 'damage', source: hero, target: enemy, amount: 30, crit: false, kind: 'basic' }]), [hero, enemy]);
  const [box, ax] = await Promise.all([page.locator('.hud-float:visible').boundingBox(), page.evaluate(() => window.__hudTest.anchorX('enemy'))]);
  expect(Math.abs(box!.x + box!.width / 2 - ax)).toBeLessThanOrEqual(2);
});
