import './styles.css';
import { Vector2 } from 'three';
import { GameClock } from './app/gameClock';
import { AssetLoadError, loadAssets } from './assets/load';
import { FrameClock } from './perf/frameClock';
import { FrameStats } from './perf/frameStats';
import { mountPerfOverlay } from './perf/perfOverlay';
import { RefreshEstimator, ResolutionScaler } from './perf/resolutionScaler';
import type { Command } from './sim/types';
import type { World } from './sim/world';
import { createGameScene, type Game, type GameInfo } from './game/gameScene';
import { mapFromSearch } from './data/maps';
import { mergeFrames, type InputSource } from './input/frame';
import { mountKeyboard } from './input/keyboard';
import { DEFAULT_BUTTONS, mountTouchControls } from './input/touchControls';
import { clampPixelRatio, readFlags, useLookdev, type Backend } from './render/backend';
import { createRenderer } from './render/createRenderer';
import { createPostFx, type PostFx } from './render/postfx';
import { prepareAssets } from './scenes/grottoWorld';
import { createLookdev, environmentUrl, lookdevAssetUrls, type Lookdev } from './scenes/lookdev';
import type { GameScene } from './scenes/scene';
import { mountHud, type Hud } from './ui/hud';
import { mountSound } from './audio/sound';
import { showFatal } from './ui/fatal';
import { mountLoading, type LoadingScreen } from './ui/loading';
import { isPortrait } from './ui/orientation';

/** Read by the end-to-end tests and the screenshot tool. */
interface Bench {
  drawCalls: number;
  triangles: number;
  backend: Backend | null;
  /** True once a frame is on screen; with `?shot=N`, once the frozen frame is. */
  ready: boolean;
  /** Render scale of the dynamic resolution, 1 = full. */
  scale: number;
  /** Display interval the dynamic resolution judges frames by, in ms (0 while unknown or switched off). */
  refreshMs: number;
  /** Last error seen while running (lost device, failed frame, renderer error), else null. */
  error: string | null;
}
/** `?debug=1` only: hooks for tests and staged screenshots. */
interface GameDebug {
  game: Game;
  /** Game speed factor (0 freezes the game, the frame keeps rendering). */
  timeScale(s: number): void;
  /** Puts the hero at (x, z) on the floor plan. */
  teleport(x: number, z: number): void;
  /** Overrides the input with `cmd` for the following ticks (its ability fires once); null gives the input back. */
  command(cmd: Command | null): void;
  /** Overrides the input with what `fn` returns for every tick (null result = the input); null removes it. */
  bot(fn: ((world: World) => Command | null) | null): void;
}
declare global {
  interface Window {
    __bench: Bench;
    /** The game's state for tests; absent on the look-dev pages. */
    __game?: GameInfo;
    __gameDebug?: GameDebug;
  }
}

/** Frames rendered after a shot froze before it counts as ready (lets late texture uploads land). */
const SETTLE_FRAMES = 3;
/** Frames after the scene was built that are not measured: the loading screen fades and the last uploads land. */
const WARMUP_FRAMES = 30;
/** Frames after a change of resolution that are not measured: the render targets are reallocated in them. */
const RESCALE_FRAMES = 5;
const DEVICE_LOST = 'Grafik verloren – bitte Seite neu laden.';

const flags = readFlags(location.search);
/** The game's map (`?map=grotto`: the old grotto); the look-dev pages keep the grotto. */
const map = mapFromSearch(location.search);
const environment = flags.asset ?? (useLookdev(flags) ? null : map.model);
const rotate = document.getElementById('rotate') as HTMLElement;
const bench: Bench = { drawCalls: 0, triangles: 0, backend: null, ready: false, scale: 1, refreshMs: 0, error: null };
window.__bench = bench;

function layout(): void {
  rotate.hidden = !isPortrait(window.innerWidth, window.innerHeight);
}
window.addEventListener('resize', layout);
window.addEventListener('orientationchange', layout);
layout();

/** Set once the game has given up (lost device, failed frame); its message stays on screen. */
let stopped = false;

