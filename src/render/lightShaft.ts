import { AdditiveBlending, CylinderGeometry, DoubleSide, Group, Mesh, PlaneGeometry, Quaternion, Vector3 } from 'three';
import { MeshBasicNodeMaterial, SpriteNodeMaterial, type UniformNode } from 'three/webgpu';
import {
  cameraPosition,
  float,
  hash,
  instanceIndex,
  mx_noise_float,
  normalView,
  positionView,
  positionWorld,
  smoothstep,
  uv,
  vec2,
  vec3,
} from 'three/tsl';

/** Cool daylight falling through the chimney (a lighter shade of ice blue #9FD3FF). */
const SHAFT_COLOR = vec3(0.66, 0.84, 1.0);
const DUST_COUNT = 140;

export interface LightShaftOptions {
  /** World position of the opening in the ceiling. */
  top: Vector3;
  /** Unit vector along the light. */
  direction: Vector3;
  /** Distance from the opening to the floor. */
  length: number;
  radiusTop?: number;
  radiusBottom?: number;
  /** Peak brightness of the beam (linear, added to the image). */
  intensity?: number;
}

/**
 * Light shaft: an additive cone that is soft towards its silhouette and fades out towards the floor,
 * with slowly drifting streaks, plus dust motes floating inside it. Purely a look; it lights nothing.
 */
export function createLightShaft(time: UniformNode<'float', number>, o: LightShaftOptions): Group {
  const radiusTop = o.radiusTop ?? 1.1;
  const radiusBottom = o.radiusBottom ?? 3.4;
  const intensity = o.intensity ?? 0.26;

  // Local frame: origin at the opening, light travels along -y.
  const group = new Group();
  group.name = 'LightShaftFx';
  group.position.copy(o.top);
  group.quaternion.copy(new Quaternion().setFromUnitVectors(new Vector3(0, -1, 0), o.direction));

  const cone = new CylinderGeometry(radiusTop, radiusBottom, o.length, 40, 1, true);
  cone.translate(0, -o.length / 2, 0);

  const along = uv().y; // 1 at the opening, 0 at the floor
  const streaks = mx_noise_float(vec3(uv().x.mul(26), along.mul(1.4).sub(time.mul(0.015)), time.mul(0.04)))
    .mul(0.3)
    .add(mx_noise_float(vec2(uv().x.mul(9).add(time.mul(0.008)), 3.7)).mul(0.3))
    .add(0.62);
  // Thick in the middle of the beam, thin at its outline (where the view ray grazes the cone).
  const rim = normalView.dot(positionView.normalize()).abs().pow(2.4);
  const fall = smoothstep(0.0, 0.3, along).mul(along.mul(0.75).add(0.25));
  const nearFade = smoothstep(0.6, 3.5, cameraPosition.sub(positionWorld).length());

  const beam = new MeshBasicNodeMaterial();
  beam.colorNode = SHAFT_COLOR.mul(float(intensity)).mul(streaks).mul(rim).mul(fall).mul(nearFade);
  beam.blending = AdditiveBlending;
  beam.transparent = true;
  beam.depthWrite = false;
  beam.side = DoubleSide;
  beam.fog = false;
  const beamMesh = new Mesh(cone, beam);
  beamMesh.name = 'LightShaftBeam';
  beamMesh.renderOrder = 5;
  group.add(beamMesh);

  // Dust: every mote's path is a pure function of its index and the time (nothing to simulate).
  const id = float(instanceIndex);
  const fallSpeed = hash(id.add(11.3)).mul(0.035).add(0.015);
  const drop = hash(id.add(3.1)).add(time.mul(fallSpeed).div(o.length)).fract(); // 0 opening .. 1 floor
  const radius = float(radiusTop).add(drop.mul(radiusBottom - radiusTop)).mul(hash(id.add(7.7)).sqrt()).mul(0.92);
  const angle = hash(id.add(1.9)).mul(Math.PI * 2).add(time.mul(hash(id.add(5.3)).sub(0.5)).mul(0.12));
  const sway = vec3(
    time.mul(0.31).add(id).sin().mul(0.07),
    time.mul(0.23).add(id.mul(1.7)).sin().mul(0.05),
    time.mul(0.27).add(id.mul(2.3)).cos().mul(0.07),
  );
  const twinkle = time.mul(hash(id.add(9.9)).mul(1.2).add(0.4)).add(id.mul(4.1)).sin().mul(0.45).add(0.55);
  const edgeFade = smoothstep(0.0, 0.08, drop).mul(smoothstep(0.8, 1.0, drop).oneMinus());
  const disc = smoothstep(0.1, 0.5, uv().sub(0.5).length()).oneMinus();

  const dust = new SpriteNodeMaterial();
  dust.positionNode = vec3(angle.cos().mul(radius), drop.mul(-o.length), angle.sin().mul(radius)).add(sway);
  dust.scaleNode = hash(id.add(13.7)).mul(0.035).add(0.02);
  dust.colorNode = SHAFT_COLOR.mul(disc).mul(twinkle).mul(edgeFade).mul(0.55);
  dust.blending = AdditiveBlending;
  dust.depthWrite = false;
  dust.fog = false;
  const motes = new Mesh(new PlaneGeometry(1, 1), dust);
  motes.name = 'LightShaftDust';
  motes.count = DUST_COUNT;
  motes.frustumCulled = false;
  motes.renderOrder = 6;
  group.add(motes);

  return group;
}
