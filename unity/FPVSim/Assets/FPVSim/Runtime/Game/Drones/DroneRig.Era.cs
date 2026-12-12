using UnityEngine;
using static FPVSim.Game.DroneMaterials;

namespace FPVSim.Game
{
    // "ERA 5": the 5" freestyle frame of the stretched-X kind, built after product photos (looking only; no names, logos or photo
    // textures). Carbon: long narrow top plate with a dotted grip surface and pockets in the rear, X-shaped bottom plate, four flat
    // 6 mm arms with black grip strips. Black nylon: the camera cage at the front with a big round lens opening. Soft parts (TPU,
    // black by default, pink as an option): flower-shaped skid under each motor, ramp in front of the pack, inserts on the cage.
    // Olive motor bells with spokes on top and vents in the wall, two-blade props sitting right on the bell, two V-shaped antennas
    // with caps at the back, the pack lengthwise on the top plate with two straps, plug at the back.
    public sealed partial class DroneRig
    {
        void BuildEra()
        {
            Material[] mats;
            var B = new MeshBuilder();
            const float armBot = 0.0070f, armTop = 0.0130f;
            const float plateTop = 0.0350f, plateBot = 0.0330f;

            // ---- carbon: bottom plate (X-shaped centre) and top plate; the arms' roots lie on the bottom plate
            B.Mat(Carbon);
            B.Slab(new[]
            {
                new Vector2(-0.0200f, -0.064f), new Vector2(0.0200f, -0.064f), new Vector2(0.0235f, -0.045f), new Vector2(0.0235f, 0.020f),
                new Vector2(0.0200f, 0.036f), new Vector2(-0.0200f, 0.036f), new Vector2(-0.0235f, 0.020f), new Vector2(-0.0235f, -0.045f),
            }, Y(0.0105f), Y(armTop + 0.0002f));
            // top plate: the front part is one piece, the rear part is a ladder with three real holes (the bottom shows through)
            B.Slab(new[]
            {
                new Vector2(-0.0185f, -0.0495f), new Vector2(0.0185f, -0.0495f), new Vector2(0.0185f, 0.030f),
                new Vector2(0.0130f, 0.041f), new Vector2(-0.0130f, 0.041f), new Vector2(-0.0185f, 0.030f),
            }, Y(plateBot), Y(plateTop));
            foreach (var r in new[]   // x0, x1, z0, z1 of the solid pieces of the rear part
            {
                new[] { -0.0185f, 0.0185f, -0.0550f, -0.0495f }, new[] { -0.0185f, 0.0185f, -0.0660f, -0.0615f },
                new[] { -0.0185f, -0.0145f, -0.0615f, -0.0550f }, new[] { -0.0075f, -0.0040f, -0.0615f, -0.0550f },
                new[] { 0.0040f, 0.0075f, -0.0615f, -0.0550f }, new[] { 0.0145f, 0.0185f, -0.0615f, -0.0550f },
            })
                B.Slab(new[] { new Vector2(r[0], r[2]), new Vector2(r[1], r[2]), new Vector2(r[1], r[3]), new Vector2(r[0], r[3]) }, Y(plateBot), Y(plateTop));
            const float kinkDist = 0.066f;
            for (int i = 0; i < 4; i++)
            {
                Vector3 d = MotorXZ(i).normalized;
                ArmSlab(B, d, 0.014f, kinkDist + 0.001f, 0.0215f, 0.0185f, Y(armBot), Y(armTop));
            }
            // grip strips across the arms (black fabric)
            B.Mat(Strap);
            for (int i = 0; i < 4; i++)
            {
                Vector3 d = MotorXZ(i).normalized;
                ArmSlab(B, d, 0.036f, 0.058f, 0.0192f, 0.0189f, Y(armTop), Y(armTop + 0.0006f));
            }

            // ---- standoffs, screws, pockets and grip dots of the top plate
            B.Mat(Metal);
            for (int sx = -1; sx <= 1; sx += 2)
                foreach (float sz in new[] { 0.020f, -0.046f })
                {
                    B.Cyl(V(sx * 0.0150f, Y((armTop + plateBot) * 0.5f), sz), 0.0028f, 0.0028f, plateBot - armTop, 6, false, false);
                    B.Cyl(V(sx * 0.0150f, Y(plateTop + 0.0006f), sz), 0.0034f, 0.0034f, 0.0012f, 6, true, false);
                    B.Cyl(V(sx * 0.0150f, Y(0.0102f), sz), 0.0034f, 0.0034f, 0.0010f, 6, true, false);   // and the screw under the bottom plate
                }
            B.Mat(GripDot);                                                                       // dotted grip surface, where no pack lies on it
            for (int c = -4; c <= 4; c++)
                for (int r = 0; r < 3; r++)
                    B.Flat(V(c * 0.0036f, Y(plateTop + 0.0002f), 0.0300f + 0.0034f * r), 0.0017f, 0.0017f);
            for (int c = -3; c <= 3; c++)
                B.Flat(V(c * 0.0036f, Y(plateTop + 0.0002f), -0.0522f), 0.0017f, 0.0017f);

            // ---- stack: ESC and flight controller between the plates, an air unit (black box) at the back, capacitor
            B.Mat(Pcb);
            B.Box(V(0f, Y(0.0185f), -0.0050f), V(0.0305f, 0.0016f, 0.0305f));
            B.Box(V(0f, Y(0.0262f), -0.0050f), V(0.0305f, 0.0016f, 0.0305f));
            B.Mat(Copper);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int k = 0; k < 3; k++)
                    B.Flat(V(sx * 0.0125f, Y(0.0193f) + 0.0002f, -0.0155f + 0.0105f * k), 0.0042f, 0.0035f);
            B.Mat(Black);
            B.Box(V(0f, Y(0.0225f), -0.0400f), V(0.0260f, 0.0150f, 0.0300f));
            B.Cyl(V(0f, Y(0.0215f), 0.0130f), 0.0045f, 0.0045f, 0.0074f, 8, false, false);

