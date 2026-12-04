/** A point in world space (m). */
export interface Vec3 {
  x: number;
  y: number;
  z: number;
}
/** Maps a world point to CSS px on screen, or null when it is behind the camera / off the view. */
export type Project = (p: Vec3) => { x: number; y: number } | null;

export type FloatKind = 'dealt' | 'crit' | 'minor' | 'taken' | 'heal';

/** At most this many numbers are alive; a new one beyond it removes the oldest. */
export const FLOAT_MAX = 24;
/** Seconds a number lives. */
export const FLOAT_LIFE = 0.9;
/** CSS px a number rises over its life. */
export const FLOAT_RISE = 40;
/** Another entity's number born within this many seconds is avoided on screen (`spawn` with `project`). */
export const NUDGE_WINDOW = 0.3;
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

/** A crit pops in: it starts CRIT_POP times its size and settles within CRIT_POP_SECONDS. */
export const CRIT_POP = 1.7;
export const CRIT_POP_SECONDS = 0.16;

/** Size factor of a number of `kind` born `age` seconds ago (1 for everything but a young crit). */
export function floatScale(kind: FloatKind, age: number): number {
  if (kind !== 'crit' || !(age < CRIT_POP_SECONDS)) return 1;
  const t = 1 - Math.max(0, age) / CRIT_POP_SECONDS;
  return 1 + (CRIT_POP - 1) * t * t;
}

/** The alive numbers, oldest first. No DOM: the view below draws it. */
export class FloatingTextPool {
  readonly items: FloatItem[] = [];

  /**
   * A lone number sits on its anchor (shifted `dx` px sideways). Every number rises by the same eased curve,
   * so a younger one catches up with an older one below it; a new number therefore starts as low as it can
   * (on its anchor, or a line above one of the live numbers it could meet) such that, over the whole time
   * both are alive, it never comes within FLOAT_LINE px of a live number of the same `key` or, with
   * `project`, of another entity's number born within NUDGE_WINDOW that it overlaps sideways on screen.
   */
  spawn(text: string, kind: FloatKind, at: Vec3, now: number, key = 0, project?: Project, dx = 0): void {
    if (this.items.length >= FLOAT_MAX) this.items.shift();
    // `project` may hand back one shared object: copy what it returns before calling it again
    const pp = project?.(at) ?? null;
    const p = pp ? { x: pp.x, y: pp.y } : null;
    const w = floatWidth(text);
    // Each live number it could meet, as its height (px) above the new anchor right now (`h`) and when it
    // dies (`end`), together with how high the new number will have risen by then (`rise`).
    const others: Array<{ h: number; end: number; rise: number }> = [];
    for (const o of this.items) {
      const age = now - o.born;
      if (age >= FLOAT_LIFE) continue;
      let base = 0;
      if (p) {
        const q = project!(o.at);
        if (!q) continue;
        if (o.key !== key && (age > NUDGE_WINDOW || Math.abs(q.x + o.dx - (p.x + dx)) >= (floatWidth(o.text) + w) / 2)) continue;
        base = p.y - q.y;
      } else if (o.key !== key) continue;
      others.push({ h: base + o.dy + floatingOffset(age), end: base + o.dy + FLOAT_RISE, rise: floatingOffset(FLOAT_LIFE - age) });
    }
    // The gap (older minus newer) only shrinks while both rise: clear at the start and at the older one's end
    // means clear throughout.
    const eps = 1e-6;
    const clear = (dy: number) => others.every((o) => o.h - dy <= eps - FLOAT_LINE || o.end - (dy + o.rise) >= FLOAT_LINE - eps);
    const candidates = [0, ...others.map((o) => o.h + FLOAT_LINE).filter((c) => c > 0)].sort((a, b) => a - b);
    // the highest candidate (a line above every number) is always clear
    const dy = candidates.find(clear) ?? candidates[candidates.length - 1];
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
      const scale = floatScale(it.kind, age);
      el.style.transform =
        `translate(${(p.x + it.dx).toFixed(1)}px, ${(p.y - it.dy - floatingOffset(age)).toFixed(1)}px) translate(-50%, -100%)` +
        (scale === 1 ? '' : ` scale(${scale.toFixed(3)})`);
      el.style.opacity = String(Math.min(1, (FLOAT_LIFE - age) / 0.3));
    }
  }

  dispose(): void {
    for (const el of this.els) el.remove();
  }
}
