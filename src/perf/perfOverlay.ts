export interface PerfSample {
  fps: number;
  ms: number;
  /** Longest frame of the stats window, in ms. */
  worstMs: number;
  drawCalls: number;
  triangles: number;
  backend: string;
  scale: number;
  /** Size the scene is actually rendered at, in pixels. */
  width: number;
  height: number;
}

export interface PerfOverlay {
  update(s: PerfSample): void;
  /** Shows the latest error under the numbers, so it ends up in a screenshot. */
  error(message: string): void;
}

const MIN_INTERVAL_MS = 250; // at most 4 text updates per second

export function mountPerfOverlay(root: HTMLElement): PerfOverlay {
  const el = document.createElement('div');
  el.id = 'perf';
  el.setAttribute('aria-hidden', 'true');
  Object.assign(el.style, {
    position: 'fixed',
    top: 'calc(env(safe-area-inset-top) + 8px)',
    left: 'calc(env(safe-area-inset-left) + 8px)',
    padding: '4px 8px',
    background: 'rgba(10, 15, 28, 0.6)',
    color: '#9FD3FF',
    font: '11px/1.4 ui-monospace, Menlo, monospace',
    whiteSpace: 'pre-wrap',
    maxWidth: '60vw',
    pointerEvents: 'none',
    zIndex: '20',
  });
  el.textContent = '-- fps';
  root.appendChild(el);

  let last = -Infinity;
  let numbers = el.textContent;
  let lastError = '';
  const draw = (): void => {
    el.textContent = lastError ? `${numbers}\n! ${lastError}` : numbers;
  };
  return {
    update(s: PerfSample): void {
      const now = performance.now();
      if (now - last < MIN_INTERVAL_MS) return;
      last = now;
      numbers =
        `${s.fps.toFixed(0)} fps  ${s.ms.toFixed(1)} ms  worst ${s.worstMs.toFixed(0)}\n` +
        `${s.drawCalls} calls  ${s.triangles} tris\n` +
        `${s.backend}  x${s.scale.toFixed(2)}  ${s.width}x${s.height}`;
      draw();
    },
    error(message: string): void {
      lastError = message.slice(0, 200);
      draw();
    },
  };
}