            // ---- the pack on the top plate (lengthwise, two straps) and its plug
            FiveBattery(B, plateTop, plateBot, -0.010f, new[] { -0.034f, 0.016f }, out float rearZ, out float packTop);
            PowerPlug(B, rearZ, plateTop + 0.0016f + 0.0062f, 0f);
            PackSize(out float packL, out float packW, out float packH);

            // ---- TPU ramp in front of the pack, tall at the pack and falling away to the plate
            float frontZ = -0.010f + packL * 0.5f;
            B.Mat(Tpu);
            Loft(B, yb, new[]
            {
                new[] { frontZ + 0.0010f, -0.0125f, 0.0125f, plateTop + 0.0004f, plateTop + 0.0016f + packH * 0.92f },
                new[] { frontZ + 0.0070f, -0.0125f, 0.0125f, plateTop + 0.0004f, plateTop + 0.0016f + packH * 0.55f },
                new[] { frontZ + 0.0130f, -0.0120f, 0.0120f, plateTop + 0.0004f, plateTop + 0.0070f },
            });

            // ---- nylon camera cage at the front: a round, slightly flattened ring round the big lens opening (axis horizontal, the camera
            // tilts inside it), a rear disc, a lip on the front edge, soft foot and soft side inserts with screws
            {
                var f = spec.frame;
                float zc = f.cameraForward - 0.0130f, yc = 0.0200f;       // centre of the ring (length 30 mm, front 2 mm past the lens)
                float rOut = 0.0190f, rIn = 0.0163f;
                var old = B.X;
                B.X = old * Matrix4x4.TRS(V(0f, Y(yc), zc), Quaternion.Euler(90f, 0f, 0f), new Vector3(1f, 1f, 0.74f));   // local y = along the view, local z = down
                B.Mat(Plastic);
                B.Ring(Vector3.zero, rOut, rIn, 0.0300f, 26);
                B.Ring(V(0f, 0.0135f, 0f), rOut + 0.0004f, rIn - 0.0012f, 0.0030f, 26);   // thicker lip round the opening
                B.Cyl(V(0f, -0.0135f, 0f), rIn + 0.0002f, rIn + 0.0002f, 0.0030f, 26, true, false);   // rear disc
                B.X = old;
                B.Mat(Tpu);
                B.Box(V(0f, Y(0.0035f), zc + 0.0010f), V(0.0300f, 0.0070f, 0.0340f));       // the foot under the cage
                for (int sx = -1; sx <= 1; sx += 2)
                    B.Box(V(sx * (rOut + 0.0004f), Y(yc), zc - 0.0020f), V(0.0040f, 0.0075f, 0.0110f));   // inserts on both sides
                B.Mat(Black);
                for (int sx = -1; sx <= 1; sx += 2)
                    ScrewX(B, sx * (rOut + 0.0024f), Y(yc), zc - 0.0020f, sx, 0.0014f);
            }
            CameraPod(B, 0.0225f, 0.0200f, 0.0160f, 0.0108f);       // the lens on the spot the FPV view uses (Presets: cameraForward / cameraUp)

