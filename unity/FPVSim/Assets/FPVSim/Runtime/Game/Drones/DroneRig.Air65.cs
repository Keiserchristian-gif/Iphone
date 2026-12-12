using System.Collections.Generic;
using UnityEngine;
using static FPVSim.Game.DroneMaterials;

namespace FPVSim.Game
{
    // "Air65 II": 65 mm 1S brushless whoop, built after product photos (looking and measuring only; no names, logos, prints or photo
    // textures; docs/drohnen/AIR65_MESSUNG.md has the measured proportions). Four thin pale-blue, slightly see-through soft duct rings in a
    // 2x2 layout joined by small bridges; each ring holds a motor mount on three spokes; silver 0702 motors with a blue foot and clear
    // 3-blade props with a bulb-shaped hub. The square black flight controller board sits turned by 45 degrees (corners to the front,
    // back, left and right) on four posts in the middle, a ribbon of three thick black wires leads from the middle of each board edge to
    // a motor. One milky see-through soft holder: a round cradle round the camera at the front corner, two curved wings along the front
    // edges and a thin strip round the back of the board, an eye for the thick black antenna. The 1S pack lies lengthwise over it in a
    // light-blue soft frame, plug at the back. Heights are relative to the frame's underside.
    public sealed partial class DroneRig
    {
        /// <summary>A flat ribbon (width w, thickness t) following the points p; the cross-section stays horizontal.</summary>
        static void Ribbon(MeshBuilder b, IList<Vector3> p, float w, float t)
        {
            int n = p.Count;
            var c = new Vector3[n, 4];
            var side = new Vector3[n];
            var dirs = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 d = p[Mathf.Min(i + 1, n - 1)] - p[Mathf.Max(i - 1, 0)];
                d.y = 0f;
                d = d.sqrMagnitude < 1e-12f ? Vector3.forward : d.normalized;
                dirs[i] = d;
                Vector3 s = new Vector3(d.z, 0f, -d.x);
                side[i] = s;
                Vector3 up = Vector3.up * (t * 0.5f);
                c[i, 0] = p[i] - s * (w * 0.5f) + up; c[i, 1] = p[i] + s * (w * 0.5f) + up;
                c[i, 2] = p[i] + s * (w * 0.5f) - up; c[i, 3] = p[i] - s * (w * 0.5f) - up;
            }
            for (int i = 0; i + 1 < n; i++)
            {
                b.Quad(c[i, 0], c[i, 1], c[i + 1, 1], c[i + 1, 0], Vector3.up);
                b.Quad(c[i, 3], c[i, 2], c[i + 1, 2], c[i + 1, 3], Vector3.down);
                b.Quad(c[i, 0], c[i + 1, 0], c[i + 1, 3], c[i, 3], -side[i]);
                b.Quad(c[i, 1], c[i + 1, 1], c[i + 1, 2], c[i, 2], side[i]);
            }
            b.Quad(c[0, 0], c[0, 1], c[0, 2], c[0, 3], -dirs[0]);
            b.Quad(c[n - 1, 0], c[n - 1, 1], c[n - 1, 2], c[n - 1, 3], dirs[n - 1]);
        }

        /// <summary>Catmull-Rom smoothing of a polyline (sub points per segment).</summary>
        static List<Vector3> Curve(Vector3[] k, int sub)
        {
            var r = new List<Vector3>();
            for (int i = 0; i + 1 < k.Length; i++)
            {
                Vector3 p0 = k[Mathf.Max(i - 1, 0)], p1 = k[i], p2 = k[i + 1], p3 = k[Mathf.Min(i + 2, k.Length - 1)];
                for (int s = 0; s < sub; s++)
                {
                    float u = s / (float)sub, u2 = u * u, u3 = u2 * u;
                    r.Add(0.5f * (2f * p1 + (-p0 + p2) * u + (2f * p0 - 5f * p1 + 4f * p2 - p3) * u2 + (-p0 + 3f * p1 - 3f * p2 + p3) * u3));
                }
            }
            r.Add(k[k.Length - 1]);
            return r;
        }

        /// <summary>Photo tour only: the 65 mm whoop without its pack (the product picture of the bare frame).</summary>
        public static bool PhotoNoPack;

