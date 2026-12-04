import type { AbilityId } from '../sim/types';
import './controls.css';
import { CAMERA_RAD_PER_PX, type InputFrame, type InputSource } from './frame';
import { Joystick } from './joystick';

export type { InputFrame } from './frame';

export type AbilityButton =
  | { id: AbilityId; label: string; locked?: false }
  | { id: string; label: string; locked: true };

/** The joystick floats in this left share of the screen; the rest turns the camera. */
const JOYSTICK_ZONE = 0.45;
const TAP_MAX_MS = 250;
const TAP_MAX_PX = 10;

/**
 * Centre of each slot, in CSS px from the bottom-right corner of the safe area (20 px in from the edges).
 * A fan for the right thumb on three rings (R 100 / 190 / 280, angle measured up from the bottom edge):
 * Schildschlag and Donnerhieb nearest the corner, Schildwurf and Schildwall on the middle ring between
 * roll (below) and potion (above), the locked slots 5 and 6 on the outer end. Gaps are >= 10 px.
 */
const ARC: Array<[number, number]> = [[93, 37], [37, 93], [158, 106], [106, 157], [242, 140], [161, 229]];
const ROLL_POS: [number, number] = [187, 35];
const POTION_POS: [number, number] = [35, 187];

const SVG = (body: string) =>
  `<svg viewBox="0 0 24 24" width="24" height="24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">${body}</svg>`;
const ICONS: Record<string, string> = {
  shield_bash: SVG('<path d="M12 3l7 3v6c0 4-3 7-7 9-4-2-7-5-7-9V6z"/><path d="M12 8v8M8 12h8"/>'),
  thunder_clap: SVG('<path d="M13 2L5 14h6l-1 8 8-12h-6z"/>'),
  shield_throw: SVG('<path d="M8 4l5 2v5c0 3-2 5-5 6-3-1-5-3-5-6V6z"/><path d="M15 14h7M19 11l3 3-3 3"/>'),
  shield_wall: SVG('<path d="M3 6h18v4H3zM3 14h18v4H3zM9 6v4M15 14v4"/>'),
  roll: SVG('<path d="M20 12a8 8 0 1 1-3-6.2"/><path d="M20 4v5h-5"/>'),
  potion: SVG('<path d="M9 3h6M10 3v6l-5 9a2 2 0 0 0 2 3h10a2 2 0 0 0 2-3l-5-9V3"/><path d="M8 15h8"/>'),
  lock: SVG('<rect x="5" y="11" width="14" height="10" rx="2"/><path d="M8 11V8a4 4 0 0 1 8 0v3"/>'),
};

type Role = 'joystick' | 'camera' | 'button';
interface Track {
  role: Role;
  lastX: number;
  startX: number;
  startY: number;
  startT: number;
  /** Furthest the finger got from its start (px): a tap never strayed. */
  maxDist: number;
  button?: HTMLElement;
}

function makeSlot(b: AbilityButton, pos: [number, number], big = false): HTMLButtonElement {
  const el = document.createElement('button');
  el.type = 'button';
  el.className = big ? 'slot slot-big' : 'slot';
  el.dataset.ability = b.id;
  el.style.setProperty('--cx', String(pos[0]));
  el.style.setProperty('--cy', String(pos[1]));
  el.setAttribute('aria-label', b.label);
  const icon = document.createElement('span');
  icon.className = 'icon';
  icon.innerHTML = b.locked ? ICONS.lock : (ICONS[b.id] ?? '');
  el.append(icon);
  if (b.locked) {
    el.dataset.locked = '';
    el.setAttribute('aria-disabled', 'true');
  } else {
    const name = document.createElement('span');
    name.className = 'name';
    name.textContent = b.label.replace(/^(Schild|Donner|Ausweich|Heil)(?=.)/, '$1\u00AD');
    el.append(name);
  }
  return el;
}

/**
 * Touch input on `root`: one finger on the floating joystick (left), others swiping the camera
 * (right) or on the buttons, all at once. The buttons are rendered once into `#controls`.
 */
