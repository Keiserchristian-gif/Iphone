import { Color, DataTexture, LinearFilter, RedFormat, UnsignedByteType } from 'three';
import { MeshBasicNodeMaterial, type UniformNode } from 'three/webgpu';
import {
  cameraPosition,
  float,
  mix,
  mx_noise_float,
  positionWorld,
  smoothstep,
  texture,
  vec2,
  vec3,
} from 'three/tsl';
import type { HeightField } from '../scenes/heightField';

export const TURQUOISE = '#3FD6C1';

/**
 * Glowing pool water for the `Pool_*` planes: turquoise light from below, slow ripples whose crests
 * catch a cool sheen, and a brighter band where the water meets the shore. The shore is found by
 * comparing the surface height with the floor height field, so one material serves every pool.
 */
export function createWaterMaterial(time: UniformNode<'float', number>, floor: HeightField): MeshBasicNodeMaterial {
  const bytes = floor.toBytes();
  const heights = new DataTexture(bytes.data, bytes.width, bytes.height, RedFormat, UnsignedByteType);
  heights.unpackAlignment = 1; // one byte per texel: rows of any width
  heights.magFilter = LinearFilter;
  heights.minFilter = LinearFilter;
  heights.needsUpdate = true;

  // Texel centres sit on the grid points.
  const gridUv = positionWorld.xz
    .sub(vec2(floor.originX, floor.originZ))
    .div(floor.cell)
    .add(0.5)
    .div(vec2(bytes.width, bytes.height));
  const floorY = texture(heights, gridUv).r.mul(bytes.max - bytes.min).add(bytes.min);
  const depth = positionWorld.y.sub(floorY);

  const p = positionWorld.xz;
  const swell = mx_noise_float(vec3(p.mul(0.45).add(vec2(time.mul(0.05), time.mul(-0.03))), time.mul(0.11)));
  const warp = vec2(swell, swell.negate()).mul(0.35);
  const ripple = mx_noise_float(vec3(p.mul(1.25).add(warp).add(vec2(time.mul(-0.07), time.mul(0.05))), time.mul(0.21)));
  const fine = mx_noise_float(vec3(p.mul(2.9).sub(warp).add(vec2(time.mul(0.04), time.mul(0.09))), time.mul(0.3)));

  // The surface as the eye meets it: a gently tilted micro-surface from the animated ripples.
  const view = cameraPosition.sub(positionWorld).normalize();
  const tilt = vec3(ripple.mul(0.3).add(swell.mul(0.12)), 1, fine.mul(0.3).sub(swell.mul(0.12))).normalize();
  const fresnel = float(1).sub(tilt.dot(view).clamp(0, 1)).pow(4);

  // Depth tint: the shallows are clear and show the lit floor, the middle is dark, saturated water.
  const glow = new Color(TURQUOISE);
  const turquoise = vec3(glow.r, glow.g, glow.b);
  const abyss = vec3(0.004, 0.07, 0.085);
  const pale = vec3(0.62, 1.0, 0.92);
  const deepness = smoothstep(0.05, 0.6, depth.add(swell.mul(0.1)));
  const body = mix(turquoise.mul(0.5), abyss, deepness);

  // Light from below: soft veins that drift over the bottom, strongest where the water is shallow.
  const veins = smoothstep(0.5, 1.0, float(1).sub(ripple.add(fine.mul(0.5)).abs())).pow(2);
  const caustics = mix(turquoise, pale, 0.35).mul(veins).mul(mix(float(0.5), float(0.1), deepness));

  // The shore glows: a bright band where the water runs out over the rock.
  const shore = smoothstep(0.02, 0.3, depth).oneMinus().mul(smoothstep(-0.03, 0.03, depth));
  const edge = mix(turquoise, pale, 0.3).mul(shore).mul(ripple.mul(0.3).add(1.15));

  // Moving highlights: the cool cave light mirrored at grazing angles, and glints on ripple crests.
  const crest = smoothstep(0.35, 0.8, ripple.add(fine.mul(0.6)));
  const mirror = vec3(0.22, 0.5, 0.58).mul(fresnel).mul(crest.mul(0.8).add(0.35));
  const glint = pale.mul(smoothstep(0.75, 1.0, crest).mul(fresnel.add(0.08)).mul(0.9));

  const material = new MeshBasicNodeMaterial();
  material.colorNode = body.add(caustics).add(edge).add(mirror).add(glint);
  // Clear in the shallows, nearly opaque in the middle and at grazing angles.
  const clarity = mix(float(0.38), float(0.93), deepness);
  material.opacityNode = smoothstep(-0.04, 0.05, depth).mul(clarity.add(fresnel.mul(0.5)).clamp(0, 0.96));
  material.transparent = true;
  material.depthWrite = false;
  material.name = 'WaterAnimated';
  material.addEventListener('dispose', () => heights.dispose()); // the height texture belongs to the material
  return material;
}
