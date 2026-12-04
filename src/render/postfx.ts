import type { Camera, Scene } from 'three';
import { RenderPipeline, type WebGPURenderer } from 'three/webgpu';
import { float, interleavedGradientNoise, pass, renderOutput, screenCoordinate, screenUV, smoothstep, vec2, vec4 } from 'three/tsl';
import { bloom } from 'three/addons/tsl/display/BloomNode.js';

export interface PostFxOptions {
  /** Linear scene luminance above which a pixel blooms; lit surfaces must stay below it. */
  bloomThreshold?: number;
  bloomStrength?: number;
  bloomRadius?: number;
  /** Brightness left in the far corners, 0..1. */
  vignetteFloor?: number;
}

export interface PostFx {
  render(): void;
  dispose(): void;
}

/**
 * The whole image pipeline in one output pass: scene (HDR) + bloom from a half-resolution chain,
 * vignette, then the renderer's tone mapping (ACES) and colour space, and half a bit of dither
 * so the dark gradients of the cave do not band.
 */
export function createPostFx(renderer: WebGPURenderer, scene: Scene, camera: Camera, o: PostFxOptions = {}): PostFx {
  const scenePass = pass(scene, camera);
  const color = scenePass.getTextureNode('output');

  const glow = bloom(color, o.bloomStrength ?? 0.4, o.bloomRadius ?? 0.5, o.bloomThreshold ?? 1.0);
  glow.setResolutionScale(0.5);

  const fromCentre = screenUV.sub(0.5).mul(vec2(1.0, 0.82)).length();
  const floor = o.vignetteFloor ?? 0.3;
  const vignette = smoothstep(0.22, 0.72, fromCentre).oneMinus().mul(1 - floor).add(floor);

  const graded = renderOutput(vec4(color.rgb.add(glow.rgb).mul(vignette), 1));
  const dither = interleavedGradientNoise(screenCoordinate).sub(0.5).div(255);
  const pipeline = new RenderPipeline(renderer, vec4(graded.rgb.add(dither), float(1)));
  pipeline.outputColorTransform = false; // renderOutput above already tone-maps and encodes

  return {
    render: () => pipeline.render(),
    dispose: () => pipeline.dispose(),
  };
}
