// Renders the four look-dev approval shots to docs/lookdev/shot_N.png (1912x880) and records
// what rendered them (backend, draw calls, triangles) in docs/lookdev/bench.json.
// Usage: npm run screenshots   (needs a fresh `npm run build`)
import { spawn } from 'node:child_process';
import { mkdirSync, writeFileSync } from 'node:fs';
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
  const record = {};
  for (let shot = 1; shot <= 4; shot++) {
    const page = await context.newPage();
    await page.goto(`http://localhost:${PORT}/?webgl=1&shot=${shot}`);
    await page.waitForFunction(() => window.__bench?.ready === true, null, { timeout: 120_000 });
    const bench = await page.evaluate(() => window.__bench);
    // The shots are only comparable when all come from the backend that was asked for.
    if (bench.backend !== 'webgl2') throw new Error(`shot ${shot}: expected backend webgl2, got ${bench.backend}`);
    if (bench.error) throw new Error(`shot ${shot}: ${bench.error}`);
    record[`shot_${shot}`] = { backend: bench.backend, drawCalls: bench.drawCalls, triangles: bench.triangles };
    await page.screenshot({ path: `${OUT}shot_${shot}.png` });
    console.log(`shot_${shot}.png`, JSON.stringify(bench));
    await page.close();
  }
  writeFileSync(`${OUT}bench.json`, `${JSON.stringify(record, null, 2)}\n`);
  await browser.close();
} finally {
  stop();
}
process.exit(0);