        void BuildAir65()
        {
            float X = Mathf.Abs(MotorXZ(1).x), Z = Mathf.Abs(MotorXZ(1).z);
            // ring: 36 mm outside, 0.9 mm wall, 4.8 mm high, its top 0.8 mm above the prop plane
            float ringOut = 0.0180f, ringIn = ringOut - 0.0009f, ringH = 0.0050f, ringY0 = 0.0026f;
            float boardY0 = 0.0125f, boardY1 = 0.0140f, hd = 0.0184f;         // the board: 26 mm square, corners to the front, back, left, right
            float propY = 0.0076f;
            Material[] mats;
            var B = new MeshBuilder { BakeShade = true };

            // ---- frame: posts and a small cross under the board, thin beams to the motor mounts, bridges between neighbouring rings
            B.Mat(Plastic);
            B.Slab(new[] { new Vector2(-0.0190f, -0.0026f), new Vector2(0.0190f, -0.0026f), new Vector2(0.0190f, 0.0026f), new Vector2(-0.0190f, 0.0026f) }, Y(0.0058f), Y(0.0072f));
            B.Slab(new[] { new Vector2(-0.0026f, -0.0190f), new Vector2(0.0026f, -0.0190f), new Vector2(0.0026f, 0.0190f), new Vector2(-0.0026f, 0.0190f) }, Y(0.0058f), Y(0.0072f));
            for (int i = 0; i < 4; i++)
            {
                Vector3 m = MotorXZ(i);
                B.Beam(V(0f, Y(0.0040f), 0f), V(m.x, Y(0.0040f), m.z), 0.0030f, 0.0016f);
            }
            var corners = new[] { new Vector2(0f, hd - 0.0029f), new Vector2(hd - 0.0029f, 0f), new Vector2(0f, -hd + 0.0029f), new Vector2(-hd + 0.0029f, 0f) };
            foreach (var cn in corners)
                B.Cyl(V(cn.x, Y((0.0064f + boardY0) * 0.5f), cn.y), 0.0017f, 0.0017f, boardY0 - 0.0064f, 8, false, false);
            float yBr = ringY0 + ringH * 0.5f;
            for (int sx = -1; sx <= 1; sx += 2)
            {
                var o0 = B.X;                                                          // oval links between neighbouring rings
                B.X = o0 * Matrix4x4.TRS(V(sx * X, 0f, 0f), Quaternion.identity, new Vector3(1f, 1f, 1.55f));
                B.Ring(V(0f, Y(yBr), 0f), 0.0072f, 0.0059f, ringH * 0.8f, 20);
                B.X = o0 * Matrix4x4.TRS(V(0f, 0f, sx * Z), Quaternion.identity, new Vector3(1.55f, 1f, 1f));
                B.Ring(V(0f, Y(yBr), 0f), 0.0072f, 0.0059f, ringH * 0.8f, 20);
                B.X = o0;
                B.Cyl(V(sx * X, Y(ringY0 + ringH + 0.0003f), 0f), 0.0028f, 0.0028f, 0.0006f, 10, true, false);     // eyes on the bridges
                B.Cyl(V(0f, Y(ringY0 + ringH + 0.0003f), sx * Z), 0.0028f, 0.0028f, 0.0006f, 10, true, false);
            }

            // ---- the board (black, turned by 45 degrees) with chips, pads, two white connectors and the red antenna wire
            B.Mat(Pcb);
            B.Slab(new[] { new Vector2(0f, hd), new Vector2(hd, 0f), new Vector2(0f, -hd), new Vector2(-hd, 0f) }, Y(boardY0), Y(boardY1));
            B.Mat(Black);
            B.Box(V(0.0035f, Y(boardY1 + 0.0005f), 0.0020f), V(0.0070f, 0.0010f, 0.0060f));
            B.Box(V(-0.0060f, Y(boardY1 + 0.0004f), -0.0050f), V(0.0044f, 0.0008f, 0.0044f));
            B.Box(V(0.0070f, Y(boardY1 + 0.0004f), -0.0070f), V(0.0036f, 0.0008f, 0.0036f));
            B.Mat(Copper);
            for (int k = 0; k < 5; k++)
                B.Flat(V(-0.0070f + 0.0034f * k, Y(boardY1) + 0.0001f, 0.0090f - 0.0034f * k), 0.0014f, 0.0014f);
            B.Mat(White);
            B.Box(V(-0.0100f, Y(boardY1 + 0.0015f), -0.0095f), V(0.0042f, 0.0030f, 0.0050f));
            B.Box(V(0.0100f, Y(boardY1 + 0.0015f), -0.0095f), V(0.0042f, 0.0030f, 0.0050f));
            B.Mat(Red);
            B.Rod(V(-0.0090f, Y(boardY1 + 0.0010f), -0.0030f), V(0.0105f, Y(boardY1 + 0.0010f), 0.0050f), 0.0003f, 4);

            // ---- the milky soft holder: round cradle round the camera, two wings along the front edges, a strip round the back, an eye
            // for the antenna, a screw in every corner
            B.Mat(Trim);
            var f = spec.frame;
            {
                var old = B.X;
                B.X = old * Matrix4x4.TRS(V(0f, f.cameraUp, f.cameraForward), Quaternion.Euler(-f.cameraTiltDeg, 0f, 0f), Vector3.one)
                          * Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(90f, 0f, 0f), Vector3.one);
                B.Cyl(V(0f, -0.0034f, 0f), 0.0070f, 0.0049f, 0.0068f, 18, false, false);        // flared basket round the camera, wider at the back
                B.Cyl(V(0f, -0.0034f, 0f), 0.0061f, 0.0040f, 0.0068f, 18, false, false);
                B.Ring(V(0f, 0.0001f, 0f), 0.0052f, 0.0037f, 0.0010f, 18);          // lip round the lens
                B.Ring(V(0f, -0.0069f, 0f), 0.0070f, 0.0060f, 0.0010f, 18);         // back rim
                B.X = old;
            }
            float wy = boardY1 + 0.0011f;
            foreach (int s in new[] { -1, 1 })
            {
                var wing = Curve(new[]
                {
                    V(s * 0.0048f, Y(wy + 0.0016f), 0.0160f), V(s * 0.0085f, Y(wy + 0.0006f), 0.0128f),
                    V(s * 0.0125f, Y(wy), 0.0070f), V(s * 0.0158f, Y(wy), 0.0012f),
                }, 8);
                Ribbon(B, wing, 0.0034f, 0.0020f);
                B.Cyl(V(s * (hd - 0.0029f), Y(wy), 0f), 0.0033f, 0.0033f, 0.0020f, 10, true, true);        // ears round the side screws
            }
            B.Cyl(V(0f, Y(wy), -(hd - 0.0029f)), 0.0033f, 0.0033f, 0.0020f, 10, true, true);
            Ribbon(B, Curve(new[]
            {
                V(-0.0158f, Y(wy), -0.0012f), V(-0.0105f, Y(wy), -0.0085f), V(0f, Y(wy), -0.0152f), V(0.0105f, Y(wy), -0.0085f), V(0.0158f, Y(wy), -0.0012f),
            }, 4), 0.0030f, 0.0018f);
            B.Cyl(V(0.0112f, Y(0.0172f), 0.0040f), 0.0031f, 0.0031f, 0.0058f, 12, true, true);              // the eye round the antenna's foot
            Ribbon(B, Curve(new[] { V(0f, Y(0.0170f), 0.0180f), V(0.0050f, Y(0.0172f), 0.0115f), V(0.0112f, Y(0.0172f), 0.0045f) }, 8), 0.0016f, 0.0052f);   // the wall from the basket back to the eye
            B.Mat(Black);
            foreach (var cn in corners)
                B.Cyl(V(cn.x, Y(wy + 0.0016f), cn.y), 0.0016f, 0.0016f, 0.0012f, 8);
            CameraPod(B, 0.0088f, 0.0088f, 0.0090f, 0.0034f);