async function start(loading: LoadingScreen): Promise<void> {
  const loadingAssets = loadAssets(lookdevAssetUrls(environment), (p) => loading.progress(p));
  loadingAssets.catch(() => {}); // reported below; this only keeps it from counting as unhandled meanwhile

  const canvas = document.getElementById('game') as HTMLCanvasElement;
  const { renderer, backend } = await createRenderer(canvas, { forceWebGL: flags.webgl });
  document.documentElement.dataset.backend = backend;
  bench.backend = backend;

  const basePixelRatio = clampPixelRatio(window.devicePixelRatio);
  const overlay = flags.perf ? mountPerfOverlay(document.body) : null;
  const stats = new FrameStats();
  const clock = new FrameClock();
  const gameClock = new GameClock();
  const refresh = new RefreshEstimator();
  const renderSize = new Vector2();
  let scene: { view: GameScene; lookdev: Lookdev | null; game: Game | null; post: PostFx; scaler: ResolutionScaler | null } | null =
    null;
  let appliedScale = 1;
  let settled = 0;
  let paused = false;

  function note(message: string): void {
    bench.error = message;
    overlay?.error(message);
  }

  /** The game cannot go on: stop drawing and say so, over whatever is on screen. */
  function stop(message: string): void {
    if (stopped) return;
    stopped = true;
    note(message);
    void renderer.setAnimationLoop(null);
    if (bench.ready) showFatal(document.body, message);
    else loading.fatal(message);
  }

  // A lost device (WebGPU) or context (WebGL2) leaves a blank canvas; nothing brings it back but a reload.
  const builtInDeviceLost = renderer.onDeviceLost.bind(renderer);
  renderer.onDeviceLost = (info) => {
    builtInDeviceLost(info);
    stop(DEVICE_LOST);
  };
  renderer.domElement.addEventListener('webglcontextlost', () => stop(DEVICE_LOST));
  // Errors the renderer only logs (shader or validation errors) show in the perf overlay.
  const device = (renderer.backend as { device?: GPUDevice | null }).device;
  device?.addEventListener('uncapturederror', (e) => note(`GPU: ${e.error.message}`));
  window.addEventListener('error', (e) => note(e.message));
  window.addEventListener('unhandledrejection', (e) => note(String((e.reason as Error | null)?.message ?? e.reason)));

  function resize(): void {
    renderer.setSize(window.innerWidth, window.innerHeight, false);
    scene?.view.resize(window.innerWidth / Math.max(1, window.innerHeight));
  }
  window.addEventListener('resize', resize);
  resize();

  // The browser stops animation frames while the page is hidden; the time away is not a frame.
  document.addEventListener('visibilitychange', () => {
    if (document.visibilityState === 'visible') {
      clock.restart();
      gameClock.resume(performance.now());
    } else {
      gameClock.pause();
    }
  });

  function frame(now: number): void {
    // Nothing is drawn behind the "rotate your phone" overlay.
    if (!rotate.hidden) {
      paused = true;
      gameClock.pause();
      return;
    }
    if (paused) {
      paused = false;
      clock.restart();
      gameClock.resume(now);
    }
    const dt = gameClock.tick(now);
    const frameMs = clock.tick(now);
    if (frameMs !== null) stats.push(frameMs);

    if (scene) {
      const { view, lookdev, game, post, scaler } = scene;
      const scale = scaler && frameMs !== null ? scaler.update(frameMs) : appliedScale;
      if (scaler) bench.refreshMs = scaler.refreshMs;
      if (scale !== appliedScale) {
        appliedScale = scale;
        bench.scale = scale;
        renderer.setPixelRatio(basePixelRatio * scale); // resizes the canvas buffer; the pipeline follows
        clock.restart(RESCALE_FRAMES);
      }

      view.update(dt, 0);
      const freezeAt = lookdev?.freezeAt ?? null;
      const frozen = freezeAt !== null && lookdev!.time >= freezeAt;
      post.render();

      bench.drawCalls = renderer.info.render.drawCalls;
      bench.triangles = renderer.info.render.triangles;
      if (!bench.ready && (freezeAt === null || (frozen && ++settled >= SETTLE_FRAMES))) {
        bench.ready = true;
        if (game) game.info.ready = true;
        loading.done();
      }
    } else if (frameMs !== null) {
      // Nothing is drawn yet, so these frames show the display's own rhythm.
      refresh.push(frameMs);
    }

    if (overlay) {
      renderer.getDrawingBufferSize(renderSize);
      overlay.update({
        fps: stats.fps,
        ms: stats.avgMs,
        worstMs: stats.worstMs,
        drawCalls: bench.drawCalls,
        triangles: bench.triangles,
        backend,
        scale: appliedScale,
        width: renderSize.x,
        height: renderSize.y,
      });
    }
  }

  // Runs from the start, so the perf overlay is live while the files load. The renderer resets its
  // draw-call and triangle counters once per animation frame, so they cover scene and post passes.
  void renderer.setAnimationLoop((now: number) => {
    try {
      frame(now);
    } catch (err) {
      console.error(err);
      stop(`Grafikfehler – bitte Seite neu laden. (${err instanceof Error ? err.name : 'Error'})`);
    }
  });

  const assets = await loadingAssets;
  if (stopped) return;
  const prepared = prepareAssets(assets, renderer, environmentUrl(environment));
  // `?shot=N` and `?bench=1` are the look-dev benchmark; everything else is the game.
  let lookdev: Lookdev | null = null;
  let game: Game | null = null;
  if (useLookdev(flags)) {
    lookdev = createLookdev(renderer, prepared, { shot: flags.shot });
  } else {
    game = createGameScene(renderer, prepared, {
      seed: flags.seed ?? Math.floor(Math.random() * 0x7fffffff),
      input: mountInput(),
      hud: withSound(mountHud(overlayRoot(), { restart: () => game?.restart() })),
      camera: flags.gamecam ?? 'follow',
      map,
      // `?simspeed=N` is a debug flag: without `?debug=1` it does nothing.
      maxSteps: flags.debug && flags.simspeed ? Math.ceil(0.1 * flags.simspeed * 30) + 2 : undefined,
    });
    window.__game = game.info;
    if (flags.debug) {
      window.__gameDebug = debugHooks(game);
      if (flags.simspeed) game.timeScale = flags.simspeed;
    }
    // The overview is a debug camera for the budget test: nothing on top of the cave.
    if (flags.gamecam === 'overview') overlayRoot().hidden = true;
  }
  const view: GameScene = lookdev ?? game!;
  const post = createPostFx(renderer, view.scene, view.camera);
  view.resize(window.innerWidth / Math.max(1, window.innerHeight));
  view.update(0, 0);
  // Every effect is shown while the shaders compile, so none compiles mid-fight.
  const unreveal = game?.revealForPrewarm();
  try {
    await post.prewarm();
  } finally {
    unreveal?.();
  }
  if (stopped) return;
  // A staged still must not change resolution under the screenshot; `?scale=1` switches it off to compare.
  const scaled = (lookdev?.freezeAt ?? null) === null && !flags.fixedScale;
  scene = { view, lookdev, game, post, scaler: scaled ? new ResolutionScaler({ refreshMs: refresh.intervalMs }) : null };
  clock.restart(WARMUP_FRAMES);
  resize();
}

