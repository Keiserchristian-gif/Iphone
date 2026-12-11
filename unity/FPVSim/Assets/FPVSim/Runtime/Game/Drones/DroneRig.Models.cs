using UnityEngine;
using static FPVSim.Game.DroneMaterials;

namespace FPVSim.Game
{
    // The three built-in drone shapes, built from code only (no model files, no textures, no names or logos on the parts):
    //   Whoop = 75 mm class (Meteor75 Pro 2): four smoke-grey duct rings, cyan canopy on standoffs with the camera in front, battery below.
    //   Cine  = 2" ducted (Pavo20): tall ducts, carbon plates, boards between them, two cells on top, camera in front.
    //   Five  = 5" freestyler (Nazgul 5"): open carbon frame, long arms, stack, FPV camera in a cage, antenna, battery below.
    // All heights are given relative to the underside of the frame (Y(rel)), which sits on the bottom of the collider.
    public sealed partial class DroneRig
    {
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Vector2 V2(Vector3 v) => new Vector2(v.x, v.z);

        /// <summary>FPV camera on the spot the real FPV view uses (CameraRig), tilted up; its body sits behind the eye.</summary>
        void CameraPod(MeshBuilder b, float w, float h, float depth, float lensR)
        {
            var f = spec.frame;
            var old = b.X;
            b.X = old * Matrix4x4.TRS(V(0f, f.cameraUp, f.cameraForward), Quaternion.Euler(-f.cameraTiltDeg, 0f, 0f), Vector3.one);
            b.Mat(Black);
            b.Box(V(0f, 0f, -depth * 0.5f - 0.0005f), V(w, h, depth));
            var pod = b.X;
            b.X = pod * Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(90f, 0f, 0f), Vector3.one);   // cylinder axis along the view
            b.Mat(Metal);
            b.Cyl(V(0f, -0.0015f, 0f), lensR, lensR, 0.004f, 10, true, false);
            b.Mat(Lens);
            b.Cyl(V(0f, 0.0011f, 0f), lensR * 0.72f, lensR * 0.72f, 0.0012f, 10, true, false);
            b.X = old;
        }

        void ArmSlab(MeshBuilder b, Vector3 d, float d0, float d1, float w0, float w1, float y0, float y1)
        {
            Vector3 p = new Vector3(-d.z, 0f, d.x);
            var poly = new[]
            {
                V2(d * d0 - p * (w0 * 0.5f)), V2(d * d1 - p * (w1 * 0.5f)),
                V2(d * d1 + p * (w1 * 0.5f)), V2(d * d0 + p * (w0 * 0.5f)),
            };
            b.Slab(poly, y0, y1);
        }

        // ================================================================== whoop (Meteor75 Pro 2 class)
        // Built after the product photos (looking only, no names, logos or photo textures): four smoke-grey duct rings with
        // three spokes each, joined by four small bridging arcs; cyan anodised motors; clear 3-blade props; a cyan canopy on
        // rubber standoffs (camera cradle in front, Y-shaped rear with two wings, a tail with an angled antenna); black board
        // underneath, a battery lead with a white plug at the back. Heights are relative to the underside of the frame.

        /// <summary>Solid loft along Z. Station = { z, x0, x1, yBottom, yTop } (heights relative, lifted by yOff). Every face has an outward hint.</summary>
        static void Loft(MeshBuilder b, float yOff, float[][] s)
        {
            int n = s.Length;
            for (int i = 0; i + 1 < n; i++)
            {
                var a = s[i]; var c = s[i + 1];
                b.Quad(V(a[1], yOff + a[4], a[0]), V(a[2], yOff + a[4], a[0]), V(c[2], yOff + c[4], c[0]), V(c[1], yOff + c[4], c[0]), Vector3.up);
                b.Quad(V(a[1], yOff + a[3], a[0]), V(a[2], yOff + a[3], a[0]), V(c[2], yOff + c[3], c[0]), V(c[1], yOff + c[3], c[0]), Vector3.down);
                b.Quad(V(a[1], yOff + a[3], a[0]), V(c[1], yOff + c[3], c[0]), V(c[1], yOff + c[4], c[0]), V(a[1], yOff + a[4], a[0]), Vector3.left);
                b.Quad(V(a[2], yOff + a[3], a[0]), V(c[2], yOff + c[3], c[0]), V(c[2], yOff + c[4], c[0]), V(a[2], yOff + a[4], a[0]), Vector3.right);
            }
            var f = s[0]; var l = s[n - 1];
            b.Quad(V(f[1], yOff + f[3], f[0]), V(f[2], yOff + f[3], f[0]), V(f[2], yOff + f[4], f[0]), V(f[1], yOff + f[4], f[0]), new Vector3(0f, 0f, Mathf.Sign(f[0] - s[1][0])));
            b.Quad(V(l[1], yOff + l[3], l[0]), V(l[2], yOff + l[3], l[0]), V(l[2], yOff + l[4], l[0]), V(l[1], yOff + l[4], l[0]), new Vector3(0f, 0f, Mathf.Sign(l[0] - s[n - 2][0])));
        }

