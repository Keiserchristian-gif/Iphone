export interface Vec3 {
  x: number;
  y: number;
  z: number;
}

/** Height of the point the camera looks at, above the hero's feet (shoulder height). */
const SHOULDER_HEIGHT = 1.6;

/**
 * Third-person camera behind the hero. `yaw` 0 puts the camera on the +z side of the target (a hero
 * walking towards -z is seen from behind); positive yaw swings it towards +x. `pitch` is the downward
 * tilt of the boom: it shortens the ground distance to `distance * cos(pitch)`.
 */
export function cameraPose(
  target: Vec3,
  yaw: number,
  o: { distance?: number; height?: number; pitch?: number } = {},
): { position: Vec3; lookAt: Vec3 } {
  const distance = o.distance ?? 6;
  const height = o.height ?? 2.6;
  const pitch = o.pitch ?? -0.28;
  const ground = distance * Math.cos(pitch);
  return {
    position: {
      x: target.x + Math.sin(yaw) * ground,
      y: target.y + height,
      z: target.z + Math.cos(yaw) * ground,
    },
    lookAt: { x: target.x, y: target.y + SHOULDER_HEIGHT, z: target.z },
  };
}
