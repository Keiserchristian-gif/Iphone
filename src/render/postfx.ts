import type { Camera, Object3D, Scene } from 'three';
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

/** Multisampling of the scene pass, the only place where geometry edges are drawn. */
const SCENE_SAMPLES = 4;

export interface PostFx {
  render(): void;
  /**
   * Compiles every shader of the scene and the pipeline and uploads the textures, so nothing is
   * left to compile when an object first comes into view. Call behind the loading screen.
   */
  prewarm(): Promise<void>;
  dispose(): void;
}

/**
 * The whole image pipeline in one output pass: scene (HDR) + bloom from a half-resolution chain,
 * vignette, then the renderer's tone mapping (ACES) and colour space, and half a bit of dither
 * so the dark gradients of the cave do not band.
 */
export function createPostFx(renderer: WebGPURenderer, scene: Scene, camera: Camera, o: PostFxOptions = {}): PostFx {
  const scenePass = pass(scene, camera, { samples: SCENE_SAMPLES });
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

  const prewarm = async (): Promise<void> => {
    // Compile off the main thread where the backend can, against the target the scene is drawn into.
    const target = scenePass.renderTarget;
    target.samples = SCENE_SAMPLES;
    const previous = renderer.getRenderTarget();
    renderer.setRenderTarget(target);
    try {
      await renderer.compileAsync(scene, camera);
    } finally {
      renderer.setRenderTarget(previous);
    }
    // One real frame with culling off catches what is left: the post passes and texture uploads.
    const culled: Object3D[] = [];
    scene.traverse((o) => {
      if (o.frustumCulled) {
        o.frustumCulled = false;
        culled.push(o);
      }
    });
    try {
      pipeline.render();
    } finally {
      for (const o of culled) o.frustumCulled = true;
    }
  };

  return {
    render: () => pipeline.render(),
    prewarm,
    dispose: () => pipeline.dispose(),
  };
}
