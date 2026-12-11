using System.IO;
using UnityEditor;
using UnityEngine;

namespace FPVSim.EditorTools
{
    /// <summary>
    /// The aerial image (25 cm/pixel) looks blurry close to the ground. This adds tiling detail textures
    /// (paving, lawn, meadow, earth, asphalt, rock: CC0 scans of ambientCG with their normal maps) as extra terrain layers.
    /// Where each one goes is read from the colour of the aerial image, and it is blended in partly so the
    /// aerial image keeps the large colour differences.
    /// </summary>
    public static class GroundDetail
    {
        internal const int MapRes = 2048;          // alphamap: 1.1 m per pixel, so a lawn ends within a metre and not within three
        // blend weights of the detail layers. High: from a few metres up the aerial image is a blur with the shadows,
        // cars and markings of the day it was taken, so it only tints the scans
        // (the terrain's shader lets the strongest scan win, so these only say how much of the aerial image tints it:
        // next to nothing. With a fifth of it, every shadow and car of the photo was a soft stain on the paving,
        // and the terrain's asphalt was lighter than the carriageway beside it.)
        const float Paving = 0.96f, Grass = 0.96f, Asphalt = 0.97f, Earth = 0.88f;
        const int MaxFill = 14;           // pixels an undecided spot looks for its neighbours' ground
        const float UnderTreeGrass = 0.96f;
        // under a crown or a roof the aerial image shows the crown, not the ground: the scan stands alone there
        const float CoveredHard = 0.97f, CoveredGrass = 0.96f;
        const int Layers = 7, MeadowLayer = 5, EarthLayer = 6;

