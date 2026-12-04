/** A point in world space (m). */
export interface Vec3 {
  x: number;
  y: number;
  z: number;
}
/** Maps a world point to CSS px on screen, or null when it is behind the camera / off the view. */
export type Project = (p: Vec3) => { x: number; y: number } | null;

export type FloatKind = 'dealt' | 'taken' | 'heal';

/** At most this many numbers are alive; a new one beyond it removes the oldest. */
export const FLOAT_MAX = 24;
/** Seconds a number lives. */
export const FLOAT_LIFE = 0.9;
/** CSS px a number rises over its life. */
export const FLOAT_RISE = 40;
/** Numbers of one entity closer in time than this (s) are stacked. */
export const STACK_WINDOW = 0.3;
/** Vertical room (px) one number takes; the text is 17 px high. */
export const FLOAT_LINE = 20;
/** Rough width (px) of one character of a number's text (17 px Inter, bold). */
const CHAR_WIDTH = 10;

/** Rough on-screen width (px) of a number's text. */
export const floatWidth = (text: string): number => text.length * CHAR_WIDTH + 6;

export interface FloatItem {
  text: string;
  kind: FloatKind;
  /** Anchor in world space, y relative to the ground under (x, z). */
  at: Vec3;
  born: number;
  /** Entity (or any id) the number belongs to; numbers sharing it stack. */
  key: number;
  /** Extra height (px) above the anchor so numbers born close together do not overlap. */
  dy: number;
  /** Sideways shift (px) from the anchor (the hero's own numbers sit beside him). */
  dx: number;
}

/** How far (px) a number born `age` seconds ago has risen. */
export function floatingOffset(age: number): number {
  const t = Math.min(1, Math.max(0, age / FLOAT_LIFE));
  return FLOAT_RISE * (1 - (1 - t) * (1 - t)); // eases out
}

/** The alive numbers, oldest first. No DOM: the view below draws it. */
export class FloatingTextPool {
  readonly items: FloatItem[] = [];

  /** A lone number sits on its anchor (shifted `dx` px sideways); one that follows another of the same `key`
   *  within STACK_WINDOW starts FLOAT_LINE px above the highest of those, so they never overlap (they all
   *  rise by the same curve). With `project`, numbers of other entities born within STACK_WINDOW are
   *  avoided on screen too: while the new one would overlap one of them, it moves a line above it. */
  spawn(text: string, kind: FloatKind, at: Vec3, now: number, key = 0, project?: Project, dx = 0): void {
    if (this.items.length >= FLOAT_MAX) this.items.shift();
    let dy = 0;
    for (const o of this.items) {
      if (o.key !== key || now - o.born > STACK_WINDOW) continue;
      dy = Math.max(dy, o.dy + floatingOffset(now - o.born) + FLOAT_LINE);
    }
    const p = project?.(at);
    if (p) {
      const px = p.x + dx, py = p.y, w = floatWidth(text);
      const others: Array<{ x: number; y: number; w: number }> = [];
      for (const o of this.items) {
        if (o.key === key || now - o.born > STACK_WINDOW) continue;
        const q = project!(o.at);
        if (q) others.push({ x: q.x + o.dx, y: q.y - o.dy - floatingOffset(now - o.born), w: floatWidth(o.text) });
      }
      // y is the bottom of a number (it is drawn above its point); each pass can only move it up
      for (let pass = 0; pass <= others.length; pass++) {
        const y = py - dy;
        const hit = others.find((o) => Math.abs(o.x - px) < (o.w + w) / 2 && Math.abs(o.y - y) < FLOAT_LINE);
        if (!hit) break;
        dy = py - (hit.y - FLOAT_LINE);
      }
    }
    this.items.push({ text, kind, at: { x: at.x, y: at.y, z: at.z }, born: now, key, dy, dx });
  }

  expire(now: number): void {
    let n = 0;
    while (n < this.items.length && now - this.items[n].born >= FLOAT_LIFE) n++;
    if (n > 0) this.items.splice(0, n);
  }

  clear(): void {
    this.items.length = 0;
  }
}

/** Draws a pool with a fixed set of 24 elements created up front. */
export class FloatingTextView {
  private readonly els: HTMLElement[] = [];

  constructor(parent: HTMLElement) {
    for (let i = 0; i < FLOAT_MAX; i++) {
      const el = document.createElement('div');
      el.className = 'hud-float';
      el.hidden = true;
      parent.append(el);
      this.els.push(el);
    }
  }

  render(pool: FloatingTextPool, now: number, project: Project): void {
    const items = pool.items;
    for (let i = 0; i < this.els.length; i++) {
      const el = this.els[i];
      const it = items[i];
      const p = it ? project(it.at) : null;
      if (!it || !p) {
        if (!el.hidden) el.hidden = true;
        continue;
      }
      if (el.hidden) el.hidden = false;
      if (el.dataset.born !== String(it.born) || el.textContent !== it.text || !el.classList.contains(it.kind)) {
        el.className = `hud-float ${it.kind}`;
        el.textContent = it.text;
        el.dataset.born = String(it.born);
      }
      const age = now - it.born;
      el.style.transform = `translate(${(p.x + it.dx).toFixed(1)}px, ${(p.y - it.dy - floatingOffset(age)).toFixed(1)}px) translate(-50%, -100%)`;
      el.style.opacity = String(Math.min(1, (FLOAT_LIFE - age) / 0.3));
    }
  }

  dispose(): void {
    for (const el of this.els) el.remove();
  }
}
