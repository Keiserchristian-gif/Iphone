/**
 * The models are imported through the bundler, so their file names carry a content hash and can be
 * cached for good: a changed model gets a new URL.
 */
const hashed = import.meta.glob<string>('./models/*.glb', { query: '?url', import: 'default', eager: true });

/** URL of `name.glb`. A name that was not bundled gives a URL that does not exist (the loader reports it). */
export function modelUrl(name: string): string {
  return hashed[`./models/${name}.glb`] ?? `models/${name}.glb`;
}

/** Whether `name.glb` was bundled. */
export function hasModel(name: string): boolean {
  return `./models/${name}.glb` in hashed;
}