            // ---- antenna: a thick black sleeve rising from the eye, leaning back and to the right, with a wider boot at the foot
            {
                Vector3 a0 = V(0.0112f, Y(0.0196f), 0.0040f);
                Vector3 dir = V(0.22f, 0.56f, -0.80f).normalized;
                B.Mat(Black);
                B.Rod(a0, a0 + dir * 0.0300f, 0.0017f, 10);
                B.Cyl(a0 + dir * 0.0025f, 0.0025f, 0.0019f, 0.0050f, 10, true, true);
            }

            // ---- the 1S pack (64 x 10 x 5.6 mm for 320 mAh) lengthwise over the holder, a light-blue soft frame, the plug behind it
            if (!PhotoNoPack)
            {
                float packL = Mathf.Clamp(spec.battery.mass / 0.0082f * 0.054f, 0.042f, 0.070f);
                float cz = 0.0165f - packL * 0.5f, py = 0.0205f, pt = 0.0052f, pw = 0.0100f;
                B.Mat(Rubber);
                B.Box(V(0f, Y((boardY1 + py) * 0.5f), -0.0070f), V(0.0066f, py - boardY1, 0.0340f));                  // foam block between board and pack
                B.Mat(Black);
                B.Box(V(0f, Y(py + pt * 0.5f), cz), V(pw, pt, packL));
                float top = py + pt;
                B.Mat(PackGreen);                                                                                     // neon pattern on the top face (no print)
                float zs = cz - packL * 0.5f + 0.0020f, ze = cz + packL * 0.5f - 0.0020f;
                B.Box(V(0f, Y(top + 0.0001f), (zs + ze) * 0.5f), V(pw - 0.0012f, 0.0004f, ze - zs));
                float xl = -pw * 0.5f + 0.0006f, xr = pw * 0.5f - 0.0006f, sh = 0.0075f;
                for (float z0 = zs + 0.0012f; z0 + sh + 0.0030f < ze; z0 += 0.0105f)
                {
                    B.Mat(Black);
                    B.Quad(V(xl, Y(top + 0.0004f), z0), V(xr, Y(top + 0.0004f), z0 + sh), V(xr, Y(top + 0.0004f), z0 + sh + 0.0030f), V(xl, Y(top + 0.0004f), z0 + 0.0030f), Vector3.up);
                    B.Mat(PackYellow);
                    B.Quad(V(xl, Y(top + 0.0004f), z0 + 0.0052f), V(xr, Y(top + 0.0004f), z0 + 0.0052f + sh), V(xr, Y(top + 0.0004f), z0 + sh + 0.0064f), V(xl, Y(top + 0.0004f), z0 + 0.0064f), Vector3.up);
                }
                B.Mat(Black);
                B.Box(V(0f, Y(py + pt * 0.5f), cz - packL * 0.5f - 0.0034f), V(pw + 0.0004f, pt + 0.0004f, 0.0068f));      // the pack's end block
                B.Mat(White);
                B.Box(V(0f, Y(py - 0.0016f), cz - packL * 0.5f - 0.0046f), V(0.0068f, 0.0044f, 0.0072f));               // plug below it
                B.Mat(Plastic);                                                                                          // the soft frame round pack and foam, a cross on top
                float lz = cz + packL * 0.10f, lw = 0.0044f, th = 0.0011f;
                float yLo = boardY1 + 0.0010f, yHi = top + th;
                B.Box(V(0f, Y(yHi - th * 0.5f), lz), V(pw + 2f * th + 0.0006f, th, lw));
                for (int sx = -1; sx <= 1; sx += 2)
                    B.Box(V(sx * (pw * 0.5f + th * 0.5f + 0.0003f), Y((yHi + yLo) * 0.5f), lz), V(th, yHi - yLo, lw));
                B.Box(V(0f, Y(yLo + th * 0.5f), lz), V(pw + 2f * th + 0.0006f, th, lw));
                B.Beam(V(-pw * 0.5f, Y(yHi + 0.0001f), lz - lw * 0.4f), V(pw * 0.5f, Y(yHi + 0.0001f), lz + lw * 0.4f), 0.0008f, 0.0004f);
                B.Beam(V(-pw * 0.5f, Y(yHi + 0.0001f), lz + lw * 0.4f), V(pw * 0.5f, Y(yHi + 0.0001f), lz - lw * 0.4f), 0.0008f, 0.0004f);
            }