/** The layer the game's controls and HUD live in, above the canvas and below the loading / error screens. */
let stage: HTMLElement | null = null;
function overlayRoot(): HTMLElement {
  if (!stage) {
    stage = document.createElement('div');
    stage.id = 'stage';
    document.body.append(stage);
  }
  return stage;
}

/** Touch controls (phone) and keyboard (desktop), read as one. */
function mountInput(): InputSource {
  const touch = mountTouchControls(overlayRoot(), DEFAULT_BUTTONS);
  const keys = mountKeyboard();
  return {
    read: () => mergeFrames(touch.read(), keys.read()),
    dispose: () => {
      touch.dispose();
      keys.dispose();
    },
  };
}

function debugHooks(game: Game): GameDebug {
  return {
    game,
    timeScale: (s) => void (game.timeScale = Math.max(0, s)),
    teleport: (x, z) => {
      const h = game.world.hero;
      h.pos = { x, z };
      h.prevPos = { x, z };
    },
    command: (cmd) => {
      if (!cmd) return void (game.bot = null);
      let pending: Command | null = { ...cmd, move: { ...cmd.move } };
      game.bot = () => {
        if (!pending) return null;
        const out = pending;
        pending = { ...out, ability: null };
        return out;
      };
    },
    bot: (fn) => void (game.bot = fn),
  };
}

if (new URLSearchParams(location.search).get('controls') === 'test') {
  // Input test page: the controls only, no renderer.
  void import('./input/testPage').then((m) => m.mountControlsTestPage(document.body));
} else if (new URLSearchParams(location.search).get('hud') === 'test') {
  // HUD test page: controls plus HUD over a scripted fake world, no renderer.
  void import('./ui/testPage').then((m) => m.mountHudTestPage(document.body));
} else {
  const loading = mountLoading(document.body);
  start(loading).catch((err: unknown) => {
    console.error(err);
    if (stopped) return; // the loss message is already shown and says more
    if (err instanceof AssetLoadError) loading.error(err.file);
    else loading.failed(err instanceof Error ? err.name : 'Error');
  });
}

/** The HUD with sound: the sound follows the same per-frame world view and sim events. */
function withSound(hud: Hud): Hud {
  const sound = mountSound();
  return {
    update(world, events, project): void {
      hud.update(world, events, project);
      sound.update(world, events);
    },
    dispose(): void {
      hud.dispose();
      sound.dispose();
    },
  };
}
