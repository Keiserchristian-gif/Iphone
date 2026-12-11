using UnityEngine;

namespace FPVSim.EditorTools
{
    /// <summary>
    /// Kaiser Wilhelm I on horseback (photos deutsches_eck_00, _03): upright, in a tunic and long boots, a helmet with a tall
    /// plume, moustache and side whiskers, a cloak thrown back over the shoulders and falling down the horse's flanks; the baton in his
    /// right hand stands on the thigh, tilted outwards, the left hand holds the reins in front of the chest.
    /// </summary>
    public static partial class DenkmalFigur
    {
        const float PRider = 0.62f, PCloak = 0.42f, PBoot = 0.32f, PHelm = 0.70f;

        static void Rider(FigMesh m)
        {
            // ---------------------------------------------------------------- torso: hips, waist, chest, shoulders, neck
            Sweep(m, new[]
            {
                S(0f, 8.15f, 0.00f, 0.90f, 0.70f).Pw(2.4f),
                S(0f, 8.85f, 0.00f, 0.88f, 0.64f),
                S(0f, 9.90f, 0.08f, 0.98f, 0.70f).Pw(2.3f),
                S(0f, 10.75f, 0.05f, 1.12f, 0.66f).Pw(2.4f),
                S(0f, 11.12f, 0.00f, 0.72f, 0.55f),
                S(0f, 11.48f, 0.12f, 0.42f, 0.42f),
            }, 20, 3, X, PRider, 0f, 0f);
            // the neck's collar (a stand-up collar), epaulettes, sash and the star on the chest
            Ring(m, P(0f, 11.3f, 0.1f), Vector3.up, 0.5f, 0.12f, 0.16f, PRider - 0.1f, 18, 6);
            foreach (float sd in new[] { -1f, 1f })
                Ell(m, P(sd * 1.12f, 10.95f, 0f), P(sd, -0.25f, 0f), 0.55f, 0.12f, 0.34f, PHelm - 0.2f, 10);
            Ring(m, P(0f, 8.95f, 0.02f), Vector3.up, 0.9f, 0.09f, 0.09f, PRider - 0.1f, 20, 6);
            Ell(m, P(-0.42f, 10.15f, 0.74f), P(0f, 0f, 1f), 0.06f, 0.23f, 0.23f, PHelm, 12);

            // ---------------------------------------------------------------- legs and boots, stirrups
            foreach (float sd in new[] { -1f, 1f })
            {
                Sweep(m, new[]
                {
                    S(sd * 0.72f, 8.3f, 0.0f, 0.62f, 0.64f), S(sd * 1.14f, 7.5f, 0.55f, 0.58f, 0.58f), S(sd * 1.50f, 6.55f, 1.15f, 0.52f, 0.52f),
                    S(sd * 1.68f, 5.7f, 0.95f, 0.48f, 0.48f), S(sd * 1.72f, 4.8f, 0.72f, 0.40f, 0.42f)
                }, 14, 3, X, PBoot, 0f, 0f);
                Sweep(m, new[]
                {
                    S(sd * 1.72f, 4.9f, 0.72f, 0.40f, 0.42f), S(sd * 1.72f, 4.35f, 0.85f, 0.36f, 0.40f), S(sd * 1.72f, 4.05f, 1.25f, 0.34f, 0.40f), S(sd * 1.72f, 3.95f, 1.65f, 0.30f, 0.30f)
                }, 12, 3, X, PBoot, 0f, Auto);
                Ring(m, P(sd * 1.72f, 3.72f, 1.15f), X, 0.50f, 0.06f, 0.05f, PTack, 16, 6);                                   // stirrup
                Tube(m, new[] { P(sd * 1.2f, 7.9f, 0.5f), P(sd * 1.55f, 6.0f, 0.55f), P(sd * 1.72f, 4.25f, 1.15f) }, new[] { 0.07f }, PTack, 6, 3);
            }

            // ---------------------------------------------------------------- arms and hands, the baton
            // right arm: the elbow out, the forearm forward, the fist round the baton
            Sweep(m, new[]
            {
                S(1.15f, 10.75f, 0.0f, 0.46f, 0.46f), S(1.65f, 9.9f, -0.15f, 0.42f, 0.42f), S(1.95f, 9.2f, 0.05f, 0.40f, 0.40f), S(2.15f, 9.35f, 0.7f, 0.32f, 0.32f), S(2.25f, 9.4f, 1.05f, 0.27f, 0.27f)
            }, 12, 3, X, PRider, 0f, 0f);
            Hand(m, P(2.28f, 9.42f, 1.2f), P(0f, 0.6f, 0.8f), P(1f, 0f, 0.2f));
            Tube(m, new[] { P(1.45f, 7.85f, 1.35f), P(2.15f, 9.4f, 1.18f), P(2.95f, 11.1f, 0.98f) }, new[] { 0.13f, 0.17f, 0.15f }, PHelm - 0.15f, 10, 3);
            Ell(m, P(2.95f, 11.1f, 0.98f), P(0.45f, 0.9f, -0.1f), 0.2f, 0.19f, 0.19f, PHelm, 8);
            // left arm: the hand in front of the chest with the reins
            Sweep(m, new[]
            {
                S(-1.15f, 10.75f, 0.0f, 0.46f, 0.46f), S(-1.5f, 9.9f, 0.05f, 0.42f, 0.42f), S(-1.45f, 9.15f, 0.55f, 0.40f, 0.40f), S(-0.85f, 9.0f, 1.2f, 0.31f, 0.31f), S(-0.62f, 9.02f, 1.4f, 0.26f, 0.26f)
            }, 12, 3, X, PRider, 0f, 0f);
            Hand(m, P(-0.5f, 9.02f, 1.5f), P(0.5f, 0f, 1f), P(-0.3f, 0.5f, 0.3f));

            Cloak(m);
            EmperorHead(m);
        }

