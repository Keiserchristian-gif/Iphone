using UnityEngine;
using static FPVSim.Game.DroneMaterials;

namespace FPVSim.Game
{
    // The open 5" frames (Nazgul-like "Five" and the ERA model) share their motors, props, battery, straps and power connector.
    // That is where the old model was wrong: props too fat and floating at the wrong height, a motor like a tin can, the battery
    // hanging under the frame like a box. Now: slim props whose hub sits right on the bell, a motor with visible windings under a
    // smaller-waisted bell, and the battery lying lengthwise on the top plate, held by two straps, the connector at the back.
    public sealed partial class DroneRig
    {
        // ------------------------------------------------------------------ shared parts

        /// <summary>Size of the battery pack (length along the flight direction, width, height) from its cell count and mass.</summary>
        void PackSize(out float L, out float W, out float H)
        {
            var b = spec.battery;
            int cells = Mathf.Max(1, b.cells);
            H = Mathf.Clamp(cells * 0.0048f, 0.012f, 0.036f);            // the stack of cells
            W = b.capacityAh >= 1.2f ? 0.036f : 0.034f;
            float volume = b.mass / 2600f;                                // LiPo packs are about 2.3 to 2.6 g/cm3
            L = Mathf.Clamp(volume / (W * H), 0.060f, 0.100f);
        }

        /// <summary>
        /// Motor of the 2207 to 2306.5 class standing on an arm whose top is at baseRel: black mount, copper windings, a bell that is
        /// narrower at the waist than at the top. With vents: dark slots in the bell wall and olive spokes on top. Returns the height of
        /// the prop hub's middle (relative), which sits on the bell. The nut and a short bolt stick out above the hub.
        /// </summary>
        float FiveMotor(MeshBuilder cb, Vector3 m, float baseRel, int bellMat, bool vents)
        {
            cb.Mat(Black);
            cb.Cyl(V(m.x, Y(baseRel + 0.0020f), m.z), 0.0108f, 0.0108f, 0.0040f, 12, true, false);
            cb.Mat(Copper);
            cb.Cyl(V(m.x, Y(baseRel + 0.0066f), m.z), 0.0097f, 0.0097f, 0.0052f, 12, false, false);
            cb.Mat(Metal);
            cb.Cyl(V(m.x, Y(baseRel + 0.0100f), m.z), 0.0100f, 0.0100f, 0.0016f, 12, false, false);
            float bellTop = baseRel + 0.0215f;
            cb.Mat(bellMat);
            cb.Cyl(V(m.x, Y(baseRel + 0.0158f), m.z), 0.0136f, 0.0139f, 0.0114f, 14, true, false);
            if (vents)
            {
                // ten dark slots in the wall near the top and twelve olive spokes on the dark top face
                cb.Mat(Black);
                for (int k = 0; k < 10; k++)
                {
                    float u = k * Mathf.PI * 2f / 10f;
                    Vector3 dir = new Vector3(Mathf.Cos(u), 0f, Mathf.Sin(u));
                    cb.Beam(V(m.x + dir.x * 0.0138f, Y(bellTop - 0.0045f), m.z + dir.z * 0.0138f), V(m.x + dir.x * 0.0141f, Y(bellTop - 0.0045f), m.z + dir.z * 0.0141f), 0.0011f, 0.0042f);
                }
                cb.Cyl(V(m.x, Y(bellTop + 0.0001f), m.z), 0.0124f, 0.0124f, 0.0003f, 14, true, false);
                cb.Mat(bellMat);
                for (int k = 0; k < 12; k++)
                {
                    float u = (k + 0.5f) * Mathf.PI * 2f / 12f;
                    Vector3 dir = new Vector3(Mathf.Cos(u), 0f, Mathf.Sin(u));
                    cb.Beam(V(m.x + dir.x * 0.0038f, Y(bellTop + 0.0004f), m.z + dir.z * 0.0038f), V(m.x + dir.x * 0.0122f, Y(bellTop + 0.0004f), m.z + dir.z * 0.0122f), 0.0020f, 0.0004f);
                }
            }
            else
            {
                cb.Mat(Metal);
                cb.Cyl(V(m.x, Y(bellTop + 0.0004f), m.z), 0.0100f, 0.0100f, 0.0008f, 12, true, false);
            }
            float hub = bellTop + 0.0018f;                                // the hub rests on the bell
            cb.Mat(Metal);
            cb.Cyl(V(m.x, Y(hub + 0.0027f), m.z), 0.0046f, 0.0046f, 0.0030f, 6);   // lock nut
            cb.Cyl(V(m.x, Y(hub + 0.0054f), m.z), 0.0020f, 0.0020f, 0.0024f, 6);   // end of the shaft
            return hub;
        }

