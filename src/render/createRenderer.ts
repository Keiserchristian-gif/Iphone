import { ACESFilmicToneMapping, Color } from 'three';
import { WebGPURenderer } from 'three/webgpu';
import { chooseBackend, clampPixelRatio, type Backend } from './backend';

export const BACKGROUND = '#0A0F1C';

async function build(canvas: HTMLCanvasElement, forceWebGL: boolean): Promise<WebGPURenderer> {
  const renderer = new WebGPURenderer({ canvas, antialias: true, forceWebGL });
  await renderer.init();
  return renderer;
}

export async function createRenderer(
  canvas: HTMLCanvasElement,
  opts: { forceWebGL: boolean },
): Promise<{ renderer: WebGPURenderer; backend: Backend }> {
  const hasWebGPU = typeof navigator !== 'undefined' && 'gpu' in navigator;
  let forceWebGL = chooseBackend({ hasWebGPU, forceWebGL: opts.forceWebGL }) === 'webgl2';
  let renderer: WebGPURenderer;
  try {
    renderer = await build(canvas, forceWebGL);
  } catch (err) {
    if (forceWebGL) throw err;
    console.warn('WebGPU init failed, retrying with WebGL2', err);
    forceWebGL = true;
    renderer = await build(canvas, true);
  }
  renderer.setPixelRatio(clampPixelRatio(window.devicePixelRatio));
  renderer.toneMapping = ACESFilmicToneMapping;
  renderer.setClearColor(new Color(BACKGROUND));
  const backend: Backend = (renderer.backend as { isWebGPUBackend?: boolean }).isWebGPUBackend ? 'webgpu' : 'webgl2';
  return { renderer, backend };
}
