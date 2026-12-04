// Renders the four look-dev approval shots to docs/lookdev/shot_N.png (1912x880).
// Usage: npm run screenshots   (needs a fresh `npm run build`)
import { spawn } from 'node:child_process';
import { mkdirSync } from 'node:fs';
import { chromium } from '@playwright/test';

const PORT = 4173;
const OUT = new URL('../docs/lookdev/', import.meta.url).pathname;
mkdirSync(OUT, { recursive: true });

const server = spawn('node_modules/.bin/vite', ['preview', '--port', String(PORT), '--strictPort'], {
  stdio: ['ignore', 'pipe', 'inherit'],
});
const stop = () => server.kill('SIGTERM');
process.on('exit', stop);

try {
  await new Promise((resolve, reject) => {
    server.on('exit', (code) => reject(new Error(`vite preview exited early (${code})`)));
    server.stdout.on('data', (chunk) => /localhost:\d+/.test(String(chunk)) && resolve());
  });

  const browser = await chromium.launch();
  const context = await browser.newContext({ viewport: { width: 956, height: 440 }, deviceScaleFactor: 2 });
  for (let shot = 1; shot <= 4; shot++) {
    const page = await context.newPage();
    await page.goto(`http://localhost:${PORT}/?webgl=1&shot=${shot}`);
    await page.waitForFunction(() => window.__bench?.ready === true, null, { timeout: 120_000 });
    const bench = await page.evaluate(() => window.__bench);
    await page.screenshot({ path: `${OUT}shot_${shot}.png` });
    console.log(`shot_${shot}.png`, JSON.stringify(bench));
    await page.close();
  }
  await browser.close();
} finally {
  stop();
}
process.exit(0);
