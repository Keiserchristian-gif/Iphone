using UnityEngine;

namespace FPVSim.EditorTools
{
    /// <summary>The horse: a walking charger with the left foreleg raised and the head drawn in (photos deutsches_eck_00, _03, _04).</summary>
    public static partial class DenkmalFigur
    {
        static readonly Vector3 X = Vector3.right;

        // patina of the parts (0 = brown bronze, 1 = verdigris): the horse's body is chocolate brown in the photos, its head is green
        const float PBody = 0.10f, PHead = 0.55f, PLeg = 0.16f, PMane = 0.30f, PTack = 0.22f;

        static void Horse(FigMesh m)
        {
            // ---------------------------------------------------------------- barrel and croup
            Sweep(m, new[]
            {
                S(0f, 6.30f, -4.35f, 0.80f, 1.10f),
                S(0f, 6.40f, -3.70f, 1.30f, 1.65f).Pw(2.3f),
                S(0f, 6.15f, -2.20f, 1.38f, 1.92f).Pw(2.4f),
                S(0f, 6.00f, -0.60f, 1.34f, 2.04f).Pw(2.5f),
                S(0f, 6.00f, 1.00f, 1.34f, 2.10f).Pw(2.5f),
                S(0f, 6.15f, 2.50f, 1.42f, 2.00f).Pw(2.4f),
                S(0f, 6.10f, 3.45f, 1.15f, 1.70f),
            }, 22, 3, X, PBody, Auto, Auto);
            foreach (float sd in new[] { -1f, 1f })
            {
                Ell(m, P(sd * 1.05f, 6.0f, 2.45f), P(0.1f * sd, -0.5f, 0.9f), 1.7f, 0.50f, 0.82f, PBody, 14);      // shoulder
                Ell(m, P(sd * 1.0f, 6.0f, -3.1f), P(0f, 0.3f, 1f), 1.7f, 0.78f, 1.15f, PBody, 14);               // haunch / thigh
            }
            Ell(m, P(0f, 8.0f, 2.1f), P(0f, 0.15f, 1f), 1.0f, 0.55f, 0.42f, PBody, 12);                          // withers

            // ---------------------------------------------------------------- neck, head
            Sweep(m, new[]
            {
                S(0f, 7.00f, 1.60f, 1.00f, 1.40f),
                S(0f, 8.40f, 2.90f, 0.82f, 1.10f),
                S(0f, 9.55f, 4.30f, 0.66f, 0.92f),
                S(0f, 10.25f, 5.40f, 0.54f, 0.68f),
            }, 18, 3, X, PBody + 0.18f, 0f, Auto);
            HorseHead(m);
            Mane(m);
            Tack(m);

            // ---------------------------------------------------------------- legs
            // right fore, standing
            Limb(m, new[]
            {
                S(0.95f, 5.7f, 2.5f, 0.64f, 0.72f), S(0.95f, 4.3f, 2.55f, 0.52f, 0.58f), S(0.95f, 2.9f, 2.6f, 0.40f, 0.46f),
                S(0.95f, 2.15f, 2.62f, 0.39f, 0.46f).Off(0f, 0.04f), S(0.95f, 1.75f, 2.6f, 0.26f, 0.29f), S(0.95f, 1.1f, 2.62f, 0.24f, 0.27f),
                S(0.95f, 0.76f, 2.67f, 0.31f, 0.34f), S(0.96f, 0.46f, 2.78f, 0.23f, 0.25f)
            }, P(0.96f, 0.46f, 2.78f), P(0.97f, 0f, 3.1f), 0.33f, 0.28f, 0.47f, 0.54f, true);
            // left fore, raised: the forearm swings forward, the knee is bent, the cannon hangs
            Limb(m, new[]
            {
                S(-0.95f, 5.7f, 2.4f, 0.62f, 0.70f), S(-0.95f, 5.4f, 2.7f, 0.54f, 0.56f), S(-0.95f, 5.1f, 3.9f, 0.45f, 0.44f),
                S(-0.95f, 4.9f, 5.0f, 0.40f, 0.46f).Off(0f, 0.04f), S(-0.96f, 4.35f, 5.0f, 0.27f, 0.29f), S(-0.96f, 3.55f, 4.92f, 0.24f, 0.27f),
                S(-0.96f, 3.15f, 4.87f, 0.31f, 0.34f), S(-0.96f, 2.9f, 4.74f, 0.23f, 0.25f)
            }, P(-0.96f, 2.9f, 4.74f), P(-0.96f, 2.3f, 4.5f), 0.33f, 0.28f, 0.45f, 0.5f, false);
            // left hind, standing
            Limb(m, new[]
            {
                S(-0.98f, 6.0f, -3.0f, 0.80f, 0.95f), S(-1.0f, 4.7f, -2.7f, 0.76f, 0.86f), S(-0.98f, 3.7f, -3.15f, 0.55f, 0.66f),
                S(-0.95f, 2.75f, -3.85f, 0.34f, 0.5f).Off(0f, -0.1f), S(-0.95f, 2.2f, -3.8f, 0.25f, 0.30f), S(-0.95f, 1.2f, -3.68f, 0.24f, 0.27f),
                S(-0.95f, 0.76f, -3.55f, 0.31f, 0.34f), S(-0.95f, 0.46f, -3.42f, 0.23f, 0.25f)
            }, P(-0.95f, 0.46f, -3.42f), P(-0.95f, 0f, -3.15f), 0.33f, 0.28f, 0.47f, 0.54f, true);
            // right hind, trailing: the hoof set back, only the toe on the slab
            Limb(m, new[]
            {
                S(0.98f, 6.0f, -3.0f, 0.80f, 0.95f), S(1.0f, 4.7f, -2.9f, 0.76f, 0.86f), S(0.98f, 3.6f, -3.5f, 0.55f, 0.66f),
                S(0.95f, 2.95f, -4.35f, 0.34f, 0.5f).Off(0f, -0.1f), S(0.95f, 2.4f, -4.7f, 0.25f, 0.30f), S(0.95f, 1.5f, -4.95f, 0.24f, 0.27f),
                S(0.95f, 1.0f, -5.0f, 0.31f, 0.34f), S(0.95f, 0.7f, -4.85f, 0.23f, 0.25f)
            }, P(0.95f, 0.7f, -4.85f), P(0.95f, 0.1f, -4.45f), 0.33f, 0.28f, 0.47f, 0.54f, true);

            // ---------------------------------------------------------------- tail: a heavy, wavy hank of hair
            Sweep(m, new[]
            {
                S(0f, 7.55f, -4.15f, 0.30f, 0.32f), S(0f, 6.85f, -4.9f, 0.44f, 0.36f).Rip(0.10f, 7f, 0f), S(0f, 5.5f, -5.35f, 0.56f, 0.40f).Rip(0.12f, 7f, 1f),
                S(0f, 4.2f, -5.5f, 0.64f, 0.38f).Rip(0.14f, 7f, 2f), S(0f, 3.1f, -5.3f, 0.56f, 0.32f).Rip(0.14f, 7f, 3f), S(0.08f, 2.4f, -4.9f, 0.30f, 0.20f).Rip(0.10f, 7f, 4f)
            }, 16, 3, X, PMane - 0.1f, Auto, Auto);

            // single strands falling out of the hank, so that its edges are ragged
            for (int i = 0; i < 9; i++)
            {
                float f = (i - 4) / 4f, w = Hash(i, 11, 5) - 0.5f;
                Sweep(m, new[]
                {
                    S(f * 0.22f, 7.2f - 0.1f * Mathf.Abs(f), -4.4f, 0.16f, 0.16f), S(f * 0.5f, 6.0f, -5.15f + w * 0.2f, 0.17f, 0.16f),
                    S(f * 0.72f + w * 0.2f, 4.6f, -5.45f, 0.17f, 0.15f), S(f * 0.8f + w * 0.3f, 3.5f + w * 0.4f, -5.35f - w * 0.2f, 0.15f, 0.12f),
                    S(f * 0.62f + w * 0.3f, 2.5f + w * 0.9f, -4.95f - w * 0.3f, 0.05f, 0.05f)
                }, 8, 3, X, PMane + 0.04f * f, Auto, Auto, 2);
            }

            // ---------------------------------------------------------------- saddle cloth
            Sweep(m, new[]
            {
                S(0f, 6.02f, -1.75f, 1.40f, 2.10f).Pw(2.6f).Low(1f), S(0f, 6.02f, -0.6f, 1.41f, 2.11f).Pw(2.6f).Low(1f),
                S(0f, 6.04f, 1.0f, 1.40f, 2.15f).Pw(2.6f).Low(1f), S(0f, 6.10f, 1.75f, 1.37f, 2.10f).Pw(2.6f).Low(1f)
            }, 24, 2, X, PTack + 0.1f, 0.12f, 0.12f, 1);
        }

