import { BoxGeometry, Group, Mesh, MeshStandardMaterial } from 'three';
import type { GLTF } from 'three/addons/loaders/GLTFLoader.js';
import type { WebGPURenderer } from 'three/webgpu';
import { describe, expect, it } from 'vitest';
import { prepareAssets } from '../../src/scenes/grottoWorld';

function fakeGltf(): GLTF {
  const scene = new Group();
  scene.add(new Mesh(new BoxGeometry(), new MeshStandardMaterial({ name: 'Plain' })));
  return { scene, animations: [] } as unknown as GLTF;
}
const renderer = { library: { fromMaterial: (m: unknown) => m }, getMaxAnisotropy: () => 1 } as unknown as WebGPURenderer;

describe('prepareAssets', () => {
  it('prepares each file once and refuses a second pass over the same map', () => {
    const assets = new Map([['grotto.glb', fakeGltf()], ['hero.glb', fakeGltf()]]);
    const prepared = prepareAssets(assets, renderer, 'grotto.glb');
    expect(prepared.grotto).toBe(assets.get('grotto.glb'));
    expect(prepared.figures.get('hero.glb')).toBe(assets.get('hero.glb'));
    expect(() => prepareAssets(assets, renderer, 'grotto.glb')).toThrow('Assets already prepared');
  });

  it('needs the grotto among the files', () => {
    expect(() => prepareAssets(new Map([['hero.glb', fakeGltf()]]), renderer, 'grotto.glb')).toThrow(/grotto\.glb/);
  });
});