        /// <summary>A fist: palm along dir (wrist to knuckles), four fingers curled over the side the baton is on, thumb.</summary>
        static void Hand(FigMesh m, Vector3 c, Vector3 dir, Vector3 front)
        {
            dir = dir.normalized; front = front.normalized;
            var across = Vector3.Cross(dir, front).normalized;
            Ell(m, c, dir, 0.30f, 0.27f, 0.22f, PRider + 0.05f, 10);
            for (int i = 0; i < 4; i++)
                Ell(m, c + dir * 0.17f + across * ((i - 1.5f) * 0.105f) + front * 0.15f, across, 0.08f, 0.10f, 0.10f, PRider + 0.05f, 6);
            Ell(m, c + front * 0.2f - across * 0.18f - dir * 0.08f, front, 0.14f, 0.09f, 0.09f, PRider + 0.05f, 6);
        }

        /// <summary>The cloak: a cape over the shoulders and a heavy, rough drape on each flank down to the horse's hocks.</summary>
        static void Cloak(FigMesh m)
        {
            Rough = 0.11f; RoughFreq = 3.0f;      // the cloak's surface is rough and fur-like (photos deutsches_eck_00, dk_01, dk_02)
            // the cape over both shoulders and down the back to the saddle
            Sweep(m, new[]
            {
                S(-1.7f, 10.55f, -0.25f, 0.85f, 0.30f).Roll(90f), S(-1.0f, 11.12f, -0.4f, 0.8f, 0.30f).Roll(90f), S(0f, 11.3f, -0.5f, 0.75f, 0.3f).Roll(90f),
                S(1.0f, 11.12f, -0.4f, 0.8f, 0.30f).Roll(90f), S(1.7f, 10.55f, -0.25f, 0.85f, 0.30f).Roll(90f)
            }, 14, 3, Vector3.forward, PCloak + 0.1f, Auto, Auto);
            Sweep(m, new[]
            {
                S(0f, 11.2f, -0.62f, 1.05f, 0.16f).Rip(0.06f, 11f, 0f), S(0f, 10.0f, -1.0f, 1.2f, 0.18f).Rip(0.08f, 11f, 1f),
                S(0f, 8.9f, -1.5f, 1.3f, 0.2f).Rip(0.08f, 11f, 2f), S(0f, 8.25f, -2.1f, 1.25f, 0.2f).Rip(0.08f, 11f, 3f)
            }, 20, 3, X, PCloak, 0f, Auto);
            // the flank drapes: from the shoulder over the knee and out, down to the hocks; rough, with deep folds
            foreach (float sd in new[] { -1f, 1f })
            {
                Sweep(m, new[]
                {
                    S(sd * 1.6f, 10.7f, -0.45f, 0.55f, 0.2f), S(sd * 1.95f, 9.3f, -0.9f, 0.7f, 0.22f).Rip(0.08f, 15f, 0f),
                    S(sd * 2.3f, 7.2f, -1.4f, 0.9f, 0.3f).Rip(0.12f, 17f, 1.5f), S(sd * 2.45f, 5.2f, -1.9f, 1.0f, 0.34f).Rip(0.16f, 17f, 3f),
                    S(sd * 2.4f, 3.4f, -2.4f, 1.05f, 0.34f).Rip(0.18f, 19f, 4.5f), S(sd * 2.3f, 2.5f, -2.7f, 1.0f, 0.26f).Rip(0.18f, 19f, 6f)
                }, 28, 3, new Vector3(sd * 0.55f, 0f, 0.83f), 0.50f, 0f, Auto, 3, 0.08f);
            }
            Rough = 0f;
        }