            // ---- two antennas in a V behind the plate: rods leaning back and out, a cap on each end
            B.Mat(Plastic);
            B.Box(V(0f, Y(plateTop + 0.0020f), -0.0745f), V(0.0150f, 0.0060f, 0.0080f));      // printed holder, reaches behind the plate
            for (int sx = -1; sx <= 1; sx += 2)
            {
                Vector3 a0 = V(sx * 0.0040f, Y(plateTop + 0.0050f), -0.0750f);
                Vector3 dir = V(sx * 0.34f, 0.92f, -0.20f).normalized;
                Vector3 a1 = a0 + dir * 0.0780f;
                B.Mat(Black);
                B.Rod(a0, a1, 0.0013f, 5);
                B.Rod(a1, a1 + dir * 0.0160f, 0.0056f, 8);
            }

            var body = Finish(B, "era body", out mats);
            Part("Body", root, Vector3.zero, Quaternion.identity, body, mats);

            // ---- the four motor arms: outer half of the arm with its wire cover, the flower skid, the motor with olive bell and the prop's seat
            for (int i = 0; i < 4; i++)
            {
                Vector3 m = MotorXZ(i);
                Vector3 d = m.normalized;
                float tip = m.magnitude;
                Vector3 pivot = V(d.x * kinkDist, Y((armBot + armTop) * 0.5f), d.z * kinkDist);
                var cb = new MeshBuilder();
                cb.X = Matrix4x4.Translate(-pivot);
                cb.Mat(Carbon);
                ArmSlab(cb, d, kinkDist - 0.001f, tip, 0.0185f, 0.0150f, Y(armBot), Y(armTop));
                cb.Cyl(V(m.x, Y((armBot + armTop) * 0.5f), m.z), 0.0118f, 0.0118f, armTop - armBot, 12, true, false);
                cb.Mat(Plastic);
                ArmSlab(cb, d, 0.0780f, 0.0960f, 0.0120f, 0.0120f, Y(armTop), Y(armTop + 0.0030f));     // nylon cover over the motor wires
                cb.Mat(Metal);
                for (int k = 0; k < 4; k++)
                {
                    float u = (k * 90f + 45f) * Mathf.Deg2Rad;
                    cb.Cyl(V(m.x + Mathf.Cos(u) * 0.0113f, Y(armTop + 0.0004f), m.z + Mathf.Sin(u) * 0.0113f), 0.0016f, 0.0016f, 0.0008f, 6, true, false);
                }
                FlowerSkid(cb, m, armBot + 0.0002f, 18f + i * 17f);
                float hub = FiveMotor(cb, m, armTop, Olive, true);
                var cm = Finish(cb, "era arm " + i, out mats);
                MakeCorner(i, pivot, cm, mats, Y(hub));
            }

            var kb = new MeshBuilder();
            ZigZag(kb, Y(plateTop) + 0.0003f, 0.0013f, -0.0150f, -0.060f, -0.0090f, -0.052f, -0.0020f, -0.057f, 0.0060f, -0.050f, 0.0110f, -0.058f);
            ZigZag(kb, Y(plateTop) + 0.0003f, 0.0013f, -0.010f, 0.030f, -0.002f, 0.035f, 0.006f, 0.032f, 0.012f, 0.038f);
            MakeCrack(kb);
        }
    }
}
