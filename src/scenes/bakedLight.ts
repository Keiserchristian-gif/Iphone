import { Color, Vector2, Vector3, type Mesh, type MeshStandardMaterial, type Object3D, type Texture } from 'three';
import { IrradianceNode, type MeshStandardNodeMaterial, type Node, type WebGPURenderer } from 'three/webgpu';
import { diffuseColor, luminance, materialEmissive, materialLightMap, metalness, normalWorld, uniform } from 'three/tsl';

/** Light map texels hold the radiance of a white diffuse surface divided by 4 (see build_grotto_lookdev.py). */
const LIGHTMAP_RANGE = 4;
/** three multiplies light-map irradiance by albedo / PI, hence the PI. */
const LIGHTMAP_INTENSITY = Math.PI * LIGHTMAP_RANGE;

/**
 * The bake leaves the sand under the light shaft several stops above everything else. Radiance (in
 * units of the white-surface radiance, 0..4) passes unchanged up to KNEE_START and then bends towards
 * KNEE_MAX, so the hot spot keeps its shape and texture instead of burning out and blooming.
 */
const KNEE_START = 0.5;
const KNEE_MAX = 1.1;

function tamedRadiance(radiance: number): number {
  if (radiance <= KNEE_START) return radiance;
  const span = KNEE_MAX - KNEE_START;
  return KNEE_START + span * (1 - Math.exp(-(radiance - KNEE_START) / span));
}

/** The same curve as `tamedRadiance`, applied to the light-map irradiance in the shader (hue kept). */
function tamedLightMap(): Node<'vec3'> {
  const radiance = luminance(materialLightMap).div(Math.PI);
  const span = KNEE_MAX - KNEE_START;
  const bent = radiance.sub(KNEE_START).div(span).negate().exp().oneMinus().mul(span).add(KNEE_START);
  const tamed = radiance.greaterThan(KNEE_START).select(bent, radiance);
  return materialLightMap.mul(tamed.div(radiance.max(1e-4)));
}

/**
 * Turns the baked light of the cave on. The GLB parks it in the emissive slot of every static
 * material (second UV set); here it becomes the light map, so it is multiplied by the surface
 * colour, and real-time lights and the environment still add gloss on top.
 * Returns the material to use instead of `source`.
 */
export function bakedMaterial(
  renderer: WebGPURenderer,
  source: MeshStandardMaterial,
  environment: Texture,
  environmentIntensity: number,
): MeshStandardNodeMaterial {
  const material = renderer.library.fromMaterial(source) as MeshStandardNodeMaterial;
  material.lightMap = source.emissiveMap; // same Texture object: UV channel 1 and its transform stay
  material.lightMapIntensity = LIGHTMAP_INTENSITY;
  material.emissiveMap = null;
  material.emissive = new Color(0x000000);
  material.envMap = environment;
  material.envMapIntensity = environmentIntensity;
  material.setupLightMap = () => new IrradianceNode(tamedLightMap());
  return material;
}

/**
 * Baked light as the figures see it: the light-map colour on the floor under a point. Figures are not
 * in the bake, so this is what ties them to the place they stand in (cool in the shaft, turquoise by
 * the pools, warm by the torches, dark in between).
 */
export class LightProbe {
  private constructor(
    private readonly lightMap: Texture,
    private readonly pixels: Uint8ClampedArray,
    private readonly size: number,
    private readonly floors: Array<{ positions: Float32Array; index: ArrayLike<number>; mesh: Mesh }>,
  ) {}

  /** `floorMeshes` must carry the light-map UVs in `uv1`; their world matrices must be current. */
  static fromLightMap(lightMap: Texture, floorMeshes: Mesh[]): LightProbe {
    const size = 256; // about 0.2 m per pixel on the floor: enough, and it pre-blurs the map
    const canvas = document.createElement('canvas');
    canvas.width = canvas.height = size;
    const context = canvas.getContext('2d', { willReadFrequently: true });
    if (!context) throw new Error('2D canvas is not available');
    context.drawImage(lightMap.image as CanvasImageSource, 0, 0, size, size);
    const pixels = context.getImageData(0, 0, size, size).data;
    lightMap.updateMatrix();

    const v = new Vector3();
    const floors = floorMeshes.map((mesh) => {
      const attribute = mesh.geometry.getAttribute('position');
      const positions = new Float32Array(attribute.count * 3);
      for (let i = 0; i < attribute.count; i++) {
        v.fromBufferAttribute(attribute, i).applyMatrix4(mesh.matrixWorld);
        positions.set([v.x, v.y, v.z], i * 3);
      }
      const index = mesh.geometry.index?.array ?? Array.from({ length: attribute.count }, (_, i) => i);
      return { positions, index, mesh };
    });
    return new LightProbe(lightMap, pixels, size, floors);
  }

