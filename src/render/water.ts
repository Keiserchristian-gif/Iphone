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

  // Soft light veins drifting over the glow from below, like caustics seen from above.
  const veins = smoothstep(0.45, 1.0, float(1).sub(ripple.add(fine.mul(0.5)).abs())).pow(2).mul(0.28);

  // Wavy sheen: a tilted micro-surface, brightest at grazing angles.
  const view = cameraPosition.sub(positionWorld).normalize();
  const tilt = vec3(ripple.mul(0.2).add(swell.mul(0.1)), 1, fine.mul(0.2).sub(swell.mul(0.1))).normalize();
  const facing = tilt.dot(view).clamp(0, 1);
  const fresnel = float(1).sub(facing).pow(4);
  const sheen = fresnel.mul(smoothstep(0.1, 0.9, fine.mul(0.5).add(0.5)).mul(0.7).add(0.3));

  const glow = new Color(TURQUOISE);
  const deep = vec3(glow.r, glow.g, glow.b);
  const pale = vec3(0.62, 1.0, 0.92);
  const depthGlow = smoothstep(0.0, 0.9, depth).mul(0.3).add(0.44).add(swell.mul(0.2));
  const shore = smoothstep(0.03, 0.34, depth).oneMinus().mul(smoothstep(-0.03, 0.03, depth));
  const body = deep.mul(depthGlow).add(mix(deep, pale, 0.4).mul(veins));
  const edge = mix(deep, pale, 0.3).mul(shore.mul(ripple.mul(0.25).add(1.0)).mul(1.15));
  const sky = vec3(0.45, 0.8, 0.95).mul(sheen).mul(0.6);

  const material = new MeshBasicNodeMaterial();
  material.colorNode = body.add(edge).add(sky);
  material.opacityNode = smoothstep(-0.04, 0.05, depth).mul(fresnel.mul(0.2).add(0.72));
  material.transparent = true;
  material.depthWrite = false;
  material.name = 'WaterAnimated';
  return material;
}
