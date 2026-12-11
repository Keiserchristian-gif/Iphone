using UnityEngine;

namespace FPVSim.EditorTools
{
    /// <summary>
    /// The genius beside the horse's left foreleg (photos deutsches_eck_00, _04): a winged woman in a long gown with a veil over her
    /// hair, about 9 m tall, standing barefoot in sandals; both hands hold the imperial crown (a circlet with two arches, orb and cross)
    /// and a laurel wreath with ribbons in front of her hips, a mantle falls from her shoulder towards the horse, the wings are raised.
    /// </summary>
    public static partial class DenkmalFigur
    {
        const float PGen = 0.60f, PWing = 0.52f;
        static readonly Vector3 G = new Vector3(-3.35f, 0f, 2.35f);          // where she stands

        static Vector3 GP(float x, float y, float z) => G + new Vector3(x, y, z);

        static void Genius(FigMesh m)
        {
            // ---------------------------------------------------------------- gown: from the hem up to the shoulders; deep folds
            Sweep(m, new[]
            {
                S(GP(0.05f, 0.00f, 0.00f), 1.55f, 1.25f).Rip(0.10f, 9f, 0.0f),
                S(GP(0.05f, 1.20f, 0.00f), 1.18f, 0.98f).Rip(0.10f, 9f, 0.8f),
                S(GP(0.10f, 3.00f, -0.05f), 0.98f, 0.76f).Rip(0.09f, 8f, 1.6f),
                S(GP(0.10f, 4.40f, -0.05f), 0.80f, 0.56f).Rip(0.06f, 7f, 2.2f),
                S(GP(0.12f, 5.40f, 0.00f), 0.64f, 0.46f).Rip(0.03f, 6f, 2.8f),
                S(GP(0.10f, 6.40f, 0.05f), 0.78f, 0.52f),
                S(GP(0.06f, 7.15f, 0.00f), 1.00f, 0.50f).Pw(2.4f),
                S(GP(0.00f, 7.55f, 0.00f), 0.42f, 0.40f),
                S(GP(-0.05f, 7.85f, 0.05f), 0.27f, 0.28f),
            }, 28, 3, X, PGen, Auto, 0f);
            // sandals peeping out under the hem
            foreach (float sd in new[] { -1f, 1f })
                Ell(m, GP(sd * 0.42f, 0.14f, 1.15f), P(0f, 0f, 1f), 0.5f, 0.2f, 0.14f, PGen - 0.2f, 10);

            // ---------------------------------------------------------------- head with long hair
            Sweep(m, new[]
            {
                S(GP(-0.05f, 7.72f, 0.14f), 0.30f, 0.31f), S(GP(-0.05f, 8.08f, 0.16f), 0.40f, 0.42f), S(GP(-0.05f, 8.48f, 0.12f), 0.44f, 0.46f), S(GP(-0.05f, 8.92f, 0.07f), 0.37f, 0.42f)
            }, 16, 3, X, PGen + 0.12f, Auto, Auto);
            // the hair, parted in the middle (photo deutsches_eck_04 of the 2025 series: bare head, long hair), falling to the shoulder blades
            Sweep(m, new[]
            {
                S(GP(-0.05f, 9.0f, 0.0f), 0.36f, 0.31f).Off(0f, 0.20f), S(GP(-0.05f, 8.55f, -0.08f), 0.43f, 0.38f).Off(0f, 0.26f),
                S(GP(-0.05f, 7.95f, -0.16f), 0.50f, 0.30f).Off(0f, 0.30f), S(GP(-0.02f, 7.3f, -0.22f), 0.52f, 0.2f).Off(0f, 0.30f)
            }, 18, 3, X, PGen - 0.05f, Auto, Auto);
            Ell(m, GP(-0.05f, 8.2f, 0.56f), P(0f, -0.3f, 1f), 0.2f, 0.07f, 0.09f, PGen + 0.1f, 8);                    // nose
            Ell(m, GP(-0.05f, 7.95f, 0.5f), P(0f, 0f, 1f), 0.10f, 0.15f, 0.05f, PGen + 0.1f, 8);                          // lips
            Ell(m, GP(-0.05f, 7.78f, 0.44f), P(0f, 0f, 1f), 0.08f, 0.12f, 0.05f, PGen + 0.1f, 8);                         // chin
            foreach (float sd in new[] { -1f, 1f })
            {
                Ell(m, GP(-0.05f + sd * 0.17f, 8.5f, 0.53f), X, 0.15f, 0.05f, 0.04f, PGen + 0.12f, 8);                    // brow
                Ring(m, GP(-0.05f + sd * 0.16f, 8.38f, 0.52f), P(0f, 0f, 1f), 0.085f, 0.02f, 0.02f, PGen + 0.1f, 10, 5);   // lids
            }
            // her breast under the gown, a gathered fold from the shoulder across the chest to the hip
            foreach (float sd in new[] { -1f, 1f })
                Ell(m, GP(sd * 0.28f, 6.35f, 0.4f), P(0f, 0.2f, 1f), 0.4f, 0.32f, 0.3f, PGen + 0.05f, 12);
            Tube(m, new[] { GP(-0.6f, 7.0f, 0.38f), GP(-0.15f, 6.2f, 0.62f), GP(0.5f, 5.3f, 0.7f), GP(0.65f, 4.4f, 0.45f) }, new[] { 0.14f, 0.2f, 0.17f, 0.12f }, PGen - 0.1f, 10, 4);
            foreach (float sd in new[] { -1f, 1f })
            {
                Ell(m, GP(-0.05f + sd * 0.16f, 8.38f, 0.5f), X, 0.12f, 0.05f, 0.05f, PGen + 0.1f, 6);                    // eyes
                Ell(m, GP(-0.05f + sd * 0.4f, 7.55f, 0.0f), P(0f, 1f, 0f), 0.35f, 0.11f, 0.15f, PGen + 0.05f, 8);        // neck muscles / shoulder line
            }

            // ---------------------------------------------------------------- arms
            // right arm (towards the horse): down and forward to the crown
            Sweep(m, new[]
            {
                S(GP(0.92f, 7.0f, 0.0f), 0.33f, 0.33f), S(GP(1.12f, 5.75f, 0.30f), 0.28f, 0.28f), S(GP(0.78f, 5.1f, 0.95f), 0.21f, 0.21f), S(GP(0.55f, 4.95f, 1.2f), 0.17f, 0.17f)
            }, 12, 3, X, PGen + 0.05f, 0f, Auto);
            Hand(m, GP(0.45f, 4.95f, 1.3f), P(-0.4f, 0f, 1f), P(0f, 1f, 0f));
            // left arm (away): bent, the hand under the wreath
            Sweep(m, new[]
            {
                S(GP(-0.92f, 7.0f, 0.0f), 0.33f, 0.33f), S(GP(-1.15f, 5.65f, 0.28f), 0.28f, 0.28f), S(GP(-0.7f, 4.9f, 0.85f), 0.21f, 0.21f), S(GP(-0.35f, 4.8f, 1.1f), 0.17f, 0.17f)
            }, 12, 3, X, PGen + 0.05f, 0f, Auto);
            Hand(m, GP(-0.28f, 4.8f, 1.2f), P(0.5f, 0f, 1f), P(0f, 1f, 0f));

            // the crown, held in front of the hips: circlet, two arches, orb and cross
            var cc = GP(0.05f, 5.05f, 1.45f);
            Ring(m, cc, Vector3.up, 0.50f, 0.07f, 0.12f, PGen - 0.25f, 20, 6);
            Ring(m, cc + Vector3.up * 0.12f, Vector3.up, 0.50f, 0.03f, 0.03f, PGen - 0.25f, 20, 5);
            for (int k = 0; k < 2; k++)
            {
                var pts = new Vector3[7];
                for (int i = 0; i < 7; i++)
                {
                    float a = Mathf.PI * i / 6f;
                    var rad = k == 0 ? new Vector3(Mathf.Cos(a), 0f, 0f) : new Vector3(0f, 0f, Mathf.Cos(a));
                    pts[i] = cc + rad * 0.5f + Vector3.up * (0.1f + Mathf.Sin(a) * 0.5f);
                }
                Tube(m, pts, new[] { 0.055f }, PGen - 0.25f, 6, 1);
            }
            Ball(m, cc + Vector3.up * 0.68f, 0.09f, PGen - 0.2f, 8);
            Tube(m, new[] { cc + Vector3.up * 0.72f, cc + Vector3.up * 1.0f }, new[] { 0.035f }, PGen - 0.2f, 6, 1);
            Tube(m, new[] { cc + new Vector3(-0.13f, 0.92f, 0f), cc + new Vector3(0.13f, 0.92f, 0f) }, new[] { 0.035f }, PGen - 0.2f, 6, 1);
            // the laurel wreath on her left forearm, with two ribbons
            var wc = GP(-0.3f, 4.6f, 1.55f);
            Ring(m, wc, P(0.2f, 1f, 0.5f), 0.55f, 0.11f, 0.08f, PGen + 0.1f, 28, 6, 0.35f, 15f);
            for (int r = 0; r < 2; r++)
                Sweep(m, new[]
                {
                    S(wc + P(-0.3f + r * 0.5f, -0.45f, 0.1f), 0.08f, 0.02f), S(wc + P(-0.4f + r * 0.7f, -1.2f, 0.25f), 0.10f, 0.025f), S(wc + P(-0.35f + r * 0.8f, -2.0f, 0.2f), 0.09f, 0.02f).Rip(0.1f, 3f, 0f)
                }, 6, 3, X, PGen, Auto, Auto, 1);

            // ---------------------------------------------------------------- mantle: from the right shoulder, over the back, falling towards the horse
            Sweep(m, new[]
            {
                S(GP(0.95f, 7.25f, -0.35f), 0.55f, 0.12f).Roll(30f), S(GP(1.25f, 5.0f, -0.35f), 0.85f, 0.14f).Rip(0.1f, 10f, 0f).Roll(35f),
                S(GP(1.55f, 2.6f, 0.0f), 1.05f, 0.16f).Rip(0.14f, 10f, 1.5f).Roll(40f), S(GP(1.95f, 0.5f, 0.7f), 1.25f, 0.16f).Rip(0.16f, 10f, 3f).Roll(50f)
            }, 22, 3, Vector3.forward, PGen - 0.05f, Auto, Auto);
            // and a second fold hanging at her back, down to the plate
            Sweep(m, new[]
            {
                S(GP(0.0f, 7.0f, -0.55f), 0.8f, 0.14f), S(GP(0.05f, 4.5f, -0.75f), 0.95f, 0.16f).Rip(0.12f, 9f, 0f), S(GP(0.1f, 1.8f, -0.8f), 1.2f, 0.18f).Rip(0.15f, 9f, 2f), S(GP(0.1f, 0.2f, -0.7f), 1.35f, 0.18f).Rip(0.15f, 9f, 3.5f)
            }, 22, 3, X, PGen - 0.05f, 0f, 0f);

            // photos deutsches_eck_00 and the 2025 close-up: the outer wing is long and held out sideways over the plate's edge (about 5.5 m
            // from her shoulder to its tip), the inner one is shorter and stands up behind the horse's chest
            Wing(m, -1f, 1.6f, 1.4f, 1.3f);
            Wing(m, 1f, 0.7f, 1.0f, 1f);
        }