            // ---- motor leads: a ribbon of three black wires from the middle of every board edge, arching to a short thick sleeve at the mount
            B.Mat(Black);
            for (int i = 0; i < 4; i++)
            {
                Vector3 m = MotorXZ(i);
                float sx = Mathf.Sign(m.x), sz = Mathf.Sign(m.z);
                Vector3 dirOut = new Vector3(sx, 0f, sz).normalized;
                Vector3 side = new Vector3(-dirOut.z, 0f, dirOut.x);
                Vector3 a = V(sx * hd * 0.5f, Y(boardY0 + 0.0007f), sz * hd * 0.5f);
                Vector3 e = V(m.x - dirOut.x * 0.0058f, Y(0.0058f), m.z - dirOut.z * 0.0058f);
                var path = Curve(new[]
                {
                    a, a + dirOut * 0.0030f + Vector3.up * (Y(0.0136f) - a.y), Vector3.Lerp(a, e, 0.55f) + Vector3.up * (Y(0.0102f) - Vector3.Lerp(a, e, 0.55f).y), e + (a - e).normalized * 0.0030f + Vector3.up * 0.0014f, e,
                }, 4);
                for (int k = 1; k + 1 < path.Count; k++) path[k] += side * (0.0030f * Mathf.Sin(Mathf.PI * k / (path.Count - 1)));   // the bundle bows sideways
                for (int w = -1; w <= 1; w++)
                    for (int k = 0; k + 1 < path.Count; k++)
                        B.Rod(path[k] + side * (w * 0.0012f), path[k + 1] + side * (w * 0.0012f), 0.0006f, 4);
                B.Rod(e + (a - e).normalized * 0.0040f, e, 0.0021f, 6);                                       // the sleeve
            }