        /// <summary>A leg through its joints, with a hoof on the last point. rx/ry of the hoof: top, sole.</summary>
        static void Limb(FigMesh m, Sec[] joints, Vector3 hoofTop, Vector3 sole, float topRx, float topRy, float soleRx, float soleRy, bool buriedSole)
        {
            Sweep(m, joints, 14, 3, X, PLeg, 0f, 0f);
            var top = S(hoofTop, topRx, topRy); var mid = S(Vector3.Lerp(hoofTop, sole, 0.45f), soleRx * 0.88f, soleRy * 0.9f); var bot = S(sole, soleRx, soleRy);
            if (buriedSole)
            {
                // straight down through the slab, so the sole's ring is level and the open end hides in the stone
                mid = S(new Vector3(Mathf.Lerp(hoofTop.x, sole.x, 0.45f), Mathf.Lerp(hoofTop.y, sole.y, 0.45f) + 0.02f, Mathf.Lerp(hoofTop.z, sole.z, 0.45f)), soleRx * 0.9f, soleRy * 0.92f);
                bot = S(new Vector3(sole.x, sole.y + 0.04f, sole.z), soleRx, soleRy);
                var under = S(new Vector3(sole.x, sole.y - 0.3f, sole.z), soleRx, soleRy);
                Sweep(m, new[] { top, mid, bot, under }, 14, 2, X, PLeg - 0.06f, 0.05f, 0f, 1);
            }
            else Sweep(m, new[] { top, mid, bot }, 14, 2, X, PLeg - 0.06f, 0.05f, 0.12f, 1);
            // the fetlock's tuft of hair over the hoof
            Sweep(m, new[] { S(hoofTop + Vector3.up * 0.1f, topRx + 0.03f, topRy + 0.03f), S(hoofTop - Vector3.up * 0.12f + (sole - hoofTop).normalized * 0.05f, topRx + 0.1f, topRy + 0.1f) }, 14, 1, X, PLeg, 0.05f, 0.05f, 1);
        }