        /// <summary>Top height of a loft at z (linear between stations).</summary>
        static float LoftTop(float[][] s, float z)
        {
            for (int i = 0; i + 1 < s.Length; i++)
            {
                float z0 = s[i][0], z1 = s[i + 1][0];
                if ((z - z0) * (z - z1) <= 0f && Mathf.Abs(z1 - z0) > 1e-9f) return Mathf.Lerp(s[i][4], s[i + 1][4], (z - z0) / (z1 - z0));
            }
            return s[s.Length - 1][4];
        }

        /// <summary>Short round head sticking out of a vertical wall (axis along X), dir = +1 right side, -1 left side.</summary>
        static void ScrewX(MeshBuilder b, float x, float y, float z, float dir, float r)
        {
            var old = b.X;
            b.X = old * Matrix4x4.TRS(V(x, y, z), Quaternion.Euler(0f, 0f, -90f * dir), Vector3.one);
            b.Cyl(Vector3.zero, r, r, 0.0010f, 6, true, false);
            b.X = old;
        }

        void BuildWhoop()
        {
            float X = Mathf.Abs(MotorXZ(1).x), Z = Mathf.Abs(MotorXZ(1).z);
            float ringOut = X * 0.845f, ringIn = ringOut - 0.0012f, ringH = 0.0139f;
            Material[] mats;

            var B = new MeshBuilder();

            // ---- lower frame: an X of beams between the hubs, a cross-shaped plate in the middle, bridging arcs between the rings
            B.Mat(Plastic);
            B.Beam(V(-X, Y(0.0036f), -Z), V(X, Y(0.0036f), Z), 0.0050f, 0.0030f);
            B.Beam(V(-X, Y(0.0036f), Z), V(X, Y(0.0036f), -Z), 0.0050f, 0.0030f);
            B.Slab(new[]
            {
                new Vector2(0.0085f, 0.0250f), new Vector2(0.0085f, 0.0035f), new Vector2(0.0255f, 0.0035f), new Vector2(0.0255f, -0.0035f),
                new Vector2(0.0085f, -0.0035f), new Vector2(0.0085f, -0.0250f), new Vector2(-0.0085f, -0.0250f), new Vector2(-0.0085f, -0.0035f),
                new Vector2(-0.0255f, -0.0035f), new Vector2(-0.0255f, 0.0035f), new Vector2(-0.0085f, 0.0035f), new Vector2(-0.0085f, 0.0250f),
            }, Y(0.0105f), Y(0.0125f));
            float bh = 0.0105f, by = Y(bh * 0.5f);
            B.Ring(V(-X, by, 0f), 0.0113f, 0.0101f, bh, 8, 145f, 215f, true);          // left and right: bulge outwards
            B.Ring(V(X, by, 0f), 0.0113f, 0.0101f, bh, 8, -35f, 35f, true);
            B.Ring(V(0f, by, Z * 1.645f), 0.0097f, 0.0085f, bh, 10, 217f, 323f, true); // front and back: a shallow cup between the rings
            B.Ring(V(0f, by, -Z * 1.645f), 0.0097f, 0.0085f, bh, 10, 37f, 143f, true);

            // ---- battery under the rear half, black flight controller above the plate with gold pads
            B.Mat(BlueWire);
            B.Box(V(0f, Y(0.0040f), -0.0233f), V(0.0095f, 0.0060f, 0.0200f));
            B.Mat(Pcb);
            B.Box(V(0f, Y(0.0180f), -0.0065f), V(0.0300f, 0.0016f, 0.0250f));
            B.Mat(Copper);
            for (int sgn = -1; sgn <= 1; sgn += 2)
                for (int k = 0; k < 3; k++)
                    for (int q = 0; q < 2; q++)
                        B.Flat(V(sgn * (0.0100f + 0.0016f * k), Y(0.0189f) + 0.0001f, -0.0130f - 0.0025f * q), 0.0012f, 0.0012f);

            // ---- rubber standoffs: front pair under the camera cradle, the wing posts, a rear pair under the tail
            B.Mat(Black);
            for (int sgn = -1; sgn <= 1; sgn += 2)
            {
                B.Cyl(V(sgn * 0.0078f, Y(0.0145f), 0.0227f), 0.0019f, 0.0019f, 0.0040f, 8, false, false);
                B.Cyl(V(sgn * 0.0222f, Y(0.0164f), -0.0002f), 0.0019f, 0.0019f, 0.0078f, 8, false, false);
                B.Cyl(V(sgn * 0.0070f, Y(0.0152f), -0.0235f), 0.0019f, 0.0019f, 0.0055f, 8, false, false);
            }

            // ---- canopy (cyan): camera cradle walls and floor, a solid spine that widens to the wings and tapers into the tail
            B.Mat(Trim);
            float[][] wallR = { new[] { 0.0300f, 0.0072f, 0.0090f, 0.0165f, 0.0340f }, new[] { 0.0262f, 0.0072f, 0.0090f, 0.0165f, 0.0380f },
                                new[] { 0.0200f, 0.0072f, 0.0090f, 0.0165f, 0.0386f }, new[] { 0.0100f, 0.0072f, 0.0090f, 0.0165f, 0.0386f } };
            float[][] wallL = { new[] { 0.0300f, -0.0090f, -0.0072f, 0.0165f, 0.0340f }, new[] { 0.0262f, -0.0090f, -0.0072f, 0.0165f, 0.0380f },
                                new[] { 0.0200f, -0.0090f, -0.0072f, 0.0165f, 0.0386f }, new[] { 0.0100f, -0.0090f, -0.0072f, 0.0165f, 0.0386f } };
            Loft(B, yb, wallR);
            Loft(B, yb, wallL);
            Loft(B, yb, new[] { new[] { 0.0300f, -0.0090f, 0.0090f, 0.0165f, 0.0195f }, new[] { 0.0100f, -0.0090f, 0.0090f, 0.0165f, 0.0195f } });
            float[][] spine =
            {
                new[] {  0.0100f, -0.0090f, 0.0090f, 0.0200f, 0.0386f },
                new[] {  0.0060f, -0.0092f, 0.0092f, 0.0200f, 0.0360f },
                new[] {  0.0000f, -0.0098f, 0.0098f, 0.0200f, 0.0325f },
                new[] { -0.0060f, -0.0108f, 0.0108f, 0.0200f, 0.0295f },
                new[] { -0.0120f, -0.0085f, 0.0085f, 0.0200f, 0.0272f },
                new[] { -0.0165f, -0.0058f, 0.0058f, 0.0195f, 0.0255f },
                new[] { -0.0230f, -0.0040f, 0.0040f, 0.0180f, 0.0230f },
                new[] { -0.0295f, -0.0028f, 0.0028f, 0.0160f, 0.0205f },
                new[] { -0.0358f, -0.0022f, 0.0022f, 0.0148f, 0.0185f },
            };
            Loft(B, yb, spine);
            // wings: one plate, a notch behind each so the board shows
            B.Slab(new[]
            {
                new Vector2(0.0085f, 0.0090f), new Vector2(0.0200f, 0.0042f), new Vector2(0.0250f, 0.0010f), new Vector2(0.0262f, -0.0008f),
                new Vector2(0.0248f, -0.0032f), new Vector2(0.0110f, -0.0092f), new Vector2(0.0072f, -0.0170f),
                new Vector2(-0.0072f, -0.0170f), new Vector2(-0.0110f, -0.0092f), new Vector2(-0.0248f, -0.0032f), new Vector2(-0.0262f, -0.0008f),
                new Vector2(-0.0250f, 0.0010f), new Vector2(-0.0200f, 0.0042f), new Vector2(-0.0085f, 0.0090f),
            }, Y(0.0203f), Y(0.0240f));
            // two screw heads per side on the cradle walls
            B.Mat(Black);
            for (int sgn = -1; sgn <= 1; sgn += 2)
            {
                ScrewX(B, sgn * 0.0093f, Y(0.0345f), 0.0240f, sgn, 0.0013f);
                ScrewX(B, sgn * 0.0093f, Y(0.0262f), 0.0225f, sgn, 0.0013f);
            }
            // black grommets on the wing tips with a bright screw head
            for (int sgn = -1; sgn <= 1; sgn += 2)
            {
                B.Mat(Black);
                B.Cyl(V(sgn * 0.0222f, Y(0.0247f), -0.0002f), 0.0024f, 0.0024f, 0.0014f, 10, true, false);
                B.Mat(Metal);
                B.Cyl(V(sgn * 0.0222f, Y(0.02545f), -0.0002f), 0.0012f, 0.0012f, 0.0003f, 6, true, false);
            }
            // slots in the spine and windows in the wings, showing the dark board
            B.Mat(Pcb);
            for (int sgn = -1; sgn <= 1; sgn += 2)
            {
                float xa = sgn * 0.0012f, xb = sgn * 0.0068f;
                float ya = Y(LoftTop(spine, 0.0068f)) + 0.0002f, yb2 = Y(LoftTop(spine, 0.0050f)) + 0.0002f;
                B.Quad(V(xa, ya, 0.0068f), V(xb, ya, 0.0068f), V(xb, yb2, 0.0050f), V(xa, yb2, 0.0050f), Vector3.up);
                B.Quad(V(sgn * 0.0090f, Y(0.0240f) + 0.0002f, -0.0040f), V(sgn * 0.0150f, Y(0.0240f) + 0.0002f, -0.0045f),
                       V(sgn * 0.0125f, Y(0.0240f) + 0.0002f, -0.0080f), V(sgn * 0.0092f, Y(0.0240f) + 0.0002f, -0.0078f), Vector3.up);
            }
            B.Mat(Copper);
            for (int sgn = -1; sgn <= 1; sgn += 2)
                for (int k = 0; k < 3; k++)
                    B.Flat(V(sgn * (0.0098f + 0.0016f * k), Y(0.0240f) + 0.0004f, -0.0062f), 0.0009f, 0.0009f);

            // ---- antenna: collar and a rod angled up and back
            B.Mat(Black);
            B.Cyl(V(0f, Y(0.0283f), -0.0120f), 0.0024f, 0.0018f, 0.0022f, 8);
            B.Rod(V(0f, Y(0.0290f), -0.0123f), V(0f, Y(0.0345f), -0.0245f), 0.0013f, 6);
            // ---- battery lead and the white plug, hanging behind the tail
            B.Mat(BlueWire);
            B.Rod(V(0f, Y(0.0158f), -0.0350f), V(0f, Y(0.0130f), -0.0398f), 0.0010f, 5);
            B.Mat(White);
            B.Box(V(0f, Y(0.0122f), -0.0420f), V(0.0075f, 0.0050f, 0.0050f));
            // ---- motor wires from each motor to the board (black and white)
            for (int i = 0; i < 4; i++)
            {
                Vector3 m = MotorXZ(i);
                float sx = Mathf.Sign(m.x), sz = Mathf.Sign(m.z);
                Vector3 a = V(m.x - sx * 0.0050f, Y(0.0075f), m.z - sz * 0.0050f);
                Vector3 e = V(sx * 0.0145f, Y(0.0170f), sz > 0f ? 0.0080f : -0.0150f);
                Vector3 side = Vector3.Cross(Vector3.up, (e - a).normalized) * 0.0008f;
                B.Mat(Black);
                B.Rod(a, e, 0.0004f, 4);
                B.Mat(White);
                B.Rod(a + side, e + side, 0.0004f, 4);
            }

            // ---- camera in the cradle: the lens sits on the spot the FPV view uses (Presets: cameraForward / cameraUp)
            CameraPod(B, 0.0132f, 0.0112f, 0.0165f, 0.0042f);

            var body = Finish(B, "whoop body", out mats);
            Part("Body", root, Vector3.zero, Quaternion.identity, body, mats);

            // ---- the four corners: motor with its mount, the duct ring with three spokes (one mesh per corner, the spokes mirror)
            var sb = new MeshBuilder();
            sb.Mat(Plastic);
            sb.Ring(V(0f, ringH * 0.5f, 0f), ringOut, ringIn, ringH, 6, -50f, 50f, true);
            Material[] sm;
            var stub = Finish(sb, "whoop guard stub", out sm);

            for (int i = 0; i < 4; i++)
            {
                Vector3 m = MotorXZ(i);
                float sx = Mathf.Sign(m.x), sz = Mathf.Sign(m.z);
                Vector3 pivot = V(m.x, yb, m.z);
                var cb = new MeshBuilder();
                cb.X = Matrix4x4.Translate(-pivot);
                cb.Mat(Black);
                cb.Cyl(V(m.x, Y(0.0035f), m.z), 0.0042f, 0.0042f, 0.0015f, 8, false, false);
                cb.Mat(BellBlue);
                cb.Cyl(V(m.x, Y(0.0062f), m.z), 0.0058f, 0.0057f, 0.0050f, 12, true, false);
                cb.Mat(Bell);
                cb.Cyl(V(m.x, Y(0.0089f) + 0.0001f, m.z), 0.0043f, 0.0043f, 0.0002f, 10, true, false);
                cb.Mat(BellBlue);
                cb.Cyl(V(m.x, Y(0.0094f), m.z), 0.0021f, 0.0021f, 0.0012f, 8, true, false);
                cb.Mat(Black);
                cb.Cyl(V(m.x, Y(0.0105f), m.z), 0.0016f, 0.0010f, 0.0030f, 8, true, false);
                var cm = Finish(cb, "whoop motor " + i, out mats);
                var c = MakeCorner(i, pivot, cm, mats, Y(0.0098f));

                var gb = new MeshBuilder();
                gb.Mat(Plastic);
                // the duct wall is a cage like the product: a rim on top, a rim at the bottom and twelve ribs between them
                gb.Ring(V(0f, ringH - 0.0017f, 0f), ringOut, ringIn, 0.0034f, 24, 0f, 360f, true);
                gb.Ring(V(0f, 0.0015f, 0f), ringOut, ringIn, 0.0030f, 24, 0f, 360f, true);
                float rm = (ringOut + ringIn) * 0.5f;
                for (int k = 0; k < 12; k++)
                {
                    float u = k * Mathf.PI * 2f / 12f;
                    float rx = Mathf.Cos(u) * rm, rz = Mathf.Sin(u) * rm;
                    gb.Beam(V(rx, 0.0028f, rz), V(rx, ringH - 0.0032f, rz), 0.0012f, 0.0012f);
                }
                gb.Ring(V(0f, 0.0036f, 0f), 0.0070f, 0.0060f, 0.0012f, 10, 0f, 360f, true);
                var dirs = new[]
                {
                    new Vector3(sx, 0f, 0.15f * sz).normalized,         // outwards along X
                    new Vector3(0.15f * sx, 0f, sz).normalized,         // outwards along Z
                    new Vector3(-sx, 0f, -sz).normalized,               // diagonally in towards the centre
                };
                foreach (var d in dirs)
                    gb.Beam(V(d.x * 0.0066f, 0.0044f, d.z * 0.0066f), V(d.x * (ringIn - 0.0002f), 0.0118f, d.z * (ringIn - 0.0002f)), 0.0012f, 0.0011f);
                Material[] gm;
                var guard = Finish(gb, "whoop guard " + i, out gm);
                c.guardFull = Part("Guard", c.kink, Vector3.zero, Quaternion.identity, guard, gm);
                float yaw = -Mathf.Atan2(-m.z, -m.x) * Mathf.Rad2Deg;       // the stub stays on the side facing the frame
                c.guardStub = Part("Guard broken", c.kink, Vector3.zero, Quaternion.Euler(0f, yaw, 0f), stub, sm);
                c.guardStub.SetActive(false);
            }

            // cracks: across the left wing, the right wing and the cradle floor (shown after a hard hit)
            var kb = new MeshBuilder();
            ZigZag(kb, Y(0.0240f) + 0.0003f, 0.0006f, -0.0250f, -0.0010f, -0.0205f, 0.0028f, -0.0160f, -0.0012f, -0.0125f, -0.0035f);
            ZigZag(kb, Y(0.0240f) + 0.0003f, 0.0006f, 0.0235f, -0.0020f, 0.0185f, 0.0015f, 0.0145f, -0.0030f);
            ZigZag(kb, Y(0.0195f) + 0.0003f, 0.0006f, -0.0070f, 0.0250f, -0.0020f, 0.0200f, 0.0035f, 0.0235f, 0.0075f, 0.0170f);
            MakeCrack(kb);
        }

