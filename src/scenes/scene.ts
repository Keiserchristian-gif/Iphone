import type { BufferGeometry, Material, Object3D, PerspectiveCamera, Scene } from 'three';

/** What the frame loop needs of a scene; the look-dev scene and the game scene both are one. */
export interface GameScene {
  scene: Scene;
  camera: PerspectiveCamera;
  /** `dt`: real seconds since the last frame (clamped); `alpha`: simulation interpolation factor in [0, 1). */
  update(dt: number, alpha: number): void;
  resize(aspect: number): void;
  /** Frees what the scene created (geometries, materials, textures, render targets); the scene is unusable afterwards. */
  dispose(): void;
}

/** Disposes the geometries and materials of every mesh under `root` (textures stay with the materials' owners). */
export function disposeTree(root: Object3D): void {
  const geometries = new Set<BufferGeometry>();
  const materials = new Set<Material>();
  root.traverse((node) => {
    const mesh = node as Partial<{ geometry: BufferGeometry; material: Material | Material[] }>;
    if (mesh.geometry) geometries.add(mesh.geometry);
    if (mesh.material) for (const m of Array.isArray(mesh.material) ? mesh.material : [mesh.material]) materials.add(m);
  });
  geometries.forEach((g) => g.dispose());
  materials.forEach((m) => m.dispose());
}
