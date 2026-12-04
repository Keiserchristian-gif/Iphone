/** Angle helpers shared by hero and enemy movement. Yaw: facing = (sin yaw, cos yaw) in (x, z). */

export function wrapPi(a: number): number {
  const t = (a + Math.PI) % (2 * Math.PI);
  return (t < 0 ? t + 2 * Math.PI : t) - Math.PI;
}

/** Yaw that faces from (x, z) offset (dx, dz). */
export function yawOf(dx: number, dz: number): number {
  return Math.atan2(dx, dz);
}

/** `yaw` turned towards `want` by at most `maxTurn` radians. */
export function turnTowards(yaw: number, want: number, maxTurn: number): number {
  const diff = wrapPi(want - yaw);
  return Math.abs(diff) <= maxTurn ? wrapPi(yaw + diff) : wrapPi(yaw + Math.sign(diff) * maxTurn);
}