  /** Light-map UV of the floor point below/above (x, z), or null off the floor. */
  private uvAt(x: number, z: number): Vector2 | null {
    for (const { positions, index, mesh } of this.floors) {
      const uv1 = mesh.geometry.getAttribute('uv1');
      for (let t = 0; t < index.length; t += 3) {
        const a = index[t], b = index[t + 1], c = index[t + 2];
        const ax = positions[a * 3], az = positions[a * 3 + 2];
        const bx = positions[b * 3], bz = positions[b * 3 + 2];
        const cx = positions[c * 3], cz = positions[c * 3 + 2];
        const det = (bz - cz) * (ax - cx) + (cx - bx) * (az - cz);
        if (Math.abs(det) < 1e-9) continue;
        const wa = ((bz - cz) * (x - cx) + (cx - bx) * (z - cz)) / det;
        const wb = ((cz - az) * (x - cx) + (ax - cx) * (z - cz)) / det;
        const wc = 1 - wa - wb;
        if (wa < 0 || wb < 0 || wc < 0) continue;
        return new Vector2(
          wa * uv1.getX(a) + wb * uv1.getX(b) + wc * uv1.getX(c),
          wa * uv1.getY(a) + wb * uv1.getY(b) + wc * uv1.getY(c),
        );
      }
    }
    return null;
  }

  /** Radiance a white diffuse surface would show around (x, z): mean over a disc of `radius` metres. */
  sample(x: number, z: number, radius = 0.5): Color {
    const sum = new Color(0, 0, 0);
    const texel = new Color();
    let taps = 0;
    for (const [dx, dz] of [[0, 0], [1, 0], [-1, 0], [0, 1], [0, -1], [0.7, 0.7], [-0.7, 0.7], [0.7, -0.7], [-0.7, -0.7]]) {
      const uv = this.uvAt(x + dx * radius, z + dz * radius);
      if (!uv) continue;
      this.lightMap.transformUv(uv);
      const px = Math.min(this.size - 1, Math.max(0, Math.floor(uv.x * this.size)));
      const py = Math.min(this.size - 1, Math.max(0, Math.floor(uv.y * this.size)));
      const i = (py * this.size + px) * 4;
      texel.setRGB(this.pixels[i] / 255, this.pixels[i + 1] / 255, this.pixels[i + 2] / 255).convertSRGBToLinear();
      sum.add(texel);
      taps++;
    }
    if (taps === 0) return sum;
    sum.multiplyScalar(LIGHTMAP_RANGE / taps);
    const radiance = 0.2126 * sum.r + 0.7152 * sum.g + 0.0722 * sum.b;
    return radiance > 0 ? sum.multiplyScalar(tamedRadiance(radiance) / radiance) : sum;
  }
}

/** Key of the per-mesh ambient colour in `Object3D.userData` (see `setAmbient`). */
const AMBIENT_KEY = 'ambient';
const NO_AMBIENT = new Vector3(0, 0, 0);

/** Gives every mesh under `root` the ambient light (linear RGB) that `ambientMaterial` shades with. */
export function setAmbient(root: Object3D, ambient: Color): void {
  const rgb = new Vector3(ambient.r, ambient.g, ambient.b);
  root.traverse((node) => {
    if ((node as Mesh).isMesh) node.userData[AMBIENT_KEY] = rgb;
  });
}

/**
 * Figure material lit by its mesh's ambient colour on top of the real-time lights. The colour is a
 * per-object uniform, so all copies of a figure share one material (and one shader).
 */
export function ambientMaterial(
  renderer: WebGPURenderer,
  source: MeshStandardMaterial,
  strength: number,
): MeshStandardNodeMaterial {
  const material = renderer.library.fromMaterial(source) as MeshStandardNodeMaterial;
  const ambient = uniform(new Vector3()).onObjectUpdate(
    ({ object }) => (object?.userData[AMBIENT_KEY] as Vector3 | undefined) ?? NO_AMBIENT,
  );
  // Most of the baked light arrives from above or bounces off the floor: favour up-facing surfaces a little.
  const facing = normalWorld.y.mul(0.4).add(0.6);
  // Metal mirrors its surroundings (environment map) rather than scattering them.
  const scatter = metalness.mul(0.6).oneMinus();
  material.emissiveNode = materialEmissive.add(diffuseColor.rgb.mul(ambient).mul(facing).mul(scatter).mul(strength));
  return material;
}
