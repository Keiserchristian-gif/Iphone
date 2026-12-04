import { isEmptyFrame, mergeFrames, type InputFrame } from './frame';
import { mountKeyboard } from './keyboard';
import { DEFAULT_BUTTONS, mountTouchControls } from './touchControls';

declare global {
  interface Window {
    __controls: { log: InputFrame[]; last: InputFrame; reset(): void };
  }
}

/** `?controls=test`: only the controls and a `#debug` readout, no renderer. Tests poll `window.__controls`. */
export function mountControlsTestPage(body: HTMLElement): void {
  const root = document.createElement('div');
  root.id = 'stage';
  const debug = document.createElement('pre');
  debug.id = 'debug';
  body.append(root, debug);
  const touch = mountTouchControls(root, DEFAULT_BUTTONS);
  const keys = mountKeyboard();

  const state = { log: [] as InputFrame[], last: mergeFrames(touch.read(), keys.read()), reset: () => void (state.log.length = 0) };
  window.__controls = state;
  let shown = '{}';
  const tick = (): void => {
    const frame = mergeFrames(touch.read(), keys.read());
    state.last = frame;
    if (!isEmptyFrame(frame)) {
      state.log.push(frame);
      if (state.log.length > 5000) state.log.shift();
      shown = JSON.stringify(frame);
    }
    debug.textContent = `last non-empty read():\n${shown}\nlogged frames: ${state.log.length}`;
    requestAnimationFrame(tick);
  };
  requestAnimationFrame(tick);
}
