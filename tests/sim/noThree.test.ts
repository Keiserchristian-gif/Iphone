import { describe, expect, it } from 'vitest';
import { readdirSync, readFileSync, statSync } from 'node:fs';
import { join } from 'node:path';

function files(dir: string): string[] {
  return readdirSync(dir).flatMap((n) => {
    const p = join(dir, n);
    return statSync(p).isDirectory() ? files(p) : [p];
  });
}

describe('sim purity', () => {
  it('no three import under src/sim or src/data', () => {
    const bad = [...files('src/sim'), ...files('src/data')]
      .filter((f) => /\.(ts|js|mjs)$/.test(f))
      .filter((f) => /from ['"]three/.test(readFileSync(f, 'utf8')));
    expect(bad).toEqual([]);
  });
});