        // ================================================================== cinewhoop

        void BuildCine()
        {
            float X = Mathf.Abs(MotorXZ(1).x), Z = Mathf.Abs(MotorXZ(1).z);
            float ringOut = X * 0.88f, ringIn = ringOut - 0.0028f, ductH = 0.024f;
            Material[] mats;

            var B = new MeshBuilder();
            // short bridges where the ducts almost touch
            B.Mat(Plastic);
            float gap = Mathf.Max(0.002f, X - ringOut + 0.001f);
            B.Box(V(0f, Y(0.012f), Z), V(gap * 2f, 0.008f, 0.006f));
            B.Box(V(0f, Y(0.012f), -Z), V(gap * 2f, 0.008f, 0.006f));
            B.Box(V(X, Y(0.012f), 0f), V(0.006f, 0.008f, gap * 2f));
            B.Box(V(-X, Y(0.012f), 0f), V(0.006f, 0.008f, gap * 2f));
            // bottom plate between the ducts, boards on standoffs, top plate
            var outline = new[]
            {
                new Vector2(-0.012f, -0.038f), new Vector2(0.012f, -0.038f), new Vector2(0.017f, -0.020f), new Vector2(0.017f, 0.020f),
                new Vector2(0.012f, 0.038f), new Vector2(-0.012f, 0.038f), new Vector2(-0.017f, 0.020f), new Vector2(-0.017f, -0.020f),
            };
            B.Mat(Carbon);
            B.Slab(outline, Y(0.004f), Y(0.0065f));
            var top = new[]
            {
                new Vector2(-0.012f, -0.038f), new Vector2(0.012f, -0.038f), new Vector2(0.017f, -0.020f), new Vector2(0.017f, 0.016f),
                new Vector2(0.0105f, 0.024f), new Vector2(0.0105f, 0.043f), new Vector2(-0.0105f, 0.043f), new Vector2(-0.0105f, 0.024f),
                new Vector2(-0.017f, 0.016f), new Vector2(-0.017f, -0.020f),
            };
            B.Slab(top, Y(0.0195f), Y(0.0215f));
            B.Mat(Metal);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    B.Cyl(V(sx * 0.011f, Y(0.014f), sz * 0.0275f), 0.0022f, 0.0022f, 0.015f, 5, false, false);
                    B.Cyl(V(sx * 0.011f, Y(0.0218f), sz * 0.0275f), 0.0030f, 0.0030f, 0.0008f, 6, true, false);
                }
            B.Mat(Pcb);
            B.Box(V(0f, Y(0.00925f), -0.004f), V(0.025f, 0.0015f, 0.032f));
            B.Box(V(0f, Y(0.01425f), -0.004f), V(0.025f, 0.0015f, 0.032f));
            B.Mat(Copper);
            for (int k = 0; k < 5; k++)
            {
                B.Flat(V(-0.008f + 0.004f * k, Y(0.015f) + 0.0002f, 0.0095f), 0.0024f, 0.003f);
                B.Flat(V(-0.008f + 0.004f * k, Y(0.015f) + 0.0002f, -0.0175f), 0.0024f, 0.003f);
            }
            B.Mat(Black);
            B.Box(V(0.004f, Y(0.0155f), -0.003f), V(0.007f, 0.001f, 0.007f));
            // two cells side by side on top, strapped, with foam under them and a connector at the back
            B.Mat(Rubber);
            B.Box(V(0f, Y(0.02225f), 0.011f), V(0.020f, 0.0015f, 0.008f));
            B.Box(V(0f, Y(0.02225f), -0.017f), V(0.020f, 0.0015f, 0.008f));
            B.Mat(Cell);
            B.Box(V(-0.0053f, Y(0.0285f), -0.006f), V(0.0096f, 0.011f, 0.040f));
            B.Box(V(0.0053f, Y(0.0285f), -0.006f), V(0.0096f, 0.011f, 0.040f));
            B.Mat(Label);
            B.Box(V(-0.0053f, Y(0.0342f), -0.006f), V(0.0075f, 0.0004f, 0.028f));
            B.Box(V(0.0053f, Y(0.0342f), -0.006f), V(0.0075f, 0.0004f, 0.028f));
            B.Mat(Black);
            B.Box(V(0f, Y(0.0285f), -0.016f), V(0.0212f, 0.0118f, 0.006f));
            B.Box(V(0f, Y(0.0285f), 0.004f), V(0.0212f, 0.0118f, 0.006f));
            B.Mat(Trim);
            B.Box(V(0f, Y(0.0285f), -0.0285f), V(0.008f, 0.006f, 0.005f));
            // camera on the front shelf
            CameraPod(B, 0.010f, 0.010f, 0.012f, 0.0040f);
            var body = Finish(B, "cine body", out mats);
            Part("Body", root, Vector3.zero, Quaternion.identity, body, mats);