        /// <summary>A wing raised behind the shoulder: the arm bone up and out, rows of long feathers fanned over it.</summary>
        static void Wing(FigMesh m, float sd, float ka, float kl, float kn)
        {
            // the arm: root at the shoulder blade, the wrist high above the head
            Vector3 root = GP(sd * 0.45f, 7.0f, -0.55f), elbow = GP(sd * (0.45f + 0.9f * ka), 7.0f + 0.35f * ka, -0.55f - 0.1f * ka);
            Vector3 wrist = GP(sd * (0.45f + 1.7f * ka), 7.0f + 0.8f * ka, -0.55f - 0.2f * ka);
            Tube(m, new[] { root, elbow, wrist }, new[] { 0.2f * Mathf.Sqrt(ka + 0.5f), 0.15f * Mathf.Sqrt(ka + 0.5f), 0.11f }, PWing, 8, 3);
            Vector3 Arm(float t) => t < 0.5f ? Vector3.Lerp(root, elbow, t * 2f) : Vector3.Lerp(elbow, wrist, (t - 0.5f) * 2f);
            // each row: n feathers, their bases along the arm, length from a to b, fan from the first to the last direction
            void Row(int n, float t0, float t1, float len0, float len1, Vector3 d0, Vector3 d1, float width, float back, float patina)
            {
                for (int i = 0; i < n; i++)
                {
                    float f = n == 1 ? 0f : (float)i / (n - 1);
                    var b = Arm(Mathf.Lerp(t0, t1, f)) + new Vector3(0f, 0f, back);
                    var d = Vector3.Lerp(d0, d1, f); d = new Vector3(d.x * sd, d.y, d.z).normalized;
                    float len = Mathf.Lerp(len0, len1, f) * kl;
                    var side = Vector3.Cross(d, new Vector3(0f, 0f, 1f)).normalized;      // the feather's width runs across the wing
                    var curl = new Vector3(0f, -0.06f, -0.12f) * len;
                    Sweep(m, new[]
                    {
                        S(b, width * kl * 0.5f, 0.03f), S(b + d * len * 0.35f + curl * 0.3f, width * kl, 0.035f), S(b + d * len * 0.7f + curl * 0.7f, width * kl * 1.05f, 0.035f),
                        S(b + d * len + curl, width * kl * 0.4f, 0.025f)
                    }, 8, 2, side, patina, 0f, Auto, 1);
                }
            }
            Row(Mathf.RoundToInt(8 * kn), 0.45f, 1.0f, 1.9f, 1.15f, new Vector3(0.35f, 0.9f, -0.25f), new Vector3(0.9f, 0.45f, -0.2f), 0.2f, -0.05f, PWing);        // primaries
            Row(Mathf.RoundToInt(7 * kn), 0.0f, 0.55f, 1.35f, 1.0f, new Vector3(0.15f, 0.95f, -0.3f), new Vector3(0.5f, 0.8f, -0.35f), 0.21f, -0.12f, PWing + 0.05f);   // secondaries
            Row(Mathf.RoundToInt(7 * kn), 0.05f, 0.95f, 0.8f, 0.6f, new Vector3(0.25f, 0.9f, -0.15f), new Vector3(0.9f, 0.4f, -0.1f), 0.18f, 0.06f, PWing + 0.1f);      // coverts
        }
    }
}
