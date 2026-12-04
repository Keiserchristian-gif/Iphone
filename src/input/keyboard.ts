import type { AbilityId } from '../sim/types';
import { CAMERA_RAD_PER_PX, type InputFrame, type InputSource } from './frame';

/** Camera turn speed of Q / E, rad/s. */
const KEY_YAW_RATE = 2;
const ABILITY_KEYS: Record<string, AbilityId> = {
  '1': 'shield_bash',
  '2': 'thunder_clap',
  '3': 'shield_throw',
  '4': 'shield_wall',
  ' ': 'roll',
  r: 'potion',
};

/** Desktop input for testing: WASD, Q/E, right-button drag, 1-4, Space, R, left click = tap. */
export function mountKeyboard(target: Window = window): InputSource {
  const held = new Set<string>();
  let pressed: AbilityId[] = [];
  let yaw = 0;
  let tap: { x: number; y: number } | null = null;
  let lastRead = performance.now();
  let dragX: number | null = null;

  const onKeyDown = (e: KeyboardEvent): void => {
    if (e.ctrlKey || e.metaKey || e.altKey) return;
    const key = e.key.toLowerCase();
    if (key === ' ') e.preventDefault();
    if (e.repeat) return;
    held.add(key);
    const ability = ABILITY_KEYS[key];
    if (ability) pressed.push(ability);
  };
  const onKeyUp = (e: KeyboardEvent): void => void held.delete(e.key.toLowerCase());
  const onBlur = (): void => {
    held.clear();
    dragX = null;
  };
  const onDown = (e: PointerEvent): void => {
    if (e.pointerType !== 'mouse') return;
    if (e.button === 2) dragX = e.clientX;
    else if (e.button === 0 && !(e.target as Element | null)?.closest?.('[data-ability]')) tap = { x: e.clientX, y: e.clientY };
  };
  const onMove = (e: PointerEvent): void => {
    if (dragX === null || e.pointerType !== 'mouse') return;
    yaw += (e.clientX - dragX) * CAMERA_RAD_PER_PX;
    dragX = e.clientX;
  };
  const onUp = (e: PointerEvent): void => {
    if (e.button === 2) dragX = null;
  };
  const onContext = (e: Event): void => e.preventDefault();

  target.addEventListener('keydown', onKeyDown);
  target.addEventListener('keyup', onKeyUp);
  target.addEventListener('blur', onBlur);
  target.addEventListener('pointerdown', onDown);
  target.addEventListener('pointermove', onMove);
  target.addEventListener('pointerup', onUp);
  target.addEventListener('contextmenu', onContext);

  return {
    read(): InputFrame {
      const now = performance.now();
      const dt = Math.min(0.1, (now - lastRead) / 1000);
      lastRead = now;
      let x = (held.has('d') ? 1 : 0) - (held.has('a') ? 1 : 0);
      let z = (held.has('w') ? 1 : 0) - (held.has('s') ? 1 : 0);
      const len = Math.hypot(x, z);
      if (len > 1) {
        x /= len;
        z /= len;
      }
      const keyYaw = ((held.has('e') ? 1 : 0) - (held.has('q') ? 1 : 0)) * KEY_YAW_RATE * dt;
      const frame: InputFrame = { move: { x, z }, cameraYawDelta: yaw + keyYaw, pressed, tap };
      pressed = [];
      yaw = 0;
      tap = null;
      return frame;
    },
    dispose(): void {
      target.removeEventListener('keydown', onKeyDown);
      target.removeEventListener('keyup', onKeyUp);
      target.removeEventListener('blur', onBlur);
      target.removeEventListener('pointerdown', onDown);
      target.removeEventListener('pointermove', onMove);
      target.removeEventListener('pointerup', onUp);
      target.removeEventListener('contextmenu', onContext);
    },
  };
}