            // ducts: tall wall with a lip on top; a broken one keeps three quarters of the wall
            var gb = new MeshBuilder();
            gb.Mat(Plastic);
            gb.Ring(V(0f, ductH * 0.5f, 0f), ringOut, ringIn, ductH, 16, 0f, 360f, false);
            gb.Mat(Trim);
            gb.Annulus(V(0f, ductH + 0.0003f, 0f), ringOut, ringIn - 0.0008f, 16);
            Material[] gm;
            int guardTris = gb.TriangleCount;
            var guard = Finish(gb, "cine duct", out gm);
            var sb = new MeshBuilder();
            sb.Mat(Plastic);
            sb.Ring(V(0f, ductH * 0.5f, 0f), ringOut, ringIn, ductH, 10, -125f, 125f, false);
            sb.Mat(Trim);
            sb.Annulus(V(0f, ductH + 0.0003f, 0f), ringOut, ringIn - 0.0008f, 10, -125f, 125f);
            Material[] sm;
            var stub = Finish(sb, "cine duct chipped", out sm);

            for (int i = 0; i < 4; i++)
            {
                Vector3 m = MotorXZ(i);
                Vector3 pivot = V(m.x, yb, m.z);
                var cb = new MeshBuilder();
                cb.X = Matrix4x4.Translate(-pivot);
                cb.Mat(Plastic);
                for (int k = 0; k < 3; k++)       // three spokes hold the motor in the duct
                {
                    float a = (90f + 120f * k) * Mathf.Deg2Rad;
                    Vector3 e = V(m.x + Mathf.Cos(a) * (ringIn + 0.001f), Y(0.005f), m.z + Mathf.Sin(a) * (ringIn + 0.001f));
                    cb.Beam(V(m.x, Y(0.005f), m.z), e, 0.003f, 0.0025f);
                }
                cb.Mat(Black);
                cb.Cyl(V(m.x, Y(0.0035f), m.z), 0.0055f, 0.0055f, 0.002f, 8, false, false);
                cb.Mat(Bell);
                cb.Cyl(V(m.x, Y(0.010f), m.z), 0.0066f, 0.0064f, 0.008f, 10, true, false);
                cb.Mat(Metal);
                cb.Cyl(V(m.x, Y(0.0170f), m.z), 0.0010f, 0.0010f, 0.004f, 5, true, false);
                var cm = Finish(cb, "cine motor " + i, out mats);
                var c = MakeCorner(i, pivot, cm, mats, Y(0.0155f));
                c.guardFull = Part("Duct", c.kink, Vector3.zero, Quaternion.identity, guard, gm);
                float yaw = -Mathf.Atan2(-m.z, -m.x) * Mathf.Rad2Deg;
                c.guardStub = Part("Duct chipped", c.kink, Vector3.zero, Quaternion.Euler(0f, yaw, 0f), stub, sm);
                c.guardStub.SetActive(false);
            }

