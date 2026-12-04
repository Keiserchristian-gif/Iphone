import { describe, expect, it } from 'vitest';
import type { GLTF } from 'three/addons/loaders/GLTFLoader.js';
import { AssetLoadError, loadAssets, type GltfSource } from '../../src/assets/load';

const gltf = (name: string): GLTF => ({ name }) as unknown as GLTF;

describe('loadAssets', () => {
  it('returns every file by URL and reports rising progress up to 1', async () => {
    const source: GltfSource = {
      load(url, onLoad, onProgress) {
        onProgress({ lengthComputable: true, loaded: 50, total: 100 });
        onLoad(gltf(url));
      },
    };
    const seen: number[] = [];
    const assets = await loadAssets(['a.glb', 'b.glb'], (p) => seen.push(p), source);
    expect([...assets.keys()]).toEqual(['a.glb', 'b.glb']);
    expect(assets.get('b.glb')).toEqual({ name: 'b.glb' });
    expect(seen.at(-1)).toBe(1);
    expect([...seen].sort((x, y) => x - y)).toEqual(seen);
  });

  it('throws AssetLoadError naming the failing URL', async () => {
    const source: GltfSource = {
      load(url, onLoad, _onProgress, onError) {
        if (url.includes('missing')) onError(new Error('404'));
        else onLoad(gltf(url));
      },
    };
    const failure = loadAssets(['a.glb', 'assets/missing.glb'], () => {}, source);
    await expect(failure).rejects.toBeInstanceOf(AssetLoadError);
    await expect(failure).rejects.toMatchObject({ url: 'assets/missing.glb', file: 'missing.glb' });
  });
});