        /// <param name="isRiver">(u, v) on the terrain, 0..1: true where the river is; it keeps the plain aerial image</param>
        /// <param name="hint">(u, v) on the terrain: what the map knows about the ground there, see GroundHint</param>
        public static float[,,] Apply(TerrainData data, TerrainLayer orthoLayer, Texture2D ortho, string folder, System.Func<float, float, bool> isRiver = null,
                                      System.Func<float, float, int> hint = null)
        {
            // every scan at (about) its real size; the lawn is three scans that take turns, so it is no carpet
            var pave = Layer(folder, "Pflaster", "PavingStones108", PavingTex, 2.4f, 0.9f, 0.16f, new Color(0.98f, 0.98f, 0.96f));
            var grass = Layer(folder, "Gras", "Grass004", GrassTex, 2.1f, 1.1f, 0.08f, new Color(1.0f, 1.02f, 0.92f));
            var asph = Layer(folder, "Asphalt", "Asphalt015", AsphaltTex, 2.2f, 1.0f, 0.18f, new Color(0.9f, 0.9f, 0.9f));
            var rock = Layer(folder, "Fels", "Rock023", RockTex, 9.0f, 1.3f, 0.10f, new Color(0.82f, 0.80f, 0.76f));
            var meadow = Layer(folder, "Wiese", "Ground037", GrassTex, 3.1f, 1.0f, 0.06f, new Color(0.78f, 0.86f, 0.70f));
            var earth = Layer(folder, "Erde", "Ground003", GrassTex, 3.0f, 1.1f, 0.06f, new Color(0.80f, 0.82f, 0.74f));
            data.terrainLayers = new[] { orthoLayer, pave, grass, asph, rock, meadow, earth };
            data.alphamapResolution = MapRes;

            var px = Small(ortho, MapRes);
            var kind = Classify(px, isRiver, hint);
            var a = new float[MapRes, MapRes, Layers];
            int nPave = 0, nGrass = 0, nAsph = 0, nRock = 0;
            for (int y = 0; y < MapRes; y++)
                for (int x = 0; x < MapRes; x++)
                {
                    byte k = (byte)(kind[y * MapRes + x] & ~Covered);
                    bool river = k == River, covered = (kind[y * MapRes + x] & Covered) != 0;
                    float wPave = k == Paved ? (covered ? CoveredHard : Paving) : 0f, wGrass = k == Lawn ? (covered ? CoveredGrass : Grass) : 0f;
                    float wAsph = k == Tar ? (covered ? CoveredHard : Asphalt) : 0f;
                    float wSoil = k == Soil ? Earth : 0f;
                    if (wPave > 0) nPave++; else if (wGrass > 0) nGrass++; else if (wAsph > 0) nAsph++;
                    // steep slopes (the cliffs under Ehrenbreitstein, quay walls): the aerial image only sees them from
                    // above, smeared and in shadow, so rock takes over there
                    float steep = data.GetSteepness((x + 0.5f) / MapRes, (y + 0.5f) / MapRes);
                    float wRock = river ? 0f : 0.92f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(30f, 48f, steep));
                    if (wRock > 0.3f) nRock++;
                    float keep = 1f - wRock;
                    // lawn: mown grass with a few worn, earthy spots. The stretches of drier, mossy meadow are the
                    // shader's (the lawn's worn scan, as on the mapped lawns), so the meadow layer stays empty
                    float n1 = Fbm(x, y, MapRes, 48, 71), n2 = Fbm(x, y, MapRes, 160, 73);
                    float wMeadow = 0f;
                    float wEarth = wGrass * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.63f, 0.72f, n2 * 0.6f + (1f - n1) * 0.4f)) * 0.8f;
                    a[y, x, 0] = (1f - wPave - wGrass - wAsph - wSoil) * keep;
                    a[y, x, 1] = wPave * keep;
                    a[y, x, 2] = (wGrass - wMeadow - wEarth) * keep;
                    a[y, x, 3] = wAsph * keep;
                    a[y, x, 4] = wRock;
                    a[y, x, MeadowLayer] = wMeadow * keep;
                    a[y, x, EarthLayer] = (wEarth + wSoil) * keep;
                }
            data.SetAlphamaps(0, 0, a);
            float tot = MapRes * MapRes / 100f;
            Debug.Log($"FPV Sim: Bodendetails – Pflaster {nPave / tot:F0} %, Gras {nGrass / tot:F0} %, Asphalt {nAsph / tot:F0} %, Fels {nRock / tot:F1} %");
            return a;
        }

        const byte Unknown = 0, Lawn = 1, Paved = 2, Tar = 3, Soil = 4, River = 5;
        const int SmallPatch = 160;        // samples: a patch of green beside a street up to this size is no lawn (some 190 m²)
        const int YardMax = 5000;          // samples: open hard ground up to this size (some 6000 m²) is of one kind
        const int PavingInGreen = 2500;    // samples: hard ground in green up to this size (some 3000 m²) that touches no street and no house is lawn
        const int ShadowOnLawn = 700;      // samples: asphalt in green up to this size (some 850 m²) that touches no street is a shadow
        const byte Covered = 0x80;         // flag on a kind: the aerial image shows a crown or a roof there, not the ground
        /// <summary>Bits of a ground hint: the hard ground beside a street (1 paving, 2 asphalt, 3 earth beside a gravel path), lawn, covered, under a street, under a crown, a building's footprint.</summary>
        public const int HintStreet = 3, HintLawn = 4, HintCovered = 8, HintOnStreet = 16, HintCrown = 32, HintBuilt = 64;

        /// <summary>
        /// What the ground is at each pixel of the (reduced) aerial image, row 0 = south. Colour decides where it is
        /// clear: green is lawn, light grey paving, mid grey asphalt, warm and dull bare earth. It is not clear in the
        /// shadows of buildings and trees (dark and blue in the image) and on anything coloured (cars, awnings, pitches):
        /// such a spot takes the ground of its nearest clear neighbours, so a street stays a street in the shade.
        /// Before, those spots showed the plain aerial image: blue, blurred stains beside every tall house.
        /// Where the image shows a tree crown or a roof (hint), its colour says nothing about the ground: the open
        /// ground around decides. Read as ground, every crown was a blot of lawn on the paving under it.
        /// The result carries the flag Covered on those pixels.
        /// </summary>
        static byte[] Classify(Color[] px, System.Func<float, float, bool> isRiver, System.Func<float, float, int> hint)
        {
            int n = MapRes;
            var kind = new byte[n * n];
            var hints = new byte[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int i = y * n + x;
                    if (isRiver != null && isRiver((x + 0.5f) / n, (y + 0.5f) / n)) { kind[i] = River; continue; }
                    if (hint != null) hints[i] = (byte)hint((x + 0.5f) / n, (y + 0.5f) / n);
                    if ((hints[i] & HintLawn) != 0) { kind[i] = Lawn; continue; }
                    Color.RGBToHSV(px[i], out float h, out float s, out float v);
                    bool green = h > 0.17f && h < 0.45f && s > 0.18f && v > 0.18f;
                    // dark and greenish-blue: a shadow (the rivers are known from the terrain, not from their colour)
                    bool shade = h > 0.40f && h < 0.72f && s > 0.12f && v < 0.45f;
                    if (green && !shade) kind[i] = Lawn;
                    else if (shade || v < 0.27f) kind[i] = Unknown;
                    else if (s < 0.17f) kind[i] = v > 0.52f ? Paved : Tar;
                    else if ((h < 0.14f || h > 0.92f) && s < 0.26f) kind[i] = v > 0.52f ? Paved : Tar;   // sandstone, warm light
                    else if ((h < 0.14f || h > 0.92f) && s < 0.50f) kind[i] = Soil;
                    else kind[i] = Unknown;
                }
            VoteUnderCover(kind, hints, n);
            var house = Houses(hints, n);

            // nearest clear neighbour, breadth first, at most MaxFill pixels away.
            // Bare earth does not spread: a tiled roof is as warm as earth, and its shadow is a street
            var queue = new System.Collections.Generic.Queue<int>(n * n / 2);
            for (int i = 0; i < kind.Length; i++)
                if (kind[i] == Lawn || kind[i] == Paved || kind[i] == Tar) queue.Enqueue(i);
            var dist = new byte[n * n];
            while (queue.Count > 0)
            {
                int i = queue.Dequeue();
                if (dist[i] >= MaxFill) continue;
                int x = i % n, y = i / n;
                for (int d = 0; d < 4; d++)
                {
                    int xx = x + (d == 0 ? 1 : d == 1 ? -1 : 0), yy = y + (d == 2 ? 1 : d == 3 ? -1 : 0);
                    if (xx < 0 || yy < 0 || xx >= n || yy >= n) continue;
                    int j = yy * n + xx;
                    if (kind[j] != Unknown) continue;
                    kind[j] = kind[i]; dist[j] = (byte)(dist[i] + 1);
                    queue.Enqueue(j);
                }
            }
            // far from anything clear (a large roof's shadow, a coloured pitch): hard ground by its brightness
            for (int i = 0; i < kind.Length; i++)
                if (kind[i] == Unknown) kind[i] = px[i].maxColorComponent > 0.5f ? Paved : Tar;

            // hard ground: paving or asphalt by the majority within 10 m. Per pixel, every bright stripe of sunlight
            // between two houses' shadows became a band of paving in the asphalt. (4 m while the terrain blended its
            // grounds softly; with firm borders a yard is one or the other, not a camouflage of both.)
            const int R = 9;
            int w = n + 1;
            var paved = new int[w * w]; var hard = new int[w * w];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    byte k = kind[y * n + x];
                    int i = (y + 1) * w + x + 1;
                    paved[i] = (k == Paved ? 1 : 0) + paved[i - 1] + paved[i - w] - paved[i - w - 1];
                    hard[i] = (k == Paved || k == Tar ? 1 : 0) + hard[i - 1] + hard[i - w] - hard[i - w - 1];
                }
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int i = y * n + x;
                    if (kind[i] != Paved && kind[i] != Tar) continue;
                    kind[i] = 2 * Box(paved, n, x, y, R) > Box(hard, n, x, y, R) ? Paved : Tar;
                }
            // beside a street the streets know better than the photo, which cannot tell paving from asphalt in a
            // house's shade: hard ground beside a pavement or a path is paving, beside a carriageway asphalt
            for (int i = 0; i < kind.Length; i++)
            {
                if (kind[i] != Paved && kind[i] != Tar) continue;
                int h = hints[i] & HintStreet;
                if (h == 1) kind[i] = Paved; else if (h == 2) kind[i] = Tar;
            }
            // Beside a gravel path (a park, the plateau at the cable car's upper station) the photo's light ground is
            // trodden earth: as paving it lay in blots of paving stones round every path. At a house it stays what it
            // is: round a gravelled square in the old town the paving in front of the houses had turned into earth.
            {
                int earth = 0;
                for (int i = 0; i < kind.Length; i++)
                    if ((kind[i] == Paved || kind[i] == Tar) && (hints[i] & HintStreet) == 3 && !house[i]) { kind[i] = Soil; earth++; }
                Debug.Log($"FPV Sim: Bodendetails – heller Boden neben Kieswegen wird Erde: {earth} Punkte");
            }
            // A small patch of green in the hard ground beside a street, where the map has no lawn: a crown's rim, a
            // hedge, a verge of a few square metres. The terrain blends its ground over a metre, so such a patch came
            // out as a green blot with grey stains and no edge. It takes the hard ground of its street; the lawns the
            // map knows are surfaces of their own, and anything larger stays what the photo says.
            {
                var seen = new bool[kind.Length];
                var stack = new System.Collections.Generic.Stack<int>();
                var part = new System.Collections.Generic.List<int>();
                for (int start = 0; start < kind.Length; start++)
                {
                    // what lies under a street's surface is not seen and joins nothing: under the paving the photo's
                    // green (crowns over the street) would tie all the patches of a street into one large lawn
                    if (seen[start] || kind[start] != Lawn || (hints[start] & HintOnStreet) != 0) continue;
                    part.Clear(); stack.Push(start); seen[start] = true;
                    int beside = 0; bool mapped = false;
                    while (stack.Count > 0)
                    {
                        int i = stack.Pop(); part.Add(i);
                        int h = hints[i] & HintStreet;
                        if (h == 1 || h == 2) beside++;
                        if ((hints[i] & HintLawn) != 0) mapped = true;
                        int x = i % n, y = i / n;
                        if (x > 0 && !seen[i - 1] && kind[i - 1] == Lawn && (hints[i - 1] & HintOnStreet) == 0) { seen[i - 1] = true; stack.Push(i - 1); }
                        if (x < n - 1 && !seen[i + 1] && kind[i + 1] == Lawn && (hints[i + 1] & HintOnStreet) == 0) { seen[i + 1] = true; stack.Push(i + 1); }
                        if (y > 0 && !seen[i - n] && kind[i - n] == Lawn && (hints[i - n] & HintOnStreet) == 0) { seen[i - n] = true; stack.Push(i - n); }
                        if (y < n - 1 && !seen[i + n] && kind[i + n] == Lawn && (hints[i + n] & HintOnStreet) == 0) { seen[i + n] = true; stack.Push(i + n); }
                    }
                    if (mapped || part.Count > SmallPatch || 2 * beside < part.Count) continue;
                    // paving, also beside a carriageway: what is left open between a road and its pavement is a verge
                    // or a parking bay, and as asphalt the patch was a dark blot in the pavement. The green under
                    // the rim of the surfaces around it goes with it (their edge does not cover a whole sample).
                    foreach (int i in part)
                    {
                        kind[i] = Paved;
                        int x = i % n, y = i / n;
                        for (int dy = -2; dy <= 2; dy++)
                            for (int dx = -2; dx <= 2; dx++)
                            {
                                int xx = x + dx, yy = y + dy;
                                if (xx < 0 || yy < 0 || xx >= n || yy >= n) continue;
                                int j = yy * n + xx;
                                if (kind[j] == Lawn && (hints[j] & HintOnStreet) != 0 && (hints[j] & HintLawn) == 0) kind[j] = Paved;
                            }
                    }
                }
            }
            // Asphalt that touches no street and lies in green: the shadow of a tree or a wall on a lawn, dark and grey
            // in the photo. With firm borders such a patch is a grey blot in a park (the plateau at the cable car's
            // upper station was full of them). It is lawn.
            {
                var seen = new bool[kind.Length];
                var stack = new System.Collections.Generic.Stack<int>();
                var part = new System.Collections.Generic.List<int>();
                int turned = 0;
                for (int start = 0; start < kind.Length; start++)
                {
                    if (seen[start] || kind[start] != Tar) continue;
                    part.Clear(); stack.Push(start); seen[start] = true;
                    bool street = false; int green = 0, other = 0;
                    while (stack.Count > 0)
                    {
                        int i = stack.Pop(); part.Add(i);
                        if ((hints[i] & (HintStreet | HintOnStreet)) != 0) street = true;
                        int x = i % n, y = i / n;
                        for (int d = 0; d < 4; d++)
                        {
                            int xx = x + (d == 0 ? -1 : d == 1 ? 1 : 0), yy = y + (d == 2 ? -1 : d == 3 ? 1 : 0);
                            if (xx < 0 || yy < 0 || xx >= n || yy >= n) continue;
                            int j = yy * n + xx;
                            if (kind[j] == Tar) { if (!seen[j]) { seen[j] = true; stack.Push(j); } }
                            else if (kind[j] == Lawn) green++;
                            else other++;
                        }
                    }
                    if (street || part.Count > ShadowOnLawn || green < 2 * other) continue;
                    foreach (int i in part) kind[i] = Lawn;
                    turned += part.Count;
                }
                Debug.Log($"FPV Sim: Bodendetails – Asphalt ohne Straße im Grünen wird Rasen: {turned} Punkte");
            }
            // Hard ground that touches no street, runs along no house and lies in green: light ground in a park that the map
            // does not know (a worn lawn, a sandy forecourt), with the shadows of the trees on it as asphalt. With firm
            // borders it was a blot of paving stones with islands of grass in it (the plateau at the cable car's upper
            // station). It is lawn. Paving and asphalt count as one piece here: a light patch and the shadow across it
            // kept each other from being lawn, and came out as one grey blot.
            {
                var seen = new bool[kind.Length];
                var stack = new System.Collections.Generic.Stack<int>();
                var part = new System.Collections.Generic.List<int>();
                int turned = 0;
                for (int start = 0; start < kind.Length; start++)
                {
                    if (seen[start] || !FreeHard(kind, hints, house, start)) continue;
                    part.Clear(); stack.Push(start); seen[start] = true;
                    bool street = false; int walls = 0, green = 0, other = 0;
                    while (stack.Count > 0)
                    {
                        int i = stack.Pop(); part.Add(i);
                        if ((hints[i] & HintStreet) != 0) street = true;
                        int x = i % n, y = i / n;
                        for (int d = 0; d < 4; d++)
                        {
                            int xx = x + (d == 0 ? -1 : d == 1 ? 1 : 0), yy = y + (d == 2 ? -1 : d == 3 ? 1 : 0);
                            if (xx < 0 || yy < 0 || xx >= n || yy >= n) continue;
                            int j = yy * n + xx;
                            if (FreeHard(kind, hints, house, j)) { if (!seen[j]) { seen[j] = true; stack.Push(j); } }
                            else if (house[j]) walls++;
                            else if ((hints[j] & HintOnStreet) != 0) street = true;
                            else if (kind[j] == Lawn || kind[j] == Soil) green++;
                            else other++;
                        }
                    }
                    // at a house: a forecourt runs along its wall; a worn patch of a lawn that touches a wall with a
                    // sample or two (a sixth of its edge at most) is still a patch of lawn
                    if (street || 6 * walls > green || part.Count > PavingInGreen || green < 2 * other) continue;
                    foreach (int i in part) kind[i] = Lawn;
                    turned += part.Count;
                }
                Debug.Log($"FPV Sim: Bodendetails – harter Boden ohne Straße und Haus im Grünen wird Rasen: {turned} Punkte");
            }
            // A yard, a car park, a forecourt is of one ground. The photo and the streets' hints decide sample by
            // sample; with firm borders that made a patchwork of paving and asphalt, with straight seams where the
            // hint of a path met that of a road. Every connected piece of open hard ground up to YardMax samples
            // (not under a street's surface, not under a roof) takes the ground of its majority.
            {
                var seen = new bool[kind.Length];
                var stack = new System.Collections.Generic.Stack<int>();
                var part = new System.Collections.Generic.List<int>();
                int yards = 0;
                for (int start = 0; start < kind.Length; start++)
                {
                    if (seen[start] || !OpenHard(kind, hints, start)) continue;
                    part.Clear(); stack.Push(start); seen[start] = true;
                    int nPaved = 0, mapPaved = 0, mapTar = 0;
                    while (stack.Count > 0)
                    {
                        int i = stack.Pop(); part.Add(i);
                        if (kind[i] == Paved) nPaved++;
                        int hs = hints[i] & HintStreet;
                        if (hs == 1) mapPaved++; else if (hs == 2) mapTar++;
                        int x = i % n, y = i / n;
                        if (x > 0 && !seen[i - 1] && OpenHard(kind, hints, i - 1)) { seen[i - 1] = true; stack.Push(i - 1); }
                        if (x < n - 1 && !seen[i + 1] && OpenHard(kind, hints, i + 1)) { seen[i + 1] = true; stack.Push(i + 1); }
                        if (y > 0 && !seen[i - n] && OpenHard(kind, hints, i - n)) { seen[i - n] = true; stack.Push(i - n); }
                        if (y < n - 1 && !seen[i + n] && OpenHard(kind, hints, i + n)) { seen[i + n] = true; stack.Push(i + n); }
                    }
                    if (part.Count > YardMax || nPaved == 0 || nPaved == part.Count) continue;
                    // Where the map knows the ground along the piece's edges (a tenth of it or more lies beside a street),
                    // the map decides, else the photo: the strip under the trees beside the car park at the Rhine was
                    // asphalt along the car park and, by the photo's majority, paving as a whole - a wedge of setts
                    // in the car park's asphalt.
                    byte to = 10 * (mapPaved + mapTar) >= part.Count ? (mapPaved >= mapTar ? Paved : Tar) : (2 * nPaved >= part.Count ? Paved : Tar);
                    foreach (int i in part) kind[i] = to;
                    yards++;
                }
                Debug.Log($"FPV Sim: Bodendetails – {yards} Höfe und Plätze mit gemischtem Boden vereinheitlicht");
            }
            // noise of the photo: a single pixel of lawn in hard ground, a single pixel of hard ground in a lawn
            var before = (byte[])kind.Clone();
            for (int y = 1; y < n - 1; y++)
                for (int x = 1; x < n - 1; x++)
                {
                    int i = y * n + x;
                    byte k = before[i];
                    if (k == River || k == Unknown) continue;
                    int nl = 0, np = 0, nt = 0;
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            byte o = before[i + dy * n + dx];
                            if (o == Lawn) nl++; else if (o == Paved) np++; else if (o == Tar) nt++;
                        }
                    if (k == Lawn && nl <= 3 && np + nt > 0 && (hints[i] & HintLawn) == 0) kind[i] = np >= nt ? Paved : Tar;
                    else if (k != Lawn && nl >= 7) kind[i] = Lawn;
                }
            for (int i = 0; i < kind.Length; i++)
                if ((hints[i] & HintCovered) != 0 && kind[i] != River) kind[i] |= Covered;
            return kind;
        }

        /// <summary>Hard ground that is seen: not under a street's surface and not under a roof.</summary>
        static bool OpenHard(byte[] kind, byte[] hints, int i)
        {
            if (kind[i] != Paved && kind[i] != Tar) return false;
            int h = hints[i];
            return (h & HintOnStreet) == 0 && ((h & HintCovered) == 0 || (h & HintCrown) != 0);
        }

        /// <summary>Hard ground that is not under a street's surface and not under a house (see Houses).</summary>
        static bool FreeHard(byte[] kind, byte[] hints, bool[] house, int i)
        {
            if (kind[i] != Paved && kind[i] != Tar) return false;
            return (hints[i] & HintOnStreet) == 0 && !house[i];
        }

        /// <summary>
        /// Where a house stands: what the hint has as covered and no crown, in connected pieces that hold a
        /// building's footprint. The other pieces are things the canopy mask saw standing free: a young tree, a lamp
        /// post, a lattice tower, a cabin on the cable car's rope. Counted as houses, they kept the worn ground round
        /// them from becoming lawn (hard ground "at a house" stays), and lay as grey blots in the lawn beside the
        /// cable car's upper station.
        /// </summary>
        static bool[] Houses(byte[] hints, int n)
        {
            var house = new bool[hints.Length];
            var seen = new bool[hints.Length];
            var stack = new System.Collections.Generic.Stack<int>();
            var part = new System.Collections.Generic.List<int>();
            bool Roof(int i) => (hints[i] & HintCovered) != 0 && (hints[i] & HintCrown) == 0;
            int free = 0;
            for (int start = 0; start < hints.Length; start++)
            {
                if (seen[start] || !Roof(start)) continue;
                part.Clear(); stack.Push(start); seen[start] = true;
                bool built = false;
                while (stack.Count > 0)
                {
                    int i = stack.Pop(); part.Add(i);
                    if ((hints[i] & HintBuilt) != 0) built = true;
                    int x = i % n, y = i / n;
                    if (x > 0 && !seen[i - 1] && Roof(i - 1)) { seen[i - 1] = true; stack.Push(i - 1); }
                    if (x < n - 1 && !seen[i + 1] && Roof(i + 1)) { seen[i + 1] = true; stack.Push(i + 1); }
                    if (y > 0 && !seen[i - n] && Roof(i - n)) { seen[i - n] = true; stack.Push(i - n); }
                    if (y < n - 1 && !seen[i + n] && Roof(i + n)) { seen[i + n] = true; stack.Push(i + n); }
                }
                if (!built) { free += part.Count; continue; }
                foreach (int i in part) house[i] = true;
            }
            Debug.Log($"FPV Sim: Bodendetails – {free} Punkte der Kronenmaske stehen frei und sind kein Haus");
            return house;
        }

        /// <summary>Sum of a summed-area table (n + 1 wide) over the pixels within r of (x, y).</summary>
        static int Box(int[] sum, int n, int x, int y, int r)
        {
            int x0 = Mathf.Max(0, x - r), x1 = Mathf.Min(n, x + r + 1), y0 = Mathf.Max(0, y - r), y1 = Mathf.Min(n, y + r + 1);
            return sum[y1 * (n + 1) + x1] - sum[y0 * (n + 1) + x1] - sum[y1 * (n + 1) + x0] + sum[y0 * (n + 1) + x0];
        }

        /// <summary>
        /// The ground under crowns and roofs: what most of the open ground around is, within the smallest of a few
        /// windows (4 to 16 pixels) that shows some of it. The nearest clear pixel alone will not do: the rim of
        /// a crown is green, and one such pixel turned the ground under a whole row of trees into lawn.
        /// Ground under a street does not count (the terrain is not seen there, and a wood beside a road is no
        /// asphalt), nor does water. With no open ground near: under crowns it is a wood, so forest floor (the
        /// dark crowns were read as asphalt); at a building the image's colour stays, as before.
        /// </summary>
        static void VoteUnderCover(byte[] kind, byte[] hints, int n)
        {
            const int Enough = 10;
            int w = n + 1;
            var lawn = new int[w * w]; var paved = new int[w * w]; var tar = new int[w * w];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int j = y * n + x;
                    // a gravel path counts as what the photo shows there (light ground): the terrain under it looks the
                    // same. Left out like a paved street, the lawn in a gravelled square was all the open ground its
                    // houses saw, and the paving in front of them became lawn up to the walls.
                    bool gravel = (hints[j] & HintStreet) == 3 && (hints[j] & HintCovered) == 0;
                    byte k = (hints[j] & (HintOnStreet | HintCovered)) == 0 || (hints[j] & HintLawn) != 0 || gravel ? kind[j] : Unknown;
                    int i = (y + 1) * w + x + 1;
                    lawn[i] = (k == Lawn ? 1 : 0) + lawn[i - 1] + lawn[i - w] - lawn[i - w - 1];
                    paved[i] = (k == Paved ? 1 : 0) + paved[i - 1] + paved[i - w] - paved[i - w - 1];
                    tar[i] = (k == Tar ? 1 : 0) + tar[i - 1] + tar[i - w] - tar[i - w - 1];
                }
            int covered = 0, voted = 0, wood = 0;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int i = y * n + x;
                    if ((hints[i] & HintCovered) == 0 || (hints[i] & HintLawn) != 0 || kind[i] == River) continue;
                    covered++;
                    bool done = false;
                    // under a crown the window starts at 9 m and needs more open ground: at 4 m a tree in a lawn whose
                    // crown reaches over a path saw only the path, and stood in a blot of paving the shape of its crown
                    bool crown = (hints[i] & HintCrown) != 0;
                    for (int r = crown ? 8 : 4; r <= 16 && !done; r *= 2)
                    {
                        int nl = Box(lawn, n, x, y, r), np = Box(paved, n, x, y, r), nt = Box(tar, n, x, y, r);
                        if (nl + np + nt < (crown ? 3 * Enough : Enough)) continue;
                        // under a crown hard ground needs a clear majority (two to one): a tree in a park that stands
                        // near a path or a building has earth under it, and with a bare majority it stood in a blot of
                        // paving the shape of its crown; in a paved square there is no lawn to outvote
                        if (crown) kind[i] = np + nt > 2 * nl ? (np >= nt ? Paved : Tar) : Lawn;
                        else kind[i] = nl > np + nt ? Lawn : np >= nt ? Paved : Tar;
                        done = true;
                    }
                    if (done) voted++;
                    else if ((hints[i] & HintCrown) != 0) { kind[i] = Lawn; wood++; }
                }
            float tot = n * n / 100f;
            Debug.Log($"FPV Sim: Boden unter Kronen und Dächern – {covered / tot:F0} % der Fläche, davon nach dem offenen Boden daneben {voted / tot:F0} %, Waldboden {wood / tot:F0} %");
        }

        /// <summary>
        /// ground_hint.png of tools/citypipeline/streets.py as a function of (u, v) on the terrain. Bits:
        /// HintStreet (1 = hard ground here is paving, 2 = asphalt, 3 = trodden earth beside a gravel path), HintLawn (the map has a lawn here),
        /// HintCovered (the aerial image shows a crown or a roof here, not the ground), HintCrown (a crown),
        /// HintOnStreet (a street's surface lies over the terrain here), HintBuilt (a building's footprint). Null if the file is missing.
        /// </summary>
        public static System.Func<float, float, int> GroundHint(string path)
        {
            if (!File.Exists(path)) return null;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            if (!t.LoadImage(File.ReadAllBytes(path))) { Object.DestroyImmediate(t); return null; }
            int w = t.width, h = t.height;
            var px = t.GetPixels32();          // row 0 = bottom = south, like the terrain
            Object.DestroyImmediate(t);
            return (u, v) =>
            {
                var c = px[Mathf.Clamp((int)(v * h), 0, h - 1) * w + Mathf.Clamp((int)(u * w), 0, w - 1)];
                return (c.r < 20 ? 0 : c.r < 60 ? 3 : c.r < 180 ? 1 : 2) | (c.g > 127 ? HintLawn : 0) | (c.b > 60 ? HintCovered : 0) | (c.b > 200 ? HintCrown : 0)
                       | (c.b > 150 && c.b < 200 ? HintBuilt : 0)
                       | ((c.r > 20 && c.r < 40) || (c.r > 90 && c.r < 110) || (c.r > 210 && c.r < 230) ? HintOnStreet : 0);
            };
        }

        /// <summary>
        /// Under tree crowns the aerial image shows the crowns from above (dark green), which looks like a
        /// black hole once our own trees stand there and cast shadow. Lawn and bare ground there get mostly grass
        /// instead, thin towards the trunk. Hard ground under trees (alleys on plazas, a promenade, a car park)
        /// stays what it is: as grass, every tree stood in a round blot of lawn. Spots: x, z normalised, crown
        /// radius in metres.
        /// </summary>
        public static void UnderTrees(TerrainData data, System.Collections.Generic.List<Vector3> spots)
        {
            if (spots == null || spots.Count == 0 || data.alphamapLayers < 4) return;
            int n = data.alphamapWidth;
            var a = data.GetAlphamaps(0, 0, n, n);
            float mPerPx = data.size.x / n;
            int changed = 0;
            int nl = data.alphamapLayers;
            bool soil = nl > EarthLayer;
            var done = new bool[n, n];
            foreach (var sp in spots)
            {
                float cx = sp.x * n, cz = sp.y * n, rad = sp.z / mPerPx;
                int x0 = Mathf.Max(0, (int)(cx - rad)), x1 = Mathf.Min(n - 1, (int)(cx + rad));
                int z0 = Mathf.Max(0, (int)(cz - rad)), z1 = Mathf.Min(n - 1, (int)(cz + rad));
                for (int z = z0; z <= z1; z++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float dx = x + 0.5f - cx, dz = z + 0.5f - cz;
                        if (dx * dx + dz * dz > rad * rad) continue;
                        if (a[z, x, 1] > 0f || a[z, x, 3] > 0f || done[z, x]) continue;    // paving, asphalt, or already done
                        if (nl > 4 && a[z, x, 4] > 0.3f) continue;       // rock on a steep slope stays
                        done[z, x] = true;
                        // in the shade of a crown the lawn is thin: earth with sparse grass towards the trunk, lawn at the rim
                        float rim = Mathf.Sqrt(dx * dx + dz * dz) / Mathf.Max(rad, 0.5f);
                        float e = soil ? Mathf.Lerp(0.75f, 0.25f, Mathf.SmoothStep(0f, 1f, rim)) : 0f;
                        for (int l = 0; l < nl; l++) a[z, x, l] = 0f;
                        a[z, x, 0] = 1f - UnderTreeGrass;
                        a[z, x, 2] = UnderTreeGrass * (1f - e);
                        if (soil) a[z, x, EarthLayer] = UnderTreeGrass * e;
                        changed++;
                    }
            }
            Persist(data, a);
            Debug.Log($"FPV Sim: Rasen unter Baumkronen: {changed * 100f / (n * n):F1} % der Fläche");
        }

        /// <summary>
        /// The terrain's material (Shaders/Gelaende.shader): paving, lawn and asphalt with the scans and the look of
        /// the street surfaces "sidewalk", "lawn" and "asphalt", rock and earth as before. Null without the shader.
        /// </summary>
        public static Material TerrainMaterial(TerrainData data, Texture2D ortho, string gen)
        {
            var sh = Shader.Find("FPVSim/Gelaende");
            if (sh == null) return null;
            var m = new Material(sh) { name = "Gelaende" };
            m.SetTexture("_Ortho", ortho);
            var noise = StreetImporter.Noise(gen);
            if (noise != null) m.SetTexture("_NoiseMap", noise);
            Ground(m, "P", StreetImporter.Look("sidewalk"));
            Ground(m, "G", StreetImporter.Look("lawn"));
            Ground(m, "A", StreetImporter.Look("asphalt"));
            Ground(m, "R", new StreetImporter.Surface { tex = "Rock023", tile = 9.0f, smooth = 0.10f, mean = 0.26f, tint = new Color(0.82f, 0.80f, 0.76f), mix = true, gloss = 0.3f });
            Ground(m, "E", new StreetImporter.Surface { tex = "Ground003", tile = 3.0f, smooth = 0.06f, mean = 0.20f, tint = new Color(0.80f, 0.82f, 0.74f), mix = true, gloss = 0.2f });
            m.SetVector("_Bumps", new Vector4(1f, 1f, 1f, 1.3f));
            m.SetVector("_BumpE", new Vector4(1.1f, 0f, 0f, 0f));
            // a border moves by up to a fifth of a weight with the scans' relief and is a twentieth wide: some 30 and 8 cm
            m.SetVector("_Kanten", new Vector4(0.22f, 0.05f, MapRes / Mathf.Max(data.size.x, 1f), 0f));
            BindWeights(m, data);
            return m;
        }

        static void Ground(Material m, string x, StreetImporter.Surface s)
        {
            var col = StreetImporter.LoadCc0(s.tex + "_Color.jpg", false);
            var nrm = StreetImporter.LoadCc0(s.tex + "_Normal.jpg", true);
            var worn = s.worn != null ? StreetImporter.LoadCc0(s.worn + "_Color.jpg", false) : null;
            if (col != null) m.SetTexture("_Scan" + x, col);
            if (nrm != null) m.SetTexture("_Scan" + x + "n", nrm);
            if (worn != null) m.SetTexture("_Scan" + x + "w", worn);
            m.SetVector("_Look" + x, new Vector4(1f / s.tile, s.mix && col != null ? 1f : 0f, s.macro, s.gloss));
            m.SetVector("_Tint" + x, new Vector4(s.tint.r, s.tint.g, s.tint.b, s.smooth));
            m.SetVector("_Mean" + x, new Vector4(col != null ? s.mean : 1f, worn != null ? 1f / s.wornTile : 1f, worn != null ? s.wornAmount : 0f,
                                                 worn != null && s.wornMean > 0f ? s.mean / s.wornMean : 1f));
        }

        /// <summary>Gives the material the terrain's weight textures as they are now (call again after the last change of the weights).</summary>
        public static void BindWeights(Material m, TerrainData data)
        {
            if (m == null || !m.HasProperty("_CtlA")) return;
            var tex = data.alphamapTextures;
            if (tex.Length > 0) m.SetTexture("_CtlA", tex[0]);
            if (tex.Length > 1) m.SetTexture("_CtlB", tex[1]);
            EditorUtility.SetDirty(m);
        }

        /// <summary>
        /// Call after the TerrainData has become an asset: writes the weights again and stores the splat
        /// textures inside the asset. Otherwise they are lost when the scene is reopened.
        /// </summary>
        public static void Persist(TerrainData data, float[,,] weights)
        {
            data.SetAlphamaps(0, 0, weights);
            WriteLayerMap(weights);
            int added = 0;
            foreach (var tex in data.alphamapTextures)
                if (tex != null && !AssetDatabase.Contains(tex))
                {
                    tex.name = "Splat" + added;
                    AssetDatabase.AddObjectToAsset(tex, data);
                    added++;
                }
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            Debug.Log($"FPV Sim: Bodendetails gespeichert ({data.alphamapTextures.Length} Splat-Texturen, {added} neu angehängt)");
        }

        /// <summary>
        /// Logs/ground_layers.png in the project folder: the ground as the terrain got it, north up, one pixel per
        /// alphamap pixel. Paving light, asphalt dark grey, lawn green, meadow yellow-green, earth brown, rock mid
        /// grey, the plain aerial image magenta; mixed where layers mix. To check the ground against the aerial
        /// image without flying there.
        /// </summary>
        static void WriteLayerMap(float[,,] a)
        {
            int n = a.GetLength(0), nl = Mathf.Min(a.GetLength(2), Layers);
            var cols = new[] { new Color(1f, 0f, 1f), new Color(0.84f, 0.80f, 0.70f), new Color(0.27f, 0.67f, 0.24f), new Color(0.35f, 0.35f, 0.39f),
                               new Color(0.55f, 0.55f, 0.55f), new Color(0.60f, 0.75f, 0.24f), new Color(0.59f, 0.43f, 0.27f) };
            var px = new Color[n * n];
            for (int z = 0; z < n; z++)
                for (int x = 0; x < n; x++)
                {
                    Color c = Color.black;
                    for (int l = 0; l < nl; l++) c += cols[l] * a[z, x, l];
                    c.a = 1f;
                    px[z * n + x] = c;
                }
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            t.SetPixels(px); t.Apply(false);
            Directory.CreateDirectory("Logs");
            File.WriteAllBytes("Logs/ground_layers.png", t.EncodeToPNG());
            Object.DestroyImmediate(t);
        }

        /// <summary>
        /// A detail layer from a CC0 scan (Textures/CC0/&lt;scan&gt;_Color.jpg and _Normal.jpg); the generated texture
        /// stands in if the scan is missing. tile = metres the texture covers.
        /// </summary>
        static TerrainLayer Layer(string folder, string name, string scan, System.Func<string, Texture2D> fallback,
                                  float tile, float normalScale, float smoothness, Color tint)
        {
            var tex = StreetImporter.LoadCc0(scan + "_Color.jpg", false);
            var nrm = tex != null ? StreetImporter.LoadCc0(scan + "_Normal.jpg", true) : null;
            if (tex == null) tex = fallback(folder);
            var l = new TerrainLayer
            {
                diffuseTexture = tex,
                normalMapTexture = nrm,
                normalScale = normalScale,
                diffuseRemapMax = new Vector4(tint.r, tint.g, tint.b, 1f),
                tileSize = new Vector2(tile, tile),
                smoothnessSource = TerrainLayerSmoothnessSource.Constant,
                smoothness = smoothness,
                metallic = 0f,
            };
            string p = folder + "/Detail_" + name + ".terrainlayer";
            AssetDatabase.DeleteAsset(p);
            AssetDatabase.CreateAsset(l, p);
            return l;
        }

        /// <summary>
        /// The aerial image, box-averaged down to n x n on the CPU. Read from the image file itself,
        /// because a GPU readback returns black when Unity runs without graphics (batch mode).
        /// Row 0 is the south edge, as in the texture.
        /// </summary>
        internal static Color[] Small(Texture2D src, int n)
        {
            string key = AssetDatabase.GetAssetPath(src) + "@" + n;
            if (smallKey != key || small == null) { small = ReadSmall(src, n); smallKey = key; }
            return small;
        }

        static Color[] small;
        static string smallKey;

        static Color[] ReadSmall(Texture2D src, int n)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
            string path = AssetDatabase.GetAssetPath(src);
            if (string.IsNullOrEmpty(path) || !t.LoadImage(File.ReadAllBytes(path)))
            {
                Object.DestroyImmediate(t);
                Debug.LogWarning("FPV Sim: Luftbild nicht lesbar, keine Bodendetails");
                return new Color[n * n];
            }
            int w = t.width, h = t.height;
            var src32 = t.GetPixels32();
            Object.DestroyImmediate(t);
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
            {
                int y0 = y * h / n, y1 = Mathf.Max(y0 + 1, (y + 1) * h / n);
                for (int x = 0; x < n; x++)
                {
                    int x0 = x * w / n, x1 = Mathf.Max(x0 + 1, (x + 1) * w / n);
                    int r = 0, g = 0, b = 0, cnt = 0;
                    for (int yy = y0; yy < y1; yy++)
                    {
                        int row = yy * w;
                        for (int xx = x0; xx < x1; xx++)
                        {
                            var c = src32[row + xx];
                            r += c.r; g += c.g; b += c.b; cnt++;
                        }
                    }
                    px[y * n + x] = new Color(r / (255f * cnt), g / (255f * cnt), b / (255f * cnt), 1f);
                }
            }
            return px;
        }

        // ---------------- procedural tiling textures (512 px) ----------------

        static Texture2D Save(string folder, string name, Color[] px, int n)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true);
            t.SetPixels(px); t.Apply();
            string path = folder + "/Detail_" + name + ".png";
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.anisoLevel = 8;
            imp.textureCompression = TextureImporterCompression.CompressedHQ;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Tileable value noise, 0..1.</summary>
        static float Noise(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            float v00 = Hash(x0, y0, period, seed), v10 = Hash(x0 + 1, y0, period, seed);
            float v01 = Hash(x0, y0 + 1, period, seed), v11 = Hash(x0 + 1, y0 + 1, period, seed);
            return Mathf.Lerp(Mathf.Lerp(v00, v10, fx), Mathf.Lerp(v01, v11, fx), fy);
        }

        static float Hash(int x, int y, int period, int seed)
        {
            x = ((x % period) + period) % period; y = ((y % period) + period) % period;
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 982451653);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xffff) / 65535f;
        }

        static float Fbm(int px, int py, int n, int baseCells, int seed)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int o = 0; o < 5; o++)
            {
                int cells = baseCells << o;
                sum += amp * Noise(px * cells / (float)n, py * cells / (float)n, cells, seed + o * 17);
                norm += amp; amp *= 0.5f;
            }
            return sum / norm;
        }

        /// <summary>Light sandstone-grey paving, stones about 40 x 40 cm in staggered rows.</summary>
        static Texture2D PavingTex(string folder)
        {
            const int n = 512, rows = 8, cols = 8;
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int row = y * rows / n;
                    float sx = x + (row % 2 == 0 ? 0 : n / cols / 2);
                    int col = (int)(sx * cols / n) % cols;
                    float fx = (sx * cols / n) % 1f, fy = (y * rows / (float)n) % 1f;
                    float edge = Mathf.Min(Mathf.Min(fx, 1 - fx), Mathf.Min(fy, 1 - fy));
                    float stone = 0.80f + 0.12f * (Hash(col, row, 64, 3) - 0.5f) + 0.10f * (Fbm(x, y, n, 16, 5) - 0.5f);
                    float joint = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(edge / 0.06f));
                    float v = Mathf.Lerp(0.45f, stone, joint);
                    px[y * n + x] = new Color(v * 0.97f, v * 0.95f, v * 0.90f, 1f);
                }
            return Save(folder, "Pflaster", px, n);
        }

        static Texture2D GrassTex(string folder)
        {
            const int n = 512;
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float f = Fbm(x, y, n, 8, 11);
                    float blades = Hash(x, y, n, 13);
                    float v = 0.55f + 0.35f * (f - 0.5f) + 0.25f * (blades - 0.5f);
                    px[y * n + x] = new Color(0.36f * v, 0.55f * v, 0.22f * v, 1f);
                }
            return Save(folder, "Gras", px, n);
        }

        /// <summary>Grey-brown greywacke/slate rock with layered bands and cracks (the Rhine valley rock).</summary>
        static Texture2D RockTex(string folder)
        {
            const int n = 512;
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float big = Fbm(x, y, n, 3, 41);
                    float mid = Fbm(x, y, n, 12, 43);
                    // bands that wander a little: rock strata
                    float band = Mathf.Sin((y / (float)n * 9f + big * 2.5f) * Mathf.PI * 2f) * 0.5f + 0.5f;
                    float crack = Mathf.Abs(Fbm(x, y, n, 6, 47) - 0.5f);
                    float crackDark = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(crack / 0.035f));
                    float v = (0.42f + 0.22f * (big - 0.5f) + 0.16f * (mid - 0.5f) + 0.07f * (band - 0.5f)) * Mathf.Lerp(0.55f, 1f, crackDark);
                    float warm = 0.03f * (Fbm(x, y, n, 5, 49) - 0.5f);
                    px[y * n + x] = new Color(v * (1.04f + warm), v * 1.0f, v * (0.93f - warm), 1f);
                }
            return Save(folder, "Fels", px, n);
        }

        static Texture2D AsphaltTex(string folder)
        {
            const int n = 512;
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float f = Fbm(x, y, n, 4, 21);
                    float grain = Hash(x, y, n, 23);
                    float v = 0.30f + 0.10f * (f - 0.5f) + 0.12f * (grain - 0.5f);
                    px[y * n + x] = new Color(v, v, v * 1.02f, 1f);
                }
            return Save(folder, "Asphalt", px, n);
        }
    }
}
