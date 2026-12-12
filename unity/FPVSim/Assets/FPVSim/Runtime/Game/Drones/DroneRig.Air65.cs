using UnityEngine;
using static FPVSim.Game.DroneMaterials;

namespace FPVSim.Game
{
    // "Air65 II": 65 mm 1S brushless whoop, built after product photos (looking only; no names, logos, prints or photo textures).
    // Four pale-blue soft duct rings in a 2x2 layout, each with a small motor mount on three spokes and a clear 3-blade prop;
    // silver 0702 motors with a blue foot; thick black motor leads from the board to the motors; a black flight controller board in
    // the middle, a pale camera cradle at the front with a big round lens, a short black rod antenna leaning back, and the slim
    // 1S pack lying lengthwise on the board, held by a blue soft loop, the plug at the back. Heights relative to the frame's underside.
    public sealed partial class DroneRig
    {
        void BuildAir65()
        {
            float X = Mathf.Abs(MotorXZ(1).x), Z = Mathf.Abs(MotorXZ(1).z);
            float ringOut = X * 0.87f, ringIn = ringOut - 0.0009f, ringH = 0.0070f, ringY0 = 0.0028f;   // thin soft wall, a few mm higher than the prop
            Material[] mats;
            var B = new MeshBuilder { BakeShade = true };

            // ---- frame: two diagonal beams under the board join the four motor mounts, small bridges join the rings side by side
            B.Mat(Plastic);
            B.Beam(V(-X, Y(0.0036f), -Z), V(X, Y(0.0036f), Z), 0.0046f, 0.0028f);
            B.Beam(V(-X, Y(0.0036f), Z), V(X, Y(0.0036f), -Z), 0.0046f, 0.0028f);
            float gapHalf = Z - ringOut;                       // half of the gap between neighbouring rings, the bridges fill it
            for (int sx = -1; sx <= 1; sx += 2)
                B.Box(V(sx * X, Y(ringY0 + ringH * 0.5f), 0f), V(0.0011f, ringH, Mathf.Max(0.004f, gapHalf * 2f + 0.0016f)));
            B.Box(V(0f, Y(ringY0 + ringH * 0.5f), Z), V(Mathf.Max(0.004f, (X - ringOut) * 2f + 0.0016f), ringH, 0.0011f));
            B.Box(V(0f, Y(ringY0 + ringH * 0.5f), -Z), V(Mathf.Max(0.004f, (X - ringOut) * 2f + 0.0016f), ringH, 0.0011f));
            // centre plate under the board
            B.Slab(new[]
            {
                new Vector2(0.0070f, 0.0200f), new Vector2(0.0070f, 0.0035f), new Vector2(0.0200f, 0.0035f), new Vector2(0.0200f, -0.0035f),
                new Vector2(0.0070f, -0.0035f), new Vector2(0.0070f, -0.0200f), new Vector2(-0.0070f, -0.0200f), new Vector2(-0.0070f, -0.0035f),
                new Vector2(-0.0200f, -0.0035f), new Vector2(-0.0200f, 0.0035f), new Vector2(-0.0070f, 0.0035f), new Vector2(-0.0070f, 0.0200f),
            }, Y(0.0098f), Y(0.0114f));

            // ---- the board on four rubber posts, chips and pads on it
            B.Mat(Black);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    B.Cyl(V(sx * 0.0108f, Y(0.0131f), sz * 0.0108f), 0.0017f, 0.0017f, 0.0034f, 8, false, false);
            B.Mat(Pcb);
            B.Box(V(0f, Y(0.0150f), 0f), V(0.0262f, 0.0016f, 0.0262f));
            B.Mat(Copper);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int k = 0; k < 3; k++)
                    B.Flat(V(sx * 0.0102f, Y(0.0159f) + 0.0001f, -0.0070f + 0.0050f * k), 0.0016f, 0.0016f);
            B.Mat(Black);
            B.Box(V(0.0040f, Y(0.0164f), 0.0030f), V(0.0060f, 0.0010f, 0.0060f));
            B.Box(V(-0.0050f, Y(0.0164f), -0.0060f), V(0.0044f, 0.0010f, 0.0044f));