        /// <summary>Flower-shaped soft skid under a motor: a round body with five lobes, seen on frames with replaceable skids.</summary>
        void FlowerSkid(MeshBuilder cb, Vector3 m, float topRel, float turnDeg)
        {
            cb.Mat(Tpu);
            cb.Cyl(V(m.x, Y(topRel * 0.5f), m.z), 0.0092f, 0.0092f, topRel, 10, true, true);
            for (int k = 0; k < 5; k++)
            {
                float u = (turnDeg + k * 72f) * Mathf.Deg2Rad;
                cb.Cyl(V(m.x + Mathf.Cos(u) * 0.0100f, Y(topRel * 0.5f), m.z + Mathf.Sin(u) * 0.0100f), 0.0043f, 0.0043f, topRel * 0.96f, 7, true, true);
            }
        }

        /// <summary>
        /// The battery on the top plate (its top face at plateTopRel), lying lengthwise, centred at z = zc, on a foam pad, with two straps
        /// that go around the pack and under the plate (underRel = underside of the plate). Cell edges show on the long sides.
        /// Returns the rear face of the pack (z) and the top of the pack (relative height).
        /// </summary>
        void FiveBattery(MeshBuilder B, float plateTopRel, float underRel, float zc, float[] strapZ, out float rearZ, out float topRel)
        {
            PackSize(out float L, out float W, out float H);
            float y0 = plateTopRel + 0.0016f;
            B.Mat(Rubber);
            B.Box(V(0f, Y(plateTopRel + 0.0008f), zc), V(W * 0.72f, 0.0016f, L * 0.86f));
            B.Mat(Cell);
            const float ch = 0.0020f;                                       // chamfer: the top is a little smaller than the body
            B.Box(V(0f, Y(y0 + (H - ch) * 0.5f), zc), V(W, H - ch, L));
            B.Box(V(0f, Y(y0 + H - ch * 0.5f), zc), V(W - 2f * ch, ch, L - 2f * ch));
            int cells = Mathf.Max(1, spec.battery.cells);
            B.Mat(Trim);
            for (int k = 1; k < cells; k++)                                // silver edges of the cell pouches on both long sides
            {
                float y = y0 + k * H / cells;
                B.Box(V(W * 0.5f, Y(y), zc), V(0.0005f, 0.0007f, L * 0.96f));
                B.Box(V(-W * 0.5f, Y(y), zc), V(0.0005f, 0.0007f, L * 0.96f));
            }
            B.Mat(Label);                                                   // a plain colour panel (no print) on the top face
            B.Box(V(0f, Y(y0 + H + 0.0002f), zc), V(W * 0.66f, 0.0004f, L * 0.44f));
            // straps: over the top, down both sides, under the plate; a metal buckle on the right
            const float t = 0.0014f, sw = 0.016f;
            foreach (float z in strapZ)
            {
                float yTop = y0 + H, yBot = underRel - 0.0016f;
                B.Mat(Strap);
                B.Box(V(0f, Y(yTop + t * 0.5f), z), V(W + 2f * t, t, sw));
                for (int sx = -1; sx <= 1; sx += 2)
                    B.Box(V(sx * (W * 0.5f + t * 0.5f), Y((yTop + yBot) * 0.5f), z), V(t, yTop - yBot + t, sw));
                B.Box(V(0f, Y(yBot - t * 0.5f), z), V(W + 2f * t, t, sw));
                B.Mat(Metal);
                B.Box(V(W * 0.5f + t + 0.0006f, Y(y0 + H * 0.62f), z), V(0.0011f, 0.0105f, 0.0140f));
                B.Mat(Strap);
                B.Box(V(W * 0.5f + t + 0.0006f, Y(y0 + H * 0.62f), z), V(0.0013f, 0.0070f, 0.0100f));
            }
            rearZ = zc - L * 0.5f;
            topRel = y0 + H;
        }

