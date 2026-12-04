import type { AbilityId } from '../sim/types';
import './controls.css';
import type { InputFrame, InputSource } from './frame';
import { Joystick } from './joystick';

export type { InputFrame } from './frame';

/** A pad button: the held basic attack or an ability. */
export interface PadButton {
  id: AbilityId | 'attack';
  /** German name (aria label; the buttons show icons only). */
  label: string;
}

/** The floating joystick appears where a finger lands on this left share of the screen; a finger anywhere
 *  else (not on a button) holds the basic attack. */
const JOYSTICK_ZONE = 0.5;

/**
 * Runenmark's pad: centres in CSS px from the pad's bottom-right corner (x to the left, y up) and diameters.
 * The big attack button sits in the corner, the others fan round it for the right thumb.
 */
export const PAD_LAYOUT: Readonly<Record<PadButton['id'], { x: number; y: number; size: number }>> = {
  attack: { x: 46, y: 46, size: 92 },
  dash: { x: 146, y: 53, size: 54 },
  whirl: { x: 117, y: 117, size: 54 },
  glaive: { x: 53, y: 146, size: 54 },
  demon: { x: 193, y: 119, size: 54 },
  potion: { x: 203, y: 41, size: 50 },
};

const SVG = (body: string) =>
  `<svg viewBox="0 0 48 48" fill="none" stroke="currentColor" stroke-width="3" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">${body}</svg>`;
/** Icons drawn for 54 px buttons: bold strokes, one idea each. */
export const ICONS: Readonly<Record<PadButton['id'], string>> = {
  // Glevenhieb: two crescent glaive blades crossing
  attack: SVG(
    '<path d="M10 38 L38 10"/><path d="M38 10c-7-1-13 2-16 8 6-1 11 1 14 6 2-6 3-10 2-14z" fill="currentColor" fill-opacity=".25"/>' +
      '<path d="M10 10 L38 38"/><path d="M10 10c-1 7 2 13 8 16-1-6 1-11 6-14-6-2-10-3-14-2z" fill="currentColor" fill-opacity=".25"/>',
  ),
  // Schattensprung: a figure leaping forward with speed lines
  dash: SVG('<path d="M6 16h10M4 24h12M6 32h10"/><path d="M22 12l14 12-14 12"/><path d="M30 12l14 12-14 12" stroke-opacity=".55"/>'),
  // Klingenwirbel: three blades round a hub
  whirl: SVG(
    '<circle cx="24" cy="24" r="4"/><path d="M24 20c0-8 6-13 14-12-3 5-7 8-12 9"/><path d="M27.5 26c7 4 8 12 3 18-2-6-2-10 0-15"/>' +
      '<path d="M20.5 26c-7 4-15 1-17-6 6-1 10 1 13 5"/>',
  ),
  // Zorngleve: a spinning four-point glaive with a trail
  glaive: SVG(
    '<path d="M30 10l4 10 10 4-10 4-4 10-4-10-10-4 10-4z" fill="currentColor" fill-opacity=".25"/><circle cx="30" cy="24" r="2"/>' +
      '<path d="M4 20h8M2 28h10" stroke-opacity=".6"/>',
  ),
  // Dämonengestalt: a horned demon head
  demon: SVG(
    '<path d="M10 6c-2 8 1 13 6 15M38 6c2 8-1 13-6 15"/><path d="M14 20c0-4 4-6 10-6s10 2 10 6v6c0 8-5 14-10 14s-10-6-10-14z"/>' +
      '<path d="M18 26l4 2M30 26l-4 2"/><path d="M20 34c3 2 5 2 8 0"/>',
  ),
  // Heiltrank: a round flask
  potion: SVG('<path d="M19 6h10M21 6v9l-9 15a6 6 0 0 0 5 9h14a6 6 0 0 0 5-9l-9-15V6"/><path d="M15 28h18"/>'),
};

type Role = 'joystick' | 'attack' | 'button';
interface Track {
  role: Role;
  button?: HTMLElement;
}

function makeButton(b: PadButton): HTMLButtonElement {
  const el = document.createElement('button');
  el.type = 'button';
  const pos = PAD_LAYOUT[b.id];
  el.className = b.id === 'attack' ? 'pad-btn pad-attack' : 'pad-btn';
  el.dataset.ability = b.id;
  el.style.setProperty('--cx', String(pos.x));
  el.style.setProperty('--cy', String(pos.y));
  el.style.setProperty('--size', `${pos.size}px`);
  el.setAttribute('aria-label', b.label);
  const icon = document.createElement('span');
  icon.className = 'icon';
  icon.innerHTML = ICONS[b.id];
  el.append(icon);
  return el;
}

/**
 * Touch input on `root` (Runenmark): one finger on the floating joystick (left half), others holding the
 * attack (the big button, or anywhere on the right half) or pressing the ability buttons, all at once.
 * Buttons fire on touch-down. The buttons are rendered once into `#controls`.
 */
