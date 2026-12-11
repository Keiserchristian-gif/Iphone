using UnityEngine;
using static FPVSim.Game.DroneMaterials;

namespace FPVSim.Game
{
    // The three built-in drone shapes, built from code only (no model files, no textures, no names or logos on the parts):
    //   Whoop = 75 mm class (Meteor75 Pro 2): plastic prop guards, canopy with the camera in front, battery on top.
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

        // ================================================================== whoop

        void BuildWhoop()
        {
            float X = Mathf.Abs(MotorXZ(1).x), Z = Mathf.Abs(MotorXZ(1).z);
            float ringOut = X * 0.925f, ringIn = ringOut - 0.0018f, ringH = 0.018f;
            Material[] mats;

            var B = new MeshBuilder();
            // bottom frame: an X of plastic beams and a small centre plate, hidden under the motors
            B.Mat(Plastic);
            B.Beam(V(-X, Y(0.003f), -Z), V(X, Y(0.003f), Z), 0.0045f, 0.003f);
            B.Beam(V(-X, Y(0.003f), Z), V(X, Y(0.003f), -Z), 0.0045f, 0.003f);
            B.Box(V(0f, Y(0.003f), 0f), V(0.028f, 0.003f, 0.036f));
            // flight controller board with solder pads and a capacitor
            B.Mat(Pcb);
            B.Box(V(0f, Y(0.0078f), -0.003f), V(0.026f, 0.0016f, 0.030f));
            B.Mat(Copper);
            for (int k = 0; k < 6; k++) B.Flat(V(-0.010f + 0.004f * k, Y(0.0086f) + 0.0002f, -0.0165f), 0.0025f, 0.003f);
            B.Flat(V(-0.0115f, Y(0.0086f) + 0.0002f, 0.004f), 0.003f, 0.004f);
            B.Flat(V(0.0115f, Y(0.0086f) + 0.0002f, 0.004f), 0.003f, 0.004f);
            B.Mat(Black);
            B.Cyl(V(0.008f, Y(0.0106f), -0.007f), 0.0025f, 0.0025f, 0.004f, 6);
            // canopy over the front half of the board
            B.Mat(Trim);
            B.Slab(new[] { new Vector2(-0.0115f, -0.004f), new Vector2(0.0115f, -0.004f), new Vector2(0.0095f, 0.019f), new Vector2(-0.0095f, 0.019f) },
                Y(0.009f), Y(0.0165f), false);
            // camera in the nose
            CameraPod(B, 0.0105f, 0.0105f, 0.0125f, 0.0042f);
            // battery on top: cell, label wrap, foam pads under it, leads
            B.Mat(Cell);
            B.Box(V(0f, Y(0.0218f), -0.010f), V(0.0145f, 0.0075f, 0.034f));
            B.Mat(Label);
            B.Box(V(0f, Y(0.0255f) + 0.0002f, -0.011f), V(0.0125f, 0.0004f, 0.024f));
            B.Box(V(0.00735f, Y(0.0218f), -0.011f), V(0.0004f, 0.0055f, 0.024f));
            B.Box(V(-0.00735f, Y(0.0218f), -0.011f), V(0.0004f, 0.0055f, 0.024f));
            B.Mat(Rubber);
            B.Box(V(0f, Y(0.01725f), 0.002f), V(0.010f, 0.0015f, 0.006f));
            B.Box(V(0f, Y(0.0133f), -0.011f), V(0.010f, 0.0094f, 0.006f));
            B.Mat(Red);
            B.Rod(V(0.0025f, Y(0.0215f), -0.0272f), V(0.0025f, Y(0.0088f), -0.0215f), 0.0006f, 4);
            B.Mat(Black);
            B.Rod(V(-0.0025f, Y(0.0215f), -0.0272f), V(-0.0025f, Y(0.0088f), -0.0215f), 0.0006f, 4);
            var body = Finish(B, "whoop body", out mats);
            Part("Body", root, Vector3.zero, Quaternion.identity, body, mats);

            // guards: one whole ring and one broken stub, shared by the four corners
            var gb = new MeshBuilder();
            gb.Mat(Plastic);
            gb.Ring(V(0f, ringH * 0.5f, 0f), ringOut, ringIn, ringH, 16, 0f, 360f, false);
            Material[] gm;
            int guardTris = gb.TriangleCount;
            var guard = Finish(gb, "whoop guard", out gm);
            var sb = new MeshBuilder();
            sb.Mat(Plastic);
            sb.Ring(V(0f, ringH * 0.5f, 0f), ringOut, ringIn, ringH, 4, -50f, 50f, true);
            Material[] sm;
            var stub = Finish(sb, "whoop guard stub", out sm);

            for (int i = 0; i < 4; i++)
            {
                Vector3 m = MotorXZ(i);
                Vector3 pivot = V(m.x, yb, m.z);
                var cb = new MeshBuilder();
                cb.X = Matrix4x4.Translate(-pivot);
                cb.Mat(Black);
                cb.Cyl(V(m.x, Y(0.0040f), m.z), 0.0042f, 0.0042f, 0.0015f, 8, false, false);
                cb.Mat(Bell);
                cb.Cyl(V(m.x, Y(0.0075f), m.z), 0.0058f, 0.0056f, 0.006f, 10, true, false);
                cb.Mat(Metal);
                cb.Cyl(V(m.x, Y(0.0126f), m.z), 0.0009f, 0.0009f, 0.004f, 5, true, false);
                var cm = Finish(cb, "whoop motor " + i, out mats);
                var c = MakeCorner(i, pivot, cm, mats, Y(0.0118f));
                c.guardFull = Part("Guard", c.kink, Vector3.zero, Quaternion.identity, guard, gm);
                float yaw = -Mathf.Atan2(-m.z, -m.x) * Mathf.Rad2Deg;       // the stub stays on the side facing the frame
                c.guardStub = Part("Guard broken", c.kink, Vector3.zero, Quaternion.Euler(0f, yaw, 0f), stub, sm);
                c.guardStub.SetActive(false);
            }

            TriangleCount += guardTris * 3;     // the guard mesh is shared, drawn four times

            var kb = new MeshBuilder();
            ZigZag(kb, Y(0.0165f) + 0.0003f, 0.0012f, -0.008f, 0.008f, -0.002f, 0.013f, 0.004f, 0.010f, 0.0085f, 0.0175f);
            ZigZag(kb, Y(0.0086f) + 0.0003f, 0.0012f, -0.0115f, -0.016f, -0.009f, -0.011f, -0.011f, -0.006f);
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