        // the head's own frame: from the poll down to the muzzle (drawn in, nose to the chest), the face looking forward
        static readonly Vector3 HP = new Vector3(-0.15f, 10.45f, 5.85f);
        static readonly Vector3 HAxis = new Vector3(-0.22f, -0.93f, -0.27f).normalized;                       // turned a little to the left, nose to the chest
        static readonly Vector3 HFace = (Vector3.forward - HAxis * Vector3.Dot(Vector3.forward, HAxis)).normalized;
        static Vector3 HeadPt(float a, float side, float front) => HP + HAxis * a + new Vector3(side, 0f, 0f) + HFace * front;

        static void HorseHead(FigMesh m)
        {
            // the face: a wedge broad at the cheekbones
            Sweep(m, new[]
            {
                S(HeadPt(0.00f, 0f, 0.00f), 0.46f, 0.58f).Pw(2.3f),
                S(HeadPt(0.65f, 0f, 0.06f), 0.53f, 0.50f).Pw(2.3f),
                S(HeadPt(1.35f, 0f, 0.08f), 0.43f, 0.42f).Pw(2.5f),
                S(HeadPt(2.15f, 0f, 0.05f), 0.31f, 0.35f).Pw(2.4f),
                S(HeadPt(2.85f, 0f, 0.00f), 0.33f, 0.37f).Pw(2.2f),
            }, 18, 3, X, PHead, Auto, Auto);
            foreach (float sd in new[] { -1f, 1f })
            {
                Ell(m, HeadPt(1.0f, sd * 0.38f, -0.16f), HAxis, 0.85f, 0.26f, 0.34f, PHead, 12);                                  // cheek and jaw
                Ball(m, HeadPt(0.78f, sd * 0.47f, 0.30f), 0.11f, PHead, 10);                                                      // eye
                Ell(m, HeadPt(0.62f, sd * 0.46f, 0.40f), new Vector3(sd, 0.2f, 0f), 0.28f, 0.07f, 0.09f, PHead, 8);               // brow
                Ell(m, HeadPt(2.72f, sd * 0.20f, 0.40f), HAxis, 0.14f, 0.1f, 0.08f, PHead, 8);                                    // nostril
                // ear: upright, pointing a little forward
                Sweep(m, new[] { S(HeadPt(-0.1f, sd * 0.27f, -0.15f), 0.15f, 0.09f), S(HeadPt(-0.45f, sd * 0.31f, -0.10f), 0.19f, 0.07f), S(HeadPt(-0.95f, sd * 0.36f, 0.05f), 0.07f, 0.035f) }, 10, 2, X, PHead, 0f, Auto, 1);
                // eyelids round the eye, the nostril's flared rim, the jowl under the cheek, the bar of the lower jaw
                Ring(m, HeadPt(0.78f, sd * 0.47f, 0.30f), new Vector3(sd, 0.1f, 0.2f), 0.14f, 0.03f, 0.03f, PHead + 0.05f, 14, 6);
                Ring(m, HeadPt(2.72f, sd * 0.20f, 0.40f), HFace, 0.13f, 0.035f, 0.035f, PHead, 12, 6);
                Ell(m, HeadPt(1.45f, sd * 0.30f, -0.40f), HAxis, 0.7f, 0.2f, 0.22f, PHead, 10);
                Ell(m, HeadPt(1.9f, sd * 0.18f, 0.22f), HAxis, 0.9f, 0.10f, 0.08f, PHead, 8);                                  // the vein / ridge along the nose
            }
            // the lips: an upper pad over the nostrils' line and a lower one, with the mouth's cleft between
            Ell(m, HeadPt(2.95f, 0f, 0.18f), HAxis, 0.28f, 0.28f, 0.17f, PHead, 12);
            Ell(m, HeadPt(2.98f, 0f, -0.08f), HAxis, 0.22f, 0.25f, 0.14f, PHead, 12);
        }

