export interface PerfSample {
  fps: number;
  ms: number;
  drawCalls: number;
  triangles: number;
  backend: string;
  scale: number;
}

const MIN_INTERVAL_MS = 250; // at most 4 text updates per second

export function mountPerfOverlay(root: HTMLElement): { update(s: PerfSample): void } {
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
    whiteSpace: 'pre',
    pointerEvents: 'none',
    zIndex: '20',
  });
  el.textContent = '-- fps';
  root.appendChild(el);

  let last = -Infinity;
  return {
    update(s: PerfSample): void {
      const now = performance.now();
      if (now - last < MIN_INTERVAL_MS) return;
      last = now;
      el.textContent =
        `${s.fps.toFixed(0)} fps  ${s.ms.toFixed(1)} ms\n` +
        `${s.drawCalls} calls  ${s.triangles} tris\n` +
        `${s.backend}  x${s.scale.toFixed(2)}`;
    },
  };
}