export function mountTouchControls(root: HTMLElement, buttons: PadButton[]): InputSource {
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
  const pad = document.createElement('div');
  pad.className = 'pad';
  for (const b of buttons) pad.append(makeButton(b));
  layer.append(pad);
  root.append(layer);
  /** Runenmark's pad scale: 1 on a phone in landscape (390-440 px tall), down to 0.68 on shorter screens. */
  const scalePad = (): void => pad.style.setProperty('--ps', String(Math.min(1, Math.max(0.68, (window.innerHeight - 146) / 238))));
  scalePad();
  window.addEventListener('resize', scalePad);

  const stick = new Joystick();
  const tracks = new Map<number, Track>();
  let stickPointer: number | null = null;
  let pressed: AbilityId[] = [];
  /** An attack touch began since the last read (a tap shorter than a frame still swings). */
  let attackTapped = false;

  const buttonAt = (e: PointerEvent): HTMLElement | null => (e.target as Element | null)?.closest?.('.pad-btn') ?? null;
  const attackHeld = (): boolean => {
    for (const t of tracks.values()) if (t.role === 'attack') return true;
    return false;
  };
  const drawAttack = (): void => {
    const btn = pad.querySelector<HTMLElement>('[data-ability="attack"]');
    if (!btn) return;
    if (attackHeld()) btn.dataset.down = '';
    else delete btn.dataset.down;
  };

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
    drawAttack();
  }

  const onDown = (e: PointerEvent): void => {
    if (tracks.has(e.pointerId)) return;
    const button = buttonAt(e);
    if (button) {
      e.preventDefault();
      const id = button.dataset.ability as PadButton['id'];
      if (id === 'attack') {
        tracks.set(e.pointerId, { role: 'attack' });
        attackTapped = true;
      } else {
        tracks.set(e.pointerId, { role: 'button', button });
        button.dataset.down = '';
        pressed.push(id);
      }
    } else if (e.clientX < root.getBoundingClientRect().width * JOYSTICK_ZONE) {
      if (stickPointer !== null) return;
      stickPointer = e.pointerId;
      tracks.set(e.pointerId, { role: 'joystick' });
      stick.start(e.clientX, e.clientY);
      drawStick();
    } else {
      tracks.set(e.pointerId, { role: 'attack' });
      attackTapped = true;
    }
    drawAttack();
    try {
      root.setPointerCapture(e.pointerId);
    } catch {
      /* synthetic or already-gone pointer: events still reach the root */
    }
  };
  const onMove = (e: PointerEvent): void => {
    const t = tracks.get(e.pointerId);
    if (t?.role !== 'joystick') return;
    stick.move(e.clientX, e.clientY);
    drawStick();
  };
  const onUp = (e: PointerEvent): void => release(e.pointerId);
  const stop = (e: Event): void => e.preventDefault();
  /** The page lost focus or went to the background: no pointer event may arrive for the fingers, so let go of everything. */
  function releaseAll(): void {
    for (const id of [...tracks.keys()]) release(id);
    stick.end();
    stickPointer = null;
    drawStick();
    pressed = [];
    attackTapped = false;
  }
  const onBlur = (): void => releaseAll();
  const onVisibility = (): void => {
    if (document.visibilityState === 'hidden') releaseAll();
  };

  root.addEventListener('pointerdown', onDown);
  root.addEventListener('pointermove', onMove);
  root.addEventListener('pointerup', onUp);
  root.addEventListener('pointercancel', onUp);
  root.addEventListener('lostpointercapture', onUp);
  root.addEventListener('contextmenu', stop);
  root.addEventListener('dblclick', stop);
  document.addEventListener('gesturestart', stop);
  window.addEventListener('blur', onBlur);
  document.addEventListener('visibilitychange', onVisibility);
  document.addEventListener('gesturechange', stop);

  return {
    read(): InputFrame {
      const frame: InputFrame = { move: stick.value, attack: attackHeld() || attackTapped, pressed };
      pressed = [];
      attackTapped = false;
      return frame;
    },
    dispose(): void {
      root.removeEventListener('pointerdown', onDown);
      root.removeEventListener('pointermove', onMove);
      root.removeEventListener('pointerup', onUp);
      root.removeEventListener('pointercancel', onUp);
      root.removeEventListener('lostpointercapture', onUp);
      root.removeEventListener('contextmenu', stop);
      root.removeEventListener('dblclick', stop);
      document.removeEventListener('gesturestart', stop);
      window.removeEventListener('blur', onBlur);
      document.removeEventListener('visibilitychange', onVisibility);
      document.removeEventListener('gesturechange', stop);
      window.removeEventListener('resize', scalePad);
      stick.end();
      tracks.clear();
      layer.remove();
    },
  };
}

/** The Dämonenjägerin's pad: attack (builds Zorn), Schattensprung, Klingenwirbel, the Zorngleve (spends Zorn),
 *  Dämonengestalt, potion. */
export const DEFAULT_BUTTONS: PadButton[] = [
  { id: 'attack', label: 'Glevenhieb' },
  { id: 'dash', label: 'Schattensprung' },
  { id: 'whirl', label: 'Klingenwirbel' },
  { id: 'glaive', label: 'Zorngleve' },
  { id: 'demon', label: 'Dämonengestalt' },
  { id: 'potion', label: 'Heiltrank' },
];