        static void EmperorHead(FigMesh m)
        {
            
            // the head: chin to crown, broad at the cheekbones and brow
            Sweep(m, new[]
            {
                S(0f, 11.46f, 0.34f, 0.30f, 0.30f).Pw(2.3f), S(0f, 11.72f, 0.28f, 0.42f, 0.42f), S(0f, 12.0f, 0.20f, 0.50f, 0.52f).Pw(2.2f),
                S(0f, 12.28f, 0.17f, 0.50f, 0.52f), S(0f, 12.56f, 0.12f, 0.46f, 0.50f)
            }, 18, 3, X, PRider + 0.12f, Auto, 0f);
            foreach (float sd in new[] { -1f, 1f })
            {
                Ball(m, P(sd * 0.2f, 12.05f, 0.62f), 0.075f, PRider + 0.1f, 8);                                                 // eyeball in the socket
                Ring(m, P(sd * 0.2f, 12.05f, 0.64f), P(0f, 0f, 1f), 0.10f, 0.025f, 0.025f, PRider + 0.1f, 12, 6);                 // the lids
                Tube(m, new[] { P(sd * 0.5f, 12.3f, 0.2f), P(sd * 0.56f, 11.9f, 0.34f), P(sd * 0.3f, 11.5f, 0.62f) }, new[] { 0.05f }, PHelm - 0.2f, 6, 3);   // the helmet's chin cord
                Ell(m, P(sd * 0.22f, 12.16f, 0.64f), P(sd, -0.12f, 0f), 0.2f, 0.06f, 0.07f, PRider + 0.1f, 8);                   // heavy brow
                Ell(m, P(sd * 0.52f, 12.0f, 0.1f), P(0f, 1f, 0f), 0.22f, 0.07f, 0.12f, PRider + 0.1f, 8);                        // ear
                // moustache, swept out and a little up; the long side whiskers from the ear to the chin
                Sweep(m, new[] { S(P(sd * 0.04f, 11.77f, 0.7f), 0.10f, 0.08f), S(P(sd * 0.26f, 11.74f, 0.7f), 0.12f, 0.09f), S(P(sd * 0.5f, 11.8f, 0.58f), 0.06f, 0.05f) }, 8, 2, X, PHelm - 0.1f, Auto, Auto, 1);
                Sweep(m, new[] { S(P(sd * 0.47f, 12.05f, 0.30f), 0.12f, 0.15f), S(P(sd * 0.47f, 11.75f, 0.40f), 0.14f, 0.2f), S(P(sd * 0.28f, 11.45f, 0.55f), 0.08f, 0.1f) }, 10, 2, X, PHelm - 0.1f, 0f, Auto, 1);
            }
            Ell(m, P(0f, 11.98f, 0.72f), P(0f, -0.35f, 1f), 0.22f, 0.085f, 0.12f, PRider + 0.1f, 10);                            // nose
            Ell(m, P(0f, 11.62f, 0.64f), P(0f, 0f, 1f), 0.10f, 0.20f, 0.05f, PRider + 0.1f, 8);                                  // lower lip under the moustache
            Ell(m, P(0f, 11.55f, 0.58f), P(0f, 0f, 1f), 0.16f, 0.20f, 0.15f, PHelm - 0.1f, 8);                                  // chin tuft

            // the helmet: dome, peak in front, neck guard behind, a band round it
            Sweep(m, new[]
            {
                S(0f, 12.30f, 0.12f, 0.56f, 0.60f), S(0f, 12.62f, 0.10f, 0.55f, 0.58f), S(0f, 12.92f, 0.08f, 0.40f, 0.44f)
            }, 18, 2, X, PHelm, 0f, Auto);
            Ring(m, P(0f, 12.36f, 0.12f), Vector3.up, 0.57f, 0.05f, 0.05f, PHelm - 0.2f, 18, 6);
            Ell(m, P(0f, 12.4f, 0.60f), P(0f, -0.05f, 1f), 0.26f, 0.36f, 0.04f, PHelm - 0.1f, 10);
            Ell(m, P(0f, 12.3f, -0.5f), P(0f, -0.15f, -1f), 0.22f, 0.36f, 0.04f, PHelm - 0.1f, 10);
            // the plume: a tall bush of long hairs from the top, falling back and to the left side
            Ball(m, P(0f, 13.0f, 0.08f), 0.2f, PHelm - 0.2f, 8);
            Ring(m, P(0f, 12.4f, 0.12f), Vector3.up, 0.585f, 0.06f, 0.04f, PHelm - 0.25f, 32, 6);                         // the leaf wreath round the band
            Ell(m, P(0f, 12.36f, 0.66f), P(0f, 0f, 1f), 0.20f, 0.20f, 0.04f, PHelm - 0.2f, 12);                                    // the badge in front
            for (int i = 0; i < 15; i++)
            {
                float a = i / 14f - 0.5f;
                float jit = Hash(i, 3, 7) - 0.5f;
                var b = P(a * 0.34f, 13.0f, 0.06f + jit * 0.1f);
                float h = 1.05f + 0.35f * (1f - Mathf.Abs(a) * 2f) + jit * 0.25f;
                Sweep(m, new[]
                {
                    S(b, 0.10f, 0.05f), S(b + P(a * 0.35f, h * 0.55f, -0.12f), 0.15f, 0.06f), S(b + P(a * 0.75f - 0.12f, h * 0.95f, -0.40f), 0.14f, 0.06f),
                    S(b + P(a * 1.2f - 0.35f + jit * 0.2f, h * 0.80f, -0.95f - 0.1f * (i % 3)), 0.08f, 0.04f)
                }, 6, 2, X, PHelm - 0.3f, Auto, Auto, 1);
            }
        }
    }
}
