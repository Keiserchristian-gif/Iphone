import { Color, type Material, type Mesh, type MeshStandardMaterial, type Object3D } from 'three';

/**
 * The Abgrundkrabbe's look on the crab figure: a near-black abyssal shell, a dark belly and a much stronger
 * fel-green/cyan glow. The figure's materials are replaced by copies (made once per source material and
 * shared by every boss), so normal crabs keep theirs. The copies keep the figure shading (ambient light,
 * hit flash): node materials copy their nodes, and those read `color` / `emissive` of the copy.
 */
const SHELL = new Color(0.07, 0.055, 0.1);
const BELLY = new Color(0.2, 0.17, 0.21);
const GLOW = new Color(0.32, 1, 0.72);
const GLOW_INTENSITY = 5.5;

const copies = new WeakMap<Material, Material>();

function bossMaterial(source: Material): Material {
  let copy = copies.get(source);
  if (copy) return copy;
  const m = source.clone() as MeshStandardMaterial;
  m.name = `${source.name}Abyss`;
  if (source.name === 'CrabShell') {
    m.color.copy(SHELL);
    m.roughness = 0.14; // wet chitin catches the hero's light
  } else if (source.name === 'CrabBelly') {
    m.color.copy(BELLY);
  } else if (source.name === 'CrabGlow') {
    m.emissive.copy(GLOW);
    m.emissiveIntensity = GLOW_INTENSITY;
  }
  copy = m;
  copies.set(source, copy);
  return copy;
}

/** Puts the boss materials on every mesh under `root` (a clone of the crab figure). */
export function applyBossLook(root: Object3D): void {
  root.traverse((node) => {
    const mesh = node as Mesh;
    if (!mesh.isMesh) return;
    mesh.material = Array.isArray(mesh.material) ? mesh.material.map(bossMaterial) : bossMaterial(mesh.material);
  });
}