            // ---- pale camera cradle at the front: two walls, a floor, a thin rear bridge; the lens on the spot the FPV view uses
            B.Mat(Trim);
            float[][] wallR = { new[] { 0.0245f, 0.0062f, 0.0073f, 0.0185f, 0.0268f }, new[] { 0.0200f, 0.0062f, 0.0073f, 0.0185f, 0.0292f },
                                new[] { 0.0140f, 0.0062f, 0.0073f, 0.0185f, 0.0304f }, new[] { 0.0090f, 0.0062f, 0.0073f, 0.0185f, 0.0304f } };
            float[][] wallL = { new[] { 0.0245f, -0.0073f, -0.0062f, 0.0185f, 0.0268f }, new[] { 0.0200f, -0.0073f, -0.0062f, 0.0185f, 0.0292f },
                                new[] { 0.0140f, -0.0073f, -0.0062f, 0.0185f, 0.0304f }, new[] { 0.0090f, -0.0073f, -0.0062f, 0.0185f, 0.0304f } };
            Loft(B, yb, wallR);
            Loft(B, yb, wallL);
            Loft(B, yb, new[] { new[] { 0.0230f, -0.0073f, 0.0073f, 0.0160f, 0.0185f }, new[] { 0.0090f, -0.0073f, 0.0073f, 0.0160f, 0.0185f } });
            Loft(B, yb, new[] { new[] { 0.0100f, -0.0073f, 0.0073f, 0.0185f, 0.0304f }, new[] { 0.0078f, -0.0073f, 0.0073f, 0.0185f, 0.0304f } });   // thin rear bridge behind the camera
            // two arms of the canopy reach back along the board (a ring shape seen from above)
            B.Slab(new[]
            {
                new Vector2(0.0079f, 0.0100f), new Vector2(0.0128f, 0.0040f), new Vector2(0.0128f, -0.0050f), new Vector2(0.0110f, -0.0105f),
                new Vector2(0.0075f, -0.0105f), new Vector2(0.0079f, -0.0020f),
            }, Y(0.0172f), Y(0.0194f));
            B.Slab(new[]
            {
                new Vector2(-0.0079f, 0.0100f), new Vector2(-0.0079f, -0.0020f), new Vector2(-0.0075f, -0.0105f), new Vector2(-0.0110f, -0.0105f),
                new Vector2(-0.0128f, -0.0050f), new Vector2(-0.0128f, 0.0040f),
            }, Y(0.0172f), Y(0.0194f));
            B.Mat(Black);
            for (int sx = -1; sx <= 1; sx += 2) ScrewX(B, sx * 0.0075f, Y(0.0275f), 0.0190f, sx, 0.0010f);
            CameraPod(B, 0.0112f, 0.0104f, 0.0120f, 0.0044f);

            // ---- antenna: a short thick black rod leaning back and to the right from the cradle's rear bridge
            {
                Vector3 a0 = V(0.0050f, Y(0.0308f), 0.0084f);
                Vector3 dir = V(0.25f, 0.78f, -0.58f).normalized;
                B.Mat(Black);
                B.Rod(a0, a0 + dir * 0.0300f, 0.0010f, 6);
                B.Cyl(a0, 0.0019f, 0.0019f, 0.0018f, 8);
            }

            // ---- the 1S pack lying lengthwise on the board (64 x 10 x 6 mm for 320 mAh), a blue soft loop, the plug behind it
            {
                float packL = Mathf.Clamp(spec.battery.mass / 0.0082f * 0.064f, 0.050f, 0.075f);
                float cz = 0.0100f - packL * 0.5f, py = 0.0172f, pt = 0.0056f, pw = 0.0108f;
                B.Mat(Rubber);
                B.Box(V(0f, Y((0.0158f + py) * 0.5f), cz), V(0.0080f, py - 0.0158f, packL * 0.55f));                    // foam under the pack
                B.Mat(Cell);
                B.Box(V(0f, Y(py + pt * 0.5f), cz), V(pw, pt, packL));
                B.Mat(Label);
                B.Box(V(0f, Y(py + pt + 0.0002f), cz), V(pw * 0.86f, 0.0004f, packL * 0.70f));
                B.Mat(Black);
                B.Box(V(0f, Y(py + pt * 0.5f), cz - packL * 0.5f - 0.0036f), V(pw + 0.0006f, pt + 0.0006f, 0.0072f));   // the pack's end block
                B.Mat(White);
                B.Box(V(0f, Y(py - 0.0010f), cz - packL * 0.5f - 0.0050f), V(0.0070f, 0.0044f, 0.0070f));              // plug below it
                B.Mat(Plastic);                                                                                          // soft loop over the pack, down to the board
                float lz = cz + packL * 0.12f;
                float yTopS = py + pt + 0.0012f, yBotS = 0.0150f;
                B.Box(V(0f, Y(py + pt + 0.0006f), lz), V(pw + 0.0026f, 0.0012f, 0.0040f));
                for (int sx = -1; sx <= 1; sx += 2)
                    B.Box(V(sx * (pw * 0.5f + 0.0007f), Y((yTopS + yBotS) * 0.5f), lz), V(0.0012f, yTopS - yBotS, 0.0040f));
                B.Box(V(0f, Y(yBotS - 0.0006f), lz), V(pw + 0.0026f, 0.0012f, 0.0040f));
            }

