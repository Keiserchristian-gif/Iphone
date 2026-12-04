import { afterEach, describe, expect, it, vi } from 'vitest';

const built: FakeRenderer[] = [];

class FakeRenderer {
  disposed = false;
  backend: { isWebGPUBackend: boolean };
  constructor(readonly params: { canvas: unknown; forceWebGL: boolean }) {
    this.backend = { isWebGPUBackend: !params.forceWebGL };
    built.push(this);
  }
  async init(): Promise<void> {
    if (!this.params.forceWebGL) throw new Error('no adapter');
  }
  dispose(): void {
    this.disposed = true;
  }
  setPixelRatio(): void {}
  setClearColor(): void {}
}

vi.mock('three/webgpu', () => ({ WebGPURenderer: FakeRenderer }));

function fakeCanvas(): { cloneNode: () => unknown; replaceWith: (c: unknown) => void; replacedBy?: unknown } {
  const canvas = {
    cloneNode: () => fakeCanvas(),
    replaceWith(next: unknown) {
      canvas.replacedBy = next;
    },
    replacedBy: undefined as unknown,
  };
  return canvas;
}

afterEach(() => {
  vi.unstubAllGlobals();
  built.length = 0;
});

describe('createRenderer', () => {
  it('retries WebGL2 on a fresh canvas after WebGPU init fails', async () => {
    vi.stubGlobal('navigator', { gpu: {} });
    vi.stubGlobal('window', { devicePixelRatio: 3 });
    vi.spyOn(console, 'warn').mockImplementation(() => {});
    const { createRenderer } = await import('../../src/render/createRenderer');
    const canvas = fakeCanvas();

    const { renderer, backend } = await createRenderer(canvas as unknown as HTMLCanvasElement, { forceWebGL: false });

    expect(backend).toBe('webgl2');
    expect(built).toHaveLength(2);
    expect(built[0].disposed).toBe(true); // the failed WebGPU renderer is released
    expect(canvas.replacedBy).toBeDefined(); // a canvas holds one context type only
    expect(built[1].params.canvas).toBe(canvas.replacedBy);
    expect(renderer).toBe(built[1]);
  });
});
