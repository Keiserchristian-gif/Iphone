/**
 * Covers the game with a message that it cannot go on (lost graphics device, error while drawing).
 * Unlike the loading screen it can appear at any time.
 */
export function showFatal(root: HTMLElement, message: string): void {
  let el = document.getElementById('fatal');
  if (!el) {
    el = document.createElement('div');
    el.id = 'fatal';
    el.setAttribute('role', 'alert');
    root.appendChild(el);
  }
  el.textContent = message;
}
