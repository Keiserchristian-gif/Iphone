import './styles.css';
import { clampPixelRatio, readFlags } from './render/backend';
import { createRenderer } from './render/createRenderer';
import { isPortrait } from './ui/orientation';
import { FrameStats } from './perf/frameStats';
import { ResolutionScaler } from './perf/resolutionScaler';
import { mountPerfOverlay } from './perf/perfOverlay';

const flags = readFlags(location.search);
const canvas = document.getElementById('game') as HTMLCanvasElement;
const rotate = document.getElementById('rotate') as HTMLElement;

function layout(): void {
  rotate.hidden = !isPortrait(window.innerWidth, window.innerHeight);
}
window.addEventListener('resize', layout);
window.addEventListener('orientationchange', layout);
layout();

const { renderer, backend } = await createRenderer(canvas, { forceWebGL: flags.webgl });
document.documentElement.dataset.backend = backend;

function resize(): void {
  renderer.setSize(window.innerWidth, window.innerHeight, false);
}
window.addEventListener('resize', resize);
resize();

// Perf overlay + dynamic resolution (?perf=1). Task 7 replaces this loop with the real scene loop.
if (flags.perf) {
  const overlay = mountPerfOverlay(document.body);
  const stats = new FrameStats();
  const scaler = new ResolutionScaler();
  let appliedScale = 1;
  let prev = performance.now();
  const tick = (now: number): void => {
    const frameMs = now - prev;
    prev = now;
    stats.push(frameMs);
    const scale = scaler.update(frameMs);
    if (scale !== appliedScale) {
      appliedScale = scale;
      renderer.setPixelRatio(clampPixelRatio(window.devicePixelRatio) * scale);
      resize();
    }
    const { calls, triangles } = renderer.info.render;
    overlay.update({ fps: stats.fps, ms: stats.avgMs, drawCalls: calls, triangles, backend, scale });
    requestAnimationFrame(tick);
  };
  requestAnimationFrame(tick);
}
