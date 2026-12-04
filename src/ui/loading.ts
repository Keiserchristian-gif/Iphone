export interface LoadingScreen {
  /** Overall load progress, 0..1. */
  progress(p: number): void;
  /** Fades the screen out and removes it. */
  done(): void;
  /** Replaces the progress bar by an error message naming the file. */
  error(file: string): void;
}

/** Full-screen loading indicator with a progress bar; doubles as the place for load errors. */
export function mountLoading(root: HTMLElement): LoadingScreen {
  const el = document.createElement('div');
  el.id = 'loading';
  el.setAttribute('role', 'status');
  const title = document.createElement('p');
  title.className = 'loading-title';
  title.textContent = 'Echo der Tiefe';
  const bar = document.createElement('div');
  bar.className = 'loading-bar';
  const fill = document.createElement('div');
  fill.className = 'loading-fill';
  bar.appendChild(fill);
  const text = document.createElement('p');
  text.className = 'loading-text';
  text.textContent = 'Lade Grotte … 0 %';
  el.append(title, bar, text);
  root.appendChild(el);

  return {
    progress(p: number): void {
      const pct = Math.round(Math.min(1, Math.max(0, p)) * 100);
      fill.style.transform = `scaleX(${pct / 100})`;
      text.textContent = `Lade Grotte … ${pct} %`;
    },
    done(): void {
      el.classList.add('loading-done');
      window.setTimeout(() => el.remove(), 600);
    },
    error(file: string): void {
      el.setAttribute('role', 'alert');
      el.classList.add('loading-error');
      bar.remove();
      text.textContent = `Grafik konnte nicht geladen werden: ${file}`;
    },
  };
}
