import { GLTFLoader, type GLTF } from 'three/addons/loaders/GLTFLoader.js';
import { MeshoptDecoder } from 'three/addons/libs/meshopt_decoder.module.js';

/** A model file could not be fetched or parsed. `file` is the bare file name for user-facing messages. */
export class AssetLoadError extends Error {
  readonly file: string;

  constructor(
    readonly url: string,
    cause?: unknown,
  ) {
    super(`Failed to load ${url}`, { cause });
    this.name = 'AssetLoadError';
    this.file = url.split('/').pop() ?? url;
  }
}

/** The part of GLTFLoader that loadAssets uses (lets tests supply a fake). */
export interface GltfSource {
  load(
    url: string,
    onLoad: (gltf: GLTF) => void,
    onProgress: (e: { lengthComputable: boolean; loaded: number; total: number }) => void,
    onError: (err: unknown) => void,
  ): void;
}

function meshoptLoader(): GltfSource {
  return new GLTFLoader().setMeshoptDecoder(MeshoptDecoder);
}

/** Loads all GLBs in parallel. `onProgress` receives the overall fraction 0..1 and never goes backwards. */
export async function loadAssets(
  urls: string[],
  onProgress: (p: number) => void,
  source: GltfSource = meshoptLoader(),
): Promise<Map<string, GLTF>> {
  const fractions = urls.map(() => 0);
  let reported = 0;
  const report = (): void => {
    const p = fractions.reduce((sum, f) => sum + f, 0) / Math.max(1, urls.length);
    if (p > reported) {
      reported = p;
      onProgress(p);
    }
  };
  const files = await Promise.all(
    urls.map(
      (url, i) =>
        new Promise<GLTF>((resolve, reject) => {
          source.load(
            url,
            (gltf) => {
              fractions[i] = 1;
              report();
              resolve(gltf);
            },
            (e) => {
              // Keep a little back for parsing, so the bar only fills when the file is usable.
              if (e.lengthComputable && e.total > 0) fractions[i] = Math.max(fractions[i], (e.loaded / e.total) * 0.9);
              report();
            },
            (err) => reject(new AssetLoadError(url, err)),
          );
        }),
    ),
  );
  return new Map(urls.map((url, i) => [url, files[i]]));
}