            // ---- motor leads: four thick black cables from the board's corners to the motors
            B.Mat(Black);
            for (int i = 0; i < 4; i++)
            {
                Vector3 m = MotorXZ(i);
                float sx = Mathf.Sign(m.x), sz = Mathf.Sign(m.z);
                Vector3 a = V(sx * 0.0112f, Y(0.0152f), sz * 0.0112f);
                Vector3 e = V(m.x - sx * 0.0036f, Y(0.0078f), m.z - sz * 0.0036f);
                B.Rod(a, V(a.x + (e.x - a.x) * 0.45f, Y(0.0130f), a.z + (e.z - a.z) * 0.45f), 0.0013f, 5);
                B.Rod(V(a.x + (e.x - a.x) * 0.45f, Y(0.0130f), a.z + (e.z - a.z) * 0.45f), e, 0.0013f, 5);
            }

            var body = Finish(B, "air65 body", out mats);
            Part("Body", root, Vector3.zero, Quaternion.identity, body, mats);

            // ---- the four corners: motor on its mount, the duct ring with three spokes (one mesh per corner)
            var sb = new MeshBuilder { BakeShade = true };
            sb.Mat(Plastic);
            sb.Ring(V(0f, ringY0 + ringH * 0.5f, 0f), ringOut, ringIn, ringH, 6, -50f, 50f, true);
            Material[] sm;
            var stub = Finish(sb, "air65 guard stub", out sm);

            for (int i = 0; i < 4; i++)
            {
                Vector3 m = MotorXZ(i);
                float sx = Mathf.Sign(m.x), sz = Mathf.Sign(m.z);
                Vector3 pivot = V(m.x, yb, m.z);
                var cb = new MeshBuilder { BakeShade = true };
                cb.X = Matrix4x4.Translate(-pivot);
                cb.Mat(Plastic);
                cb.Cyl(V(m.x, Y(0.0030f), m.z), 0.0058f, 0.0058f, 0.0012f, 12, true, false);
                cb.Mat(Black);
                for (int k = 0; k < 3; k++)
                {
                    float u = (k * 120f + 90f) * Mathf.Deg2Rad;
                    cb.Cyl(V(m.x + Mathf.Cos(u) * 0.0046f, Y(0.0037f), m.z + Mathf.Sin(u) * 0.0046f), 0.0008f, 0.0008f, 0.0010f, 6, true, false);
                }
                cb.Mat(BellBlue);
                cb.Cyl(V(m.x, Y(0.0044f), m.z), 0.0038f, 0.0038f, 0.0012f, 10, false, false);
                cb.Mat(Metal);
                cb.Cyl(V(m.x, Y(0.0070f), m.z), 0.0036f, 0.0036f, 0.0042f, 12, true, false);
                cb.Mat(Black);
                cb.Cyl(V(m.x, Y(0.0108f), m.z), 0.0010f, 0.0010f, 0.0014f, 6, true, false);
                var cm = Finish(cb, "air65 motor " + i, out mats);
                var c = MakeCorner(i, pivot, cm, mats, Y(0.0092f));

                var gb = new MeshBuilder { BakeShade = true };
                gb.Mat(Plastic);
                // the duct: a smooth wall with a slightly thicker rim at the top and at the bottom
                gb.Ring(V(0f, ringY0 + ringH * 0.5f, 0f), ringOut, ringIn, ringH, 28, 0f, 360f, true);
                gb.Ring(V(0f, ringY0 + ringH - 0.0008f, 0f), ringOut + 0.0002f, ringIn - 0.0002f, 0.0016f, 28, 0f, 360f, true);
                gb.Ring(V(0f, ringY0 + 0.0008f, 0f), ringOut + 0.0002f, ringIn - 0.0002f, 0.0016f, 28, 0f, 360f, true);
                var dirs = new[]
                {
                    new Vector3(sx, 0f, 0.15f * sz).normalized,         // outwards along X
                    new Vector3(0.15f * sx, 0f, sz).normalized,         // outwards along Z
                    new Vector3(-sx, 0f, -sz).normalized,               // diagonally in towards the centre
                };
                foreach (var d in dirs)
                    gb.Beam(V(d.x * 0.0056f, 0.0036f, d.z * 0.0056f), V(d.x * (ringIn - 0.0002f), ringY0 + ringH * 0.55f, d.z * (ringIn - 0.0002f)), 0.0010f, 0.0008f);
                Material[] gm;
                var guard = Finish(gb, "air65 guard " + i, out gm);
                c.guardFull = Part("Guard", c.kink, Vector3.zero, Quaternion.identity, guard, gm);
                float yaw = -Mathf.Atan2(-m.z, -m.x) * Mathf.Rad2Deg;       // the stub stays on the side facing the frame
                c.guardStub = Part("Guard broken", c.kink, Vector3.zero, Quaternion.Euler(0f, yaw, 0f), stub, sm);
                c.guardStub.SetActive(false);
            }

            // cracks: across the cradle's floor and the board (shown after a hard hit)
            var kb = new MeshBuilder();
            ZigZag(kb, Y(0.0180f) + 0.0003f, 0.0005f, -0.0070f, 0.0150f, -0.0030f, 0.0200f, 0.0020f, 0.0165f, 0.0070f, 0.0215f);
            MakeCrack(kb);
        }
    }
}