        /// <summary>Power connector behind the pack: two short leads and a yellow block, x shifts it sideways.</summary>
        void PowerPlug(MeshBuilder B, float packRearZ, float yRel, float x)
        {
            B.Mat(Red);
            B.Rod(V(x + 0.0035f, Y(yRel), packRearZ + 0.0005f), V(x + 0.0035f, Y(yRel), packRearZ - 0.0075f), 0.0010f, 5);
            B.Mat(Black);
            B.Rod(V(x - 0.0035f, Y(yRel), packRearZ + 0.0005f), V(x - 0.0035f, Y(yRel), packRearZ - 0.0075f), 0.0010f, 5);
            B.Mat(Yellow);
            B.Box(V(x, Y(yRel), packRearZ - 0.0155f), V(0.0165f, 0.0105f, 0.0160f));
        }

        // ================================================================== 5 inch (Nazgul-like)
        // Open carbon freestyler: bottom plate, four arms that fold at the kink, a solid top plate on four standoffs, ESC and FC between
        // the plates, FPV camera in a cage at the front, a single antenna behind the pack, battery on top with two straps.

        void BuildFive()
        {
            Material[] mats;
            var B = new MeshBuilder();
            const float armTop = 0.0335f, plateTop = 0.0545f;

            // carbon: bottom plate and top plate
            B.Mat(Carbon);
            B.Slab(new[]
            {
                new Vector2(-0.017f, -0.060f), new Vector2(0.017f, -0.060f), new Vector2(0.027f, -0.030f), new Vector2(0.027f, 0.030f),
                new Vector2(0.017f, 0.036f), new Vector2(-0.017f, 0.036f), new Vector2(-0.027f, 0.030f), new Vector2(-0.027f, -0.030f),
            }, Y(0.0255f), Y(0.0285f));
            B.Slab(new[]
            {
                new Vector2(-0.016f, -0.060f), new Vector2(0.016f, -0.060f), new Vector2(0.0215f, -0.040f), new Vector2(0.0215f, 0.026f),
                new Vector2(0.0140f, 0.038f), new Vector2(-0.0140f, 0.038f), new Vector2(-0.0215f, 0.026f), new Vector2(-0.0215f, -0.040f),
            }, Y(0.0525f), Y(plateTop));
            const float kinkDist = 0.074f;
            for (int i = 0; i < 4; i++)
            {
                Vector3 d = MotorXZ(i).normalized;
                ArmSlab(B, d, 0.012f, kinkDist + 0.001f, 0.0145f, 0.0125f, Y(0.0285f), Y(armTop));
            }

            // standoffs and screws
            B.Mat(Metal);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    B.Cyl(V(sx * 0.0185f, Y(0.043f), sz * 0.0185f), 0.0028f, 0.0028f, 0.019f, 6, false, false);
                    B.Cyl(V(sx * 0.0185f, Y(plateTop + 0.0005f), sz * 0.0185f), 0.0034f, 0.0034f, 0.001f, 6, true, false);
                }

