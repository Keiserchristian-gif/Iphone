import type { AbilityId } from '../sim/types';
import type { InputFrame, InputSource } from './frame';

const ABILITY_KEYS: Record<string, AbilityId> = {
  shift: 'dash',
  k: 'dash',
  '1': 'whirl',
  '2': 'glaive',
  '3': 'demon',
  q: 'potion',
};
const ATTACK_KEYS = [' ', 'j'];
const MOVE = { up: ['w', 'arrowup'], down: ['s', 'arrowdown'], left: ['a', 'arrowleft'], right: ['d', 'arrowright'] };

/** Desktop input for testing: WASD / arrows, Space or J held = attack, Shift / K dash, 1-3 skills, Q potion.
 *  (The mouse drives the touch controls: drag on the left half, hold on the right half to attack.) */
export function mountKeyboard(target: Window = window): InputSource {
  const held = new Set<string>();
  let pressed: AbilityId[] = [];
  let attackTapped = false;

  const onKeyDown = (e: KeyboardEvent): void => {
    if (e.ctrlKey || e.metaKey || e.altKey) return;
    const key = e.key.toLowerCase();
    if (key === ' ' || key.startsWith('arrow')) e.preventDefault();
    if (e.repeat) return;
    held.add(key);
    const ability = ABILITY_KEYS[key];
    if (ability) pressed.push(ability);
    if (ATTACK_KEYS.includes(key)) attackTapped = true;
  };
  const onKeyUp = (e: KeyboardEvent): void => void held.delete(e.key.toLowerCase());
  const onBlur = (): void => held.clear();
  const any = (keys: string[]) => keys.some((k) => held.has(k));

  target.addEventListener('keydown', onKeyDown);
  target.addEventListener('keyup', onKeyUp);
  target.addEventListener('blur', onBlur);

  return {
    read(): InputFrame {
      let x = (any(MOVE.right) ? 1 : 0) - (any(MOVE.left) ? 1 : 0);
      let z = (any(MOVE.up) ? 1 : 0) - (any(MOVE.down) ? 1 : 0);
      const len = Math.hypot(x, z);
      if (len > 1) {
        x /= len;
        z /= len;
      }
      const frame: InputFrame = { move: { x, z }, attack: any(ATTACK_KEYS) || attackTapped, pressed };
      pressed = [];
      attackTapped = false;
      return frame;
    },
    dispose(): void {
      target.removeEventListener('keydown', onKeyDown);
      target.removeEventListener('keyup', onKeyUp);
      target.removeEventListener('blur', onBlur);
    },
  };
}
