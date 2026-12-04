import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { mountPerfOverlay } from '../../src/perf/perfOverlay';

const sample = { fps: 60, ms: 16.6, drawCalls: 12, triangles: 3400, backend: 'webgl2', scale: 0.85 };

describe('mountPerfOverlay', () => {
  let now = 0;
  let el: { id: string; style: Record<string, string>; textContent: string; setAttribute: () => void };
  let appended: unknown[];

  beforeEach(() => {
    now = 1000;
    appended = [];
    el = { id: '', style: {}, textContent: '', setAttribute: () => {} };
    vi.stubGlobal('document', { createElement: () => el });
    vi.spyOn(performance, 'now').mockImplementation(() => now);
  });
  afterEach(() => {
    vi.unstubAllGlobals();
    vi.restoreAllMocks();
  });

  const mount = () => mountPerfOverlay({ appendChild: (c: unknown) => appended.push(c) } as unknown as HTMLElement);

  it('mounts a safe-area positioned element with a placeholder', () => {
    mount();
    expect(appended).toEqual([el]);
    expect(el.style.top).toBe('calc(env(safe-area-inset-top) + 8px)');
    expect(el.style.left).toBe('calc(env(safe-area-inset-left) + 8px)');
    expect(el.textContent).toBe('-- fps');
  });

  it('renders the sample on first update', () => {
    mount().update(sample);
    expect(el.textContent).toMatch(/60 fps/);
    expect(el.textContent).toContain('12 calls');
    expect(el.textContent).toContain('x0.85');
  });

  it('updates the text at most 4 times per second', () => {
    const o = mount();
    let writes = 0;
    let text = el.textContent;
    Object.defineProperty(el, 'textContent', {
      get: () => text,
      set: (v: string) => { text = v; writes++; },
    });
    // 60 fps calls for 2 seconds
    for (let t = 0; t < 2000; t += 16) {
      now = 1000 + t;
      o.update({ ...sample, fps: 50 + (t % 7) });
    }
    expect(writes).toBeGreaterThanOrEqual(7);
    expect(writes).toBeLessThanOrEqual(8);
  });

  it('skips an update inside the interval and applies the next after it', () => {
    const o = mount();
    o.update(sample);
    now += 100;
    o.update({ ...sample, fps: 30 });
    expect(el.textContent).toMatch(/^60 fps/);
    now += 200;
    o.update({ ...sample, fps: 30 });
    expect(el.textContent).toMatch(/^30 fps/);
  });
});