            var body = Finish(B, "air65 body", out mats);
            Part("Body", root, Vector3.zero, Quaternion.identity, body, mats);

            // ---- the four corners: motor on its mount, the duct ring with three spokes and two feet (one mesh per corner)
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
                cb.Mat(Plastic);                                                                    // the blue mount with three screws
                cb.Cyl(V(m.x, Y(0.0027f), m.z), 0.0052f, 0.0052f, 0.0010f, 14, true, false);
                cb.Mat(Black);
                for (int k = 0; k < 3; k++)
                {
                    float u = (k * 120f + 90f) * Mathf.Deg2Rad;
                    cb.Cyl(V(m.x + Mathf.Cos(u) * 0.0036f, Y(0.0033f), m.z + Mathf.Sin(u) * 0.0036f), 0.0007f, 0.0007f, 0.0006f, 6, true, false);
                }
                cb.Mat(BellBlue);
                cb.Cyl(V(m.x, Y(0.0066f), m.z), 0.0038f, 0.0038f, 0.0008f, 14, true, false);                  // cyan band on the bell
                cb.Cyl(V(m.x, Y(0.0036f), m.z), 0.0038f, 0.0038f, 0.0008f, 12, false, false);
                cb.Mat(Metal);
                cb.Cyl(V(m.x, Y(0.0054f), m.z), 0.0036f, 0.0036f, 0.0028f, 14, true, false);
                cb.Mat(Black);
                cb.Cyl(V(m.x, Y(0.0071f), m.z), 0.0011f, 0.0011f, 0.0007f, 6, true, false);
                var cm = Finish(cb, "air65 motor " + i, out mats);
                var c = MakeCorner(i, pivot, cm, mats, Y(propY));

                var gb = new MeshBuilder { BakeShade = true };
                gb.Mat(Plastic);
                gb.Ring(V(0f, ringY0 + ringH * 0.5f, 0f), ringOut, ringIn, ringH, 32, 0f, 360f, true);
                gb.Ring(V(0f, ringY0 + ringH - 0.0005f, 0f), ringOut + 0.0002f, ringIn - 0.0004f, 0.0010f, 32, 0f, 360f, true);     // the rim on top
                var spokes = new[]
                {
                    new Vector3(-sx, 0f, -sz).normalized,                                                     // diagonally in towards the centre
                    Quaternion.Euler(0f, 120f, 0f) * new Vector3(-sx, 0f, -sz).normalized,
                    Quaternion.Euler(0f, -120f, 0f) * new Vector3(-sx, 0f, -sz).normalized,
                };
                foreach (var d in spokes)
                    gb.Beam(V(d.x * 0.0040f, 0.0033f, d.z * 0.0040f), V(d.x * (ringIn - 0.0002f), ringY0 + ringH * 0.40f, d.z * (ringIn - 0.0002f)), 0.0015f, 0.0011f);
                Vector3 outDir = new Vector3(sx, 0f, sz).normalized;
                foreach (float ang in new[] { 38f, -38f })
                {
                    Vector3 d = Quaternion.Euler(0f, ang, 0f) * outDir;
                    gb.Cyl(V(d.x * (ringOut - 0.0007f), ringY0 * 0.5f, d.z * (ringOut - 0.0007f)), 0.0026f, 0.0026f, ringY0, 3, true, false);   // small feet under the ring
                }
                Material[] gm;
                var guard = Finish(gb, "air65 guard " + i, out gm);
                c.guardFull = Part("Guard", c.kink, Vector3.zero, Quaternion.identity, guard, gm);
                float yaw = -Mathf.Atan2(-m.z, -m.x) * Mathf.Rad2Deg;       // the stub stays on the side facing the frame
                c.guardStub = Part("Guard broken", c.kink, Vector3.zero, Quaternion.Euler(0f, yaw, 0f), stub, sm);
                c.guardStub.SetActive(false);
            }

            // cracks: across the board (shown after a hard hit)
            var kb = new MeshBuilder();
            ZigZag(kb, Y(boardY1) + 0.0004f, 0.0005f, -0.0060f, 0.0080f, -0.0020f, 0.0020f, 0.0020f, 0.0050f, 0.0070f, -0.0040f);
            MakeCrack(kb);
        }
    }
}