            // stack: ESC and flight controller, green boards with copper pads, capacitor, chip
            B.Mat(Pcb);
            B.Box(V(0f, Y(0.0373f), 0f), V(0.0305f, 0.0016f, 0.0305f));
            B.Box(V(0f, Y(0.0463f), 0f), V(0.0305f, 0.0016f, 0.0305f));
            B.Mat(Copper);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int k = 0; k < 3; k++)
                    B.Flat(V(sx * 0.0125f, Y(0.0381f) + 0.0002f, -0.0105f + 0.0105f * k), 0.0042f, 0.0035f);
            B.Flat(V(-0.004f, Y(0.0381f) + 0.0002f, -0.0135f), 0.005f, 0.004f);
            B.Flat(V(0.004f, Y(0.0381f) + 0.0002f, -0.0135f), 0.005f, 0.004f);
            B.Mat(Black);
            B.Cyl(V(0f, Y(0.0418f), -0.0175f), 0.0045f, 0.0045f, 0.0074f, 8, false, false);

            // the battery on the top plate, the plug behind it
            FiveBattery(B, plateTop, 0.0525f, -0.004f, new[] { -0.034f, 0.0f }, out float rearZ, out float packTop);   // between the standoffs
            PowerPlug(B, rearZ, plateTop + 0.0016f + 0.0062f, -0.0055f);

            // FPV camera in a carbon cage at the front
            CameraPod(B, 0.018f, 0.018f, 0.017f, 0.0065f);
            {
                var old = B.X;
                var f = spec.frame;
                B.X = old * Matrix4x4.TRS(V(0f, f.cameraUp, f.cameraForward), Quaternion.Euler(-f.cameraTiltDeg, 0f, 0f), Vector3.one);
                B.Mat(Carbon);
                B.Box(V(0.0102f, 0f, -0.009f), V(0.0022f, 0.017f, 0.016f));
                B.Box(V(-0.0102f, 0f, -0.009f), V(0.0022f, 0.017f, 0.016f));
                B.X = old;
            }

            // VTX antenna: printed base beside the plug and a thin rod leaning back
            B.Mat(Black);
            B.Box(V(0.0095f, Y(plateTop + 0.0040f), -0.054f), V(0.008f, 0.008f, 0.012f));
            Vector3 aDir = V(0.10f, 0.40f, -1f).normalized;
            Vector3 aBase = V(0.0095f, Y(plateTop + 0.0075f), -0.056f);
            B.Rod(aBase, aBase + aDir * 0.085f, 0.0011f, 5);

            var body = Finish(B, "five body", out mats);
            Part("Body", root, Vector3.zero, Quaternion.identity, body, mats);

            // the four motor arms: outer half of the arm, round end, motor with bell and nut; they fold at the kink
            for (int i = 0; i < 4; i++)
            {
                Vector3 m = MotorXZ(i);
                Vector3 d = m.normalized;
                float tip = m.magnitude;
                Vector3 pivot = V(d.x * kinkDist, Y(0.031f), d.z * kinkDist);
                var cb = new MeshBuilder();
                cb.X = Matrix4x4.Translate(-pivot);
                cb.Mat(Carbon);
                ArmSlab(cb, d, kinkDist - 0.001f, tip, 0.0125f, 0.0115f, Y(0.0285f), Y(armTop));
                cb.Cyl(V(m.x, Y(0.031f), m.z), 0.0125f, 0.0125f, 0.005f, 12, true, false);
                float hub = FiveMotor(cb, m, armTop, Bell, false);
                var cm = Finish(cb, "five arm " + i, out mats);
                MakeCorner(i, pivot, cm, mats, Y(hub));
            }

            var kb = new MeshBuilder();
            ZigZag(kb, Y(plateTop) + 0.0003f, 0.0013f, -0.0150f, -0.058f, -0.0090f, -0.049f, -0.0020f, -0.054f, 0.0060f, -0.047f, 0.0110f, -0.054f);
            ZigZag(kb, Y(plateTop) + 0.0003f, 0.0013f, -0.010f, 0.026f, -0.002f, 0.032f, 0.006f, 0.028f, 0.012f, 0.036f);
            MakeCrack(kb);
        }
    }
}
