import { ACESFilmicToneMapping, Color } from 'three';
import { WebGPURenderer } from 'three/webgpu';
import { chooseBackend, clampPixelRatio, type Backend } from './backend';

export const BACKGROUND = '#0A0F1C';

/**
 * No multisampling on the canvas: it only ever receives the one full-screen quad of the post
 * pipeline. The scene pass asks for its own samples (see `createPostFx`).
 */
async function build(canvas: HTMLCanvasElement, forceWebGL: boolean): Promise<WebGPURenderer> {
  const renderer = new WebGPURenderer({ canvas, antialias: false, forceWebGL });
  try {
    await renderer.init();
  } catch (err) {
    try {
      await renderer.dispose();
    } catch {
      // dispose() re-awaits the failed init and rejects with the same error: nothing was allocated.
    }
    throw err;
  }
  return renderer;
}

/** A canvas hands out one context type only: after a failed WebGPU init it cannot serve WebGL2. */
function replaceCanvas(canvas: HTMLCanvasElement): HTMLCanvasElement {
  const fresh = canvas.cloneNode(false) as HTMLCanvasElement;
  canvas.replaceWith(fresh);
  return fresh;
}

/**
 * Creates the renderer on `canvas`. If WebGPU fails to start, the canvas element is replaced by a
 * clone for the WebGL2 retry, so use `renderer.domElement` afterwards, not the element passed in.
 */
export async function createRenderer(
  canvas: HTMLCanvasElement,
  opts: { forceWebGL: boolean },
): Promise<{ renderer: WebGPURenderer; backend: Backend }> {
  const hasWebGPU = typeof navigator !== 'undefined' && 'gpu' in navigator;
  const forceWebGL = chooseBackend({ hasWebGPU, forceWebGL: opts.forceWebGL }) === 'webgl2';
  let renderer: WebGPURenderer;
  try {
    renderer = await build(canvas, forceWebGL);
  } catch (err) {
    if (forceWebGL) throw err;
    console.warn('WebGPU init failed, retrying with WebGL2', err);
    renderer = await build(replaceCanvas(canvas), true);
  }
  renderer.setPixelRatio(clampPixelRatio(window.devicePixelRatio));
  renderer.toneMapping = ACESFilmicToneMapping;
  renderer.setClearColor(new Color(BACKGROUND));
  const backend: Backend = (renderer.backend as { isWebGPUBackend?: boolean }).isWebGPUBackend ? 'webgpu' : 'webgl2';
  return { renderer, backend };
}
