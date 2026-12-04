import './styles.css';
import { AssetLoadError, loadAssets } from './assets/load';
import { clampFrameMs, FrameStats } from './perf/frameStats';
import { mountPerfOverlay } from './perf/perfOverlay';
import { ResolutionScaler } from './perf/resolutionScaler';
import { clampPixelRatio, readFlags, type Backend } from './render/backend';
import { createRenderer } from './render/createRenderer';
import { createPostFx, type PostFx } from './render/postfx';
import { createLookdev, lookdevAssetUrls, type Lookdev } from './scenes/lookdev';
import { mountLoading } from './ui/loading';
import { isPortrait } from './ui/orientation';

/** Read by the end-to-end tests and the screenshot tool. */
interface Bench {
  drawCalls: number;
  triangles: number;
  backend: Backend | null;
  /** True once a frame is on screen; with `?shot=N`, once the frozen frame is. */
  ready: boolean;
}
declare global {
  interface Window {
    __bench: Bench;
  }
}

/** Frames rendered after a shot froze before it counts as ready (lets late texture uploads land). */
const SETTLE_FRAMES = 3;

const flags = readFlags(location.search);
const rotate = document.getElementById('rotate') as HTMLElement;
const bench: Bench = { drawCalls: 0, triangles: 0, backend: null, ready: false };
window.__bench = bench;

function layout(): void {
  rotate.hidden = !isPortrait(window.innerWidth, window.innerHeight);
}
window.addEventListener('resize', layout);
window.addEventListener('orientationchange', layout);
layout();

async function start(): Promise<void> {
  const loading = mountLoading(document.body);
  const loadingAssets = loadAssets(lookdevAssetUrls(flags.asset), (p) => loading.progress(p));
  loadingAssets.catch(() => {}); // reported below; this only keeps it from counting as unhandled meanwhile

  const canvas = document.getElementById('game') as HTMLCanvasElement;
  const { renderer, backend } = await createRenderer(canvas, { forceWebGL: flags.webgl });
  document.documentElement.dataset.backend = backend;
  bench.backend = backend;

  const basePixelRatio = clampPixelRatio(window.devicePixelRatio);
  const overlay = flags.perf ? mountPerfOverlay(document.body) : null;
  const stats = new FrameStats();
  let scene: { lookdev: Lookdev; post: PostFx; scaler: ResolutionScaler | null } | null = null;
  let appliedScale = 1;
  let startedAt = 0;
  let previous: number | null = null;
  let settled = 0;

  function resize(): void {
    renderer.setSize(window.innerWidth, window.innerHeight, false);
    scene?.lookdev.resize(window.innerWidth / Math.max(1, window.innerHeight));
  }
  window.addEventListener('resize', resize);
  resize();

  // Runs from the start, so the perf overlay is live while the files load. The renderer resets its
  // draw-call and triangle counters once per animation frame, so they cover scene and post passes.
  renderer.setAnimationLoop((now: number) => {
    const frameMs = clampFrameMs(now - (previous ?? now));
    previous = now;
    stats.push(frameMs);

    if (scene) {
      const { lookdev, post, scaler } = scene;
      const scale = scaler ? scaler.update(frameMs) : 1;
      if (scale !== appliedScale) {
        appliedScale = scale;
        renderer.setPixelRatio(basePixelRatio * scale);
        resize();
      }

      const elapsed = (now - startedAt) / 1000;
      const frozen = lookdev.freezeAt !== null && elapsed >= lookdev.freezeAt;
      lookdev.update(lookdev.freezeAt !== null ? Math.min(elapsed, lookdev.freezeAt) : elapsed);
      post.render();

      bench.drawCalls = renderer.info.render.drawCalls;
      bench.triangles = renderer.info.render.triangles;
      if (!bench.ready && (lookdev.freezeAt === null || (frozen && ++settled >= SETTLE_FRAMES))) {
        bench.ready = true;
        loading.done();
      }
    }

    overlay?.update({
      fps: stats.fps,
      ms: stats.avgMs,
      drawCalls: bench.drawCalls,
      triangles: bench.triangles,
      backend,
      scale: appliedScale,
    });
  });

  let assets: Awaited<typeof loadingAssets>;
  try {
    assets = await loadingAssets;
  } catch (err) {
    if (!(err instanceof AssetLoadError)) throw err;
    console.error(err);
    loading.error(err.file);
    return;
  }

  const lookdev = createLookdev(renderer, assets, { asset: flags.asset, shot: flags.shot });
  const post = createPostFx(renderer, lookdev.scene, lookdev.camera);
  // A staged still must not change resolution under the screenshot.
  scene = { lookdev, post, scaler: lookdev.freezeAt === null ? new ResolutionScaler() : null };
  startedAt = performance.now();
  resize();
}

void start();