        static void Mane(FigMesh m)
        {
            // tufts along the crest, hanging to the right side, and the forelock between the ears
            Vector3[] crest = { P(0f, 8.5f, 1.5f), P(0f, 9.1f, 2.4f), P(0f, 9.9f, 3.2f), P(0f, 10.4f, 4.1f), P(0f, 10.85f, 5.1f) };
            for (int i = 0; i < 20; i++)
            {
                float t = i / 19f * (crest.Length - 1);
                int k = Mathf.Min((int)t, crest.Length - 2);
                var c = Vector3.Lerp(crest[k], crest[k + 1], t - k) + new Vector3(0.1f, -0.05f, 0f);
                float len = Mathf.Lerp(1.7f, 1.0f, i / 19f) * (0.9f + 0.2f * Hash(i, 2, 9)), sway = 0.12f * Mathf.Sin(i * 1.7f);
                Sweep(m, new[]
                {
                    S(c, 0.09f, 0.26f), S(c + new Vector3(0.30f + sway, -0.45f * len, -0.10f), 0.13f, 0.28f),
                    S(c + new Vector3(0.45f, -len, -0.25f), 0.11f, 0.24f), S(c + new Vector3(0.38f - sway, -len * 1.2f, -0.30f), 0.03f, 0.10f)
                }, 8, 2, Vector3.forward, PMane, 0f, Auto, 1);
            }
            foreach (float dx in new[] { -0.14f, 0.0f, 0.15f })
                Sweep(m, new[]
                {
                    S(HeadPt(-0.05f, dx, 0.20f), 0.08f, 0.12f), S(HeadPt(0.5f, dx * 1.5f, 0.55f), 0.09f, 0.1f), S(HeadPt(1.2f, dx * 2.0f, 0.62f), 0.05f, 0.07f)
                }, 8, 2, X, PMane, Auto, Auto, 1);
        }

        static void Tack(FigMesh m)
        {
            // browband, noseband, cheek straps, bit rings, the rein ring on the breast, the reins
            Ring(m, HeadPt(0.5f, 0f, 0.07f), HAxis, 0.52f, 0.035f, 0.035f, PTack, 20, 6);
            Ring(m, HeadPt(2.2f, 0f, 0.05f), HAxis, 0.37f, 0.04f, 0.04f, PTack, 20, 6);
            var bit = new Vector3[2];
            foreach (float sd in new[] { -1f, 1f })
            {
                Tube(m, new[] { HeadPt(0.5f, sd * 0.52f, 0.05f), HeadPt(1.3f, sd * 0.56f, 0.02f), HeadPt(2.5f, sd * 0.42f, 0.0f) }, new[] { 0.035f }, PTack, 6, 2);
                var bp = HeadPt(2.62f, sd * 0.40f, -0.05f);
                Ring(m, bp, X, 0.12f, 0.03f, 0.03f, PTack, 12, 6);
                // rein: from the bit ring back over the neck to the rider's left hand
                Tube(m, new[] { bp, P(sd * 0.62f, 7.4f, 4.2f), P(sd * 0.75f, 7.9f, 3.0f), P(sd * 0.55f, 8.6f, 2.0f), P(-0.5f + sd * 0.12f, 9.0f, 1.45f) }, new[] { 0.045f }, PTack, 6, 3);
            }
            Ring(m, P(0f, 6.2f, 3.85f), P(0f, 0.3f, 1f), 0.24f, 0.05f, 0.05f, PTack, 16, 6);
        }
    }
}