export function mountTouchControls(root: HTMLElement, buttons: AbilityButton[]): InputSource {
  root.classList.add('game-root');
  const layer = document.createElement('div');
  layer.id = 'controls';
  const stickBase = document.createElement('div');
  stickBase.className = 'stick-base';
  const stickKnob = document.createElement('div');
  stickKnob.className = 'stick-knob';
  stickBase.append(stickKnob);
  stickBase.hidden = true;
  layer.append(stickBase);

  let arc = 0;
  for (const b of buttons) {
    if (b.id === 'roll') layer.append(makeSlot(b, ROLL_POS, true));
    else if (b.id === 'potion') layer.append(makeSlot(b, POTION_POS, true));
    else layer.append(makeSlot(b, ARC[Math.min(arc++, ARC.length - 1)]));
  }
  root.append(layer);

  const stick = new Joystick();
  const tracks = new Map<number, Track>();
  let stickPointer: number | null = null;
  let yaw = 0;
  let pressed: AbilityId[] = [];
  let tap: { x: number; y: number } | null = null;

  const slotAt = (e: PointerEvent): HTMLElement | null => (e.target as Element | null)?.closest?.('.slot') ?? null;

  function drawStick(): void {
    stickBase.hidden = !stick.active;
    if (!stick.active) return;
    const o = stick.origin;
    const r = layer.getBoundingClientRect();
    stickBase.style.transform = `translate(${o.x - r.left}px, ${o.y - r.top}px)`;
    const k = stick.offset;
    stickKnob.style.transform = `translate(${k.x}px, ${k.y}px)`;
  }

  function release(id: number): void {
    const t = tracks.get(id);
    if (!t) return;
    tracks.delete(id);
    if (t.role === 'joystick') {
      stick.end();
      stickPointer = null;
      drawStick();
    } else if (t.role === 'button') {
      delete t.button!.dataset.down;
    }
  }

  const onDown = (e: PointerEvent): void => {
    if (tracks.has(e.pointerId)) return;
    const base: Omit<Track, 'role'> = { lastX: e.clientX, startX: e.clientX, startY: e.clientY, startT: e.timeStamp, maxDist: 0 };
    const slot = slotAt(e);
    if (slot) {
      e.preventDefault();
      tracks.set(e.pointerId, { ...base, role: 'button', button: slot });
      slot.dataset.down = '';
      if (!('locked' in slot.dataset)) pressed.push(slot.dataset.ability as AbilityId);
    } else if (e.clientX < root.getBoundingClientRect().width * JOYSTICK_ZONE) {
      if (stickPointer !== null) return;
      stickPointer = e.pointerId;
      tracks.set(e.pointerId, { ...base, role: 'joystick' });
      stick.start(e.clientX, e.clientY);
      drawStick();
    } else {
      tracks.set(e.pointerId, { ...base, role: 'camera' });
    }
    try {
      root.setPointerCapture(e.pointerId);
    } catch {
      /* synthetic or already-gone pointer: events still reach the root */
    }
  };
  const onMove = (e: PointerEvent): void => {
    const t = tracks.get(e.pointerId);
    if (!t) return;
    t.maxDist = Math.max(t.maxDist, Math.hypot(e.clientX - t.startX, e.clientY - t.startY));
    if (t.role === 'joystick') {
      stick.move(e.clientX, e.clientY);
      drawStick();
    } else if (t.role === 'camera') {
      yaw += (e.clientX - t.lastX) * CAMERA_RAD_PER_PX;
      t.lastX = e.clientX;
    }
  };
  const onUp = (e: PointerEvent): void => {
    const t = tracks.get(e.pointerId);
    if (!t) return;
    // A short touch that never strayed is a tap, in the joystick zone too (enemies left of centre can be
    // targeted); the stick it started never left its dead zone.
    if (
      (t.role === 'camera' || t.role === 'joystick') &&
      e.timeStamp - t.startT < TAP_MAX_MS &&
      Math.max(t.maxDist, Math.hypot(e.clientX - t.startX, e.clientY - t.startY)) < TAP_MAX_PX
    ) {
      tap = { x: e.clientX, y: e.clientY };
    }
    release(e.pointerId);
  };
  const onCancel = (e: PointerEvent): void => release(e.pointerId);
  const onLostCapture = (e: PointerEvent): void => release(e.pointerId);
  const stop = (e: Event): void => e.preventDefault();
  /** The page lost focus or went to the background: no pointer event may arrive for the fingers, so let go of everything. */
  function releaseAll(): void {
    for (const id of [...tracks.keys()]) release(id);
    stick.end();
    stickPointer = null;
    drawStick();
    pressed = [];
    yaw = 0;
    tap = null;
  }
  const onBlur = (): void => releaseAll();
  const onVisibility = (): void => {
    if (document.visibilityState === 'hidden') releaseAll();
  };

  root.addEventListener('pointerdown', onDown);
  root.addEventListener('pointermove', onMove);
  root.addEventListener('pointerup', onUp);
  root.addEventListener('pointercancel', onCancel);
  root.addEventListener('lostpointercapture', onLostCapture);
  root.addEventListener('contextmenu', stop);
  root.addEventListener('dblclick', stop);
  document.addEventListener('gesturestart', stop);
  window.addEventListener('blur', onBlur);
  document.addEventListener('visibilitychange', onVisibility);
  document.addEventListener('gesturechange', stop);

  return {
    read(): InputFrame {
      const frame: InputFrame = { move: stick.value, cameraYawDelta: yaw, pressed, tap };
      yaw = 0;
      pressed = [];
      tap = null;
      return frame;
    },
    dispose(): void {
      root.removeEventListener('pointerdown', onDown);
      root.removeEventListener('pointermove', onMove);
      root.removeEventListener('pointerup', onUp);
      root.removeEventListener('pointercancel', onCancel);
      root.removeEventListener('lostpointercapture', onLostCapture);
      root.removeEventListener('contextmenu', stop);
      root.removeEventListener('dblclick', stop);
      document.removeEventListener('gesturestart', stop);
      window.removeEventListener('blur', onBlur);
      document.removeEventListener('visibilitychange', onVisibility);
      document.removeEventListener('gesturechange', stop);
      stick.end();
      tracks.clear();
      layer.remove();
    },
  };
}

/** The six ability slots plus roll and potion, in the order of the arc. */
export const DEFAULT_BUTTONS: AbilityButton[] = [
  { id: 'shield_bash', label: 'Schildschlag' },
  { id: 'thunder_clap', label: 'Donnerhieb' },
  { id: 'shield_throw', label: 'Schildwurf' },
  { id: 'shield_wall', label: 'Schildwall' },
  { id: 'slot5', label: 'Gesperrt', locked: true },
  { id: 'slot6', label: 'Gesperrt', locked: true },
  { id: 'roll', label: 'Ausweichrolle' },
  { id: 'potion', label: 'Heiltrank' },
];