            TriangleCount += guardTris * 3;

            var kb = new MeshBuilder();
            ZigZag(kb, Y(0.0215f) + 0.0003f, 0.0013f, -0.0165f, -0.030f, -0.0125f, -0.018f, -0.0155f, -0.006f, -0.012f, 0.006f);
            ZigZag(kb, Y(0.0215f) + 0.0003f, 0.0013f, -0.008f, 0.030f, 0.000f, 0.036f, 0.007f, 0.031f, 0.010f, 0.040f);
            MakeCrack(kb);
        }

        // ================================================================== 5 inch

        void BuildFive()
        {
            Material[] mats;
            var B = new MeshBuilder();

            // battery under the frame: cell, label wrap and sticker, two straps; foam pads between cell and bottom plate
            B.Mat(Cell);
            B.Box(V(0f, Y(0.012f), -0.004f), V(0.032f, 0.024f, 0.074f));
            B.Mat(Label);
            B.Box(V(0f, Y(0.012f), -0.004f), V(0.0326f, 0.017f, 0.040f));
            B.Box(V(0f, Y(0.0243f), -0.004f), V(0.022f, 0.0004f, 0.040f));
            B.Mat(Black);
            B.Box(V(0f, Y(0.012f), -0.026f), V(0.0334f, 0.0252f, 0.009f));
            B.Box(V(0f, Y(0.012f), 0.014f), V(0.0334f, 0.0252f, 0.009f));
            B.Mat(Rubber);
            B.Box(V(0f, Y(0.0248f), -0.0135f), V(0.022f, 0.0016f, 0.011f));
            B.Box(V(0f, Y(0.0248f), 0.002f), V(0.022f, 0.0016f, 0.011f));

            // carbon: bottom plate, top plate, inner halves of the four arms
            B.Mat(Carbon);
            B.Slab(new[]
            {
                new Vector2(-0.017f, -0.060f), new Vector2(0.017f, -0.060f), new Vector2(0.027f, -0.030f), new Vector2(0.027f, 0.030f),
                new Vector2(0.017f, 0.036f), new Vector2(-0.017f, 0.036f), new Vector2(-0.027f, 0.030f), new Vector2(-0.027f, -0.030f),
            }, Y(0.0255f), Y(0.0285f));
            // top plate: two rails, a front bridge and a rear bridge, so the stack stays visible from above
            float yt0 = Y(0.0525f), yt1 = Y(0.0545f);
            B.Slab(new[] { new Vector2(-0.0145f, -0.030f), new Vector2(-0.024f, -0.030f), new Vector2(-0.024f, 0.026f), new Vector2(-0.0145f, 0.026f) }, yt0, yt1);
            B.Slab(new[] { new Vector2(0.0145f, -0.030f), new Vector2(0.024f, -0.030f), new Vector2(0.024f, 0.026f), new Vector2(0.0145f, 0.026f) }, yt0, yt1);
            B.Slab(new[]
            {
                new Vector2(-0.024f, 0.026f), new Vector2(-0.014f, 0.036f), new Vector2(0.014f, 0.036f), new Vector2(0.024f, 0.026f),
                new Vector2(0.024f, 0.016f), new Vector2(-0.024f, 0.016f),
            }, yt0, yt1);
            B.Slab(new[]
            {
                new Vector2(-0.024f, -0.022f), new Vector2(0.024f, -0.022f), new Vector2(0.024f, -0.030f), new Vector2(0.014f, -0.056f),
                new Vector2(-0.014f, -0.056f), new Vector2(-0.024f, -0.030f),
            }, yt0, yt1);
            const float kinkDist = 0.074f;
            for (int i = 0; i < 4; i++)
            {
                Vector3 d = MotorXZ(i).normalized;
                ArmSlab(B, d, 0.012f, kinkDist + 0.001f, 0.0145f, 0.0125f, Y(0.0285f), Y(0.0335f));
            }

            // standoffs and screws
            B.Mat(Metal);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    B.Cyl(V(sx * 0.0185f, Y(0.043f), sz * 0.0185f), 0.0028f, 0.0028f, 0.019f, 6, false, false);
                    B.Cyl(V(sx * 0.0185f, Y(0.0549f), sz * 0.0185f), 0.0034f, 0.0034f, 0.001f, 6, true, false);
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
            for (int k = 0; k < 4; k++)
            {
                B.Flat(V(-0.0105f + 0.007f * k, Y(0.0471f) + 0.0002f, 0.0125f), 0.0025f, 0.0028f);
                B.Flat(V(-0.0105f + 0.007f * k, Y(0.0471f) + 0.0002f, -0.0125f), 0.0025f, 0.0028f);
            }
            B.Mat(Black);
            B.Cyl(V(0f, Y(0.0418f), -0.0175f), 0.0045f, 0.0045f, 0.0074f, 8, false, false);
            B.Box(V(0.003f, Y(0.0475f), -0.002f), V(0.0075f, 0.0010f, 0.0075f));
            // power leads from the ESC to the battery connector at the back
            B.Mat(Red);
            B.Rod(V(0.003f, Y(0.0383f), -0.0135f), V(0.003f, Y(0.0383f), -0.052f), 0.0007f, 4);
            B.Rod(V(0.003f, Y(0.0383f), -0.052f), V(0.003f, Y(0.0295f), -0.0645f), 0.0007f, 4);
            B.Rod(V(0.0f, Y(0.0295f), -0.0645f), V(0f, Y(0.0125f), -0.0415f), 0.0007f, 4);
            B.Mat(Black);
            B.Rod(V(-0.003f, Y(0.0383f), -0.0135f), V(-0.003f, Y(0.0383f), -0.052f), 0.0007f, 4);
            B.Rod(V(-0.003f, Y(0.0383f), -0.052f), V(-0.003f, Y(0.0295f), -0.0645f), 0.0007f, 4);
            B.Mat(Trim);
            B.Box(V(0f, Y(0.0295f), -0.0665f), V(0.009f, 0.006f, 0.006f));

            // FPV camera in a carbon cage at the front
            CameraPod(B, 0.018f, 0.018f, 0.017f, 0.0065f);
            {
                var old = B.X;
                var f = spec.frame;
                B.X = old * Matrix4x4.TRS(V(0f, f.cameraUp, f.cameraForward), Quaternion.Euler(-f.cameraTiltDeg, 0f, 0f), Vector3.one);
                B.Mat(Carbon);
                B.Box(V(0.0102f, 0f, -0.011f), V(0.0022f, 0.022f, 0.020f));
                B.Box(V(-0.0102f, 0f, -0.011f), V(0.0022f, 0.022f, 0.020f));
                B.X = old;
            }

            // VTX antenna: printed base and a thin rod leaning back
            B.Mat(Black);
            B.Box(V(0f, Y(0.0585f), -0.054f), V(0.008f, 0.008f, 0.012f));
            Vector3 aDir = V(0f, 0.40f, -1f).normalized;
            Vector3 aBase = V(0f, Y(0.0615f), -0.056f);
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
                ArmSlab(cb, d, kinkDist - 0.001f, tip, 0.0125f, 0.0115f, Y(0.0285f), Y(0.0335f));
                cb.Cyl(V(m.x, Y(0.031f), m.z), 0.0125f, 0.0125f, 0.005f, 10, true, false);
                cb.Mat(Black);
                cb.Cyl(V(m.x, Y(0.0343f), m.z), 0.0112f, 0.0112f, 0.0016f, 10, false, false);
                cb.Mat(Bell);
                cb.Cyl(V(m.x, Y(0.0414f), m.z), 0.0140f, 0.0136f, 0.0125f, 10, true, false);
                cb.Mat(Metal);
                cb.Cyl(V(m.x, Y(0.0484f), m.z), 0.0105f, 0.0105f, 0.0016f, 10, true, false);
                cb.Cyl(V(m.x, Y(0.0547f), m.z), 0.0045f, 0.0045f, 0.0025f, 8);
                var cm = Finish(cb, "five arm " + i, out mats);
                MakeCorner(i, pivot, cm, mats, Y(0.0512f));
            }

            var kb = new MeshBuilder();
            ZigZag(kb, Y(0.0545f) + 0.0003f, 0.0013f, -0.018f, -0.050f, -0.008f, -0.040f, -0.002f, -0.045f, 0.006f, -0.033f, 0.012f, -0.040f);
            ZigZag(kb, Y(0.0545f) + 0.0003f, 0.0013f, 0.0150f, -0.004f, 0.0195f, -0.001f, 0.0235f, 0.006f);
            ZigZag(kb, Y(0.0545f) + 0.0003f, 0.0013f, -0.010f, 0.020f, -0.002f, 0.026f, 0.006f, 0.022f, 0.013f, 0.032f);
            MakeCrack(kb);
        }
    }
}
