using System.Collections.Generic;
using UnityEngine;

namespace FPVSim.Game
{
    /// <summary>
    /// Shared materials for the drone models (made once per drone class, never per frame). Plain colours only:
    /// no logos, no textures, no brand colours.
    /// </summary>
    public static class DroneMaterials
    {
        // palette slots
        public const int Carbon = 0;    // frame plates and arms: dark, matt
        public const int Plastic = 1;   // guards, ducts, printed parts
        public const int Metal = 2;     // standoffs, screws, lens ring
        public const int Bell = 3;      // motor bell
        public const int Pcb = 4;       // flight controller / ESC boards
        public const int Copper = 5;    // solder pads
        public const int Rubber = 6;    // pads and foam under the battery
        public const int Cell = 7;      // battery body
        public const int Label = 8;     // battery label colour
        public const int Lens = 9;      // camera glass
        public const int Black = 10;    // camera body, antenna, straps, parts
        public const int Red = 11;      // power wire
        public const int Crack = 12;    // dark crack streaks
        public const int PropCw = 13;   // props that turn clockwise
        public const int PropCcw = 14;  // props that turn counter-clockwise
        public const int Trim = 15;     // canopy, duct lip, connector
        public const int Splinter = 16; // pale frayed edge around a crack
        public const int BellBlue = 17; // anodised motor bell
        public const int White = 18;    // battery connector
        public const int BlueWire = 19; // battery lead and wrap
        public const int Tpu = 20;        // soft printed parts: skids, camera inserts, ramp (black, optionally pink)
        public const int Olive = 21;      // motor bell of the ERA 5
        public const int Strap = 22;      // battery strap fabric
        public const int Yellow = 23;     // power connector
        public const int GripDot = 24;    // dotted grip surface of the top plate
        public const int DuctBlue = 25;   // soft duct frame of the 65 mm whoop
        public const int Canopy = 26;     // pale canopy of the 65 mm whoop
        public const int PackGreen = 27;  // neon pattern of the 1S pack of the 65 mm whoop (no print)
        public const int PackYellow = 28;
        public const int Count = 29;

        static bool? tpuOverride;   // photo mode only: shows a colour without touching the player's saved choice

        /// <summary>Colour option for the soft printed parts of the ERA 5: black (standard) or pink. Kept in PlayerPrefs.</summary>
        public static bool TpuPink
        {
            get => tpuOverride ?? PlayerPrefs.GetInt("fpvsim.tpuPink", 0) != 0;
            set { tpuOverride = null; PlayerPrefs.SetInt("fpvsim.tpuPink", value ? 1 : 0); PlayerPrefs.Save(); Recolor(); }
        }

        /// <summary>Photo mode: show the soft parts pink or black for the next pictures, nothing is saved.</summary>
        public static void PhotoTpuPink(bool pink) { tpuOverride = pink; Recolor(); }

        // the materials are shared by every rig of the class: recolour them in place
        static void Recolor()
        {
            foreach (var kv in cache)
                if (kv.Value != null && kv.Value[Tpu] != null) SetColor(kv.Value[Tpu], TpuColor());
        }

        static Color TpuColor() => TpuPink ? new Color(0.92f, 0.22f, 0.62f) : new Color(0.045f, 0.045f, 0.05f);

        static void SetColor(Material m, Color c)
        {
            m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        }

        const int DrawQueue = 2600;

        static readonly Dictionary<string, Material[]> cache = new Dictionary<string, Material[]>();

        /// <summary>Palette for a model class: "whoop", "air65", "cine", "five" or "era".</summary>
        public static Material[] Palette(string cls)
        {
            if (cache.TryGetValue(cls, out var p) && p != null && p[0] != null) return p;
            p = new Material[Count];
            p[Carbon] = M("Drone carbon", new Color(0.085f, 0.085f, 0.095f), 0.22f, 0.1f);
            p[Metal] = M("Drone metal", new Color(0.62f, 0.63f, 0.66f), 0.75f, 0.9f);
            p[Bell] = M("Drone bell", new Color(0.22f, 0.23f, 0.27f), 0.65f, 0.85f);
            p[Pcb] = M("Drone pcb", new Color(0.03f, 0.30f, 0.13f), 0.5f, 0f);
            p[Copper] = M("Drone copper", new Color(0.75f, 0.46f, 0.20f), 0.6f, 0.85f);
            p[Rubber] = M("Drone rubber", new Color(0.04f, 0.04f, 0.045f), 0.08f, 0f);
            p[Cell] = M("Drone cell", new Color(0.09f, 0.09f, 0.11f), 0.35f, 0f);
            p[Lens] = M("Drone lens", new Color(0.02f, 0.03f, 0.06f), 0.95f, 0.2f);
            p[Black] = M("Drone black", new Color(0.03f, 0.03f, 0.035f), 0.3f, 0f);
            p[Red] = M("Drone wire", new Color(0.65f, 0.05f, 0.05f), 0.4f, 0f);
            p[Crack] = M("Drone crack", new Color(0.005f, 0.005f, 0.005f), 0.05f, 0f);
            p[Splinter] = M("Drone splinter", new Color(0.52f, 0.48f, 0.42f), 0.2f, 0f);
            p[BellBlue] = M("Drone bell blue", new Color(0.10f, 0.62f, 0.84f), 0.7f, 0.85f);
            p[White] = M("Drone white", new Color(0.90f, 0.91f, 0.93f), 0.35f, 0f);
            p[BlueWire] = M("Drone blue", new Color(0.10f, 0.28f, 0.78f), 0.4f, 0f);
            p[PropCw] = M("Drone prop cw", new Color(0.80f, 0.84f, 0.88f), 0.45f, 0f);
            p[PropCcw] = M("Drone prop ccw", new Color(0.95f, 0.45f, 0.10f), 0.45f, 0f);
            p[Tpu] = M("Drone tpu", TpuColor(), 0.28f, 0f);
            p[Olive] = M("Drone bell olive", new Color(0.30f, 0.34f, 0.18f), 0.55f, 0.7f);
            p[Strap] = M("Drone strap", new Color(0.05f, 0.05f, 0.055f), 0.05f, 0f);
            p[Yellow] = M("Drone connector", new Color(0.88f, 0.70f, 0.08f), 0.35f, 0f);
            p[GripDot] = M("Drone grip", new Color(0.17f, 0.17f, 0.19f), 0.18f, 0.1f);
            p[DuctBlue] = M("Drone duct blue", new Color(0.50f, 0.72f, 0.92f), 0.65f, 0f);
            p[PackGreen] = M("Drone pack green", new Color(0.48f, 0.80f, 0.10f), 0.35f, 0f);
            p[PackYellow] = M("Drone pack yellow", new Color(0.96f, 0.88f, 0.06f), 0.35f, 0f);
            p[Canopy] = M("Drone canopy pale", new Color(0.80f, 0.83f, 0.87f), 0.6f, 0f);
            switch (cls)
            {
                case "air65":
                    // pale-blue soft duct frame, pale canopy, black board, clear props with a faint white tint (all four the same)
                    p[DuctBlue] = Flat("Drone duct blue", new Color(0.74f, 0.88f, 0.98f), 0.88f);
                    p[Canopy] = Flat("Drone canopy milky", new Color(0.88f, 0.89f, 0.90f), 0.88f);
                    p[Plastic] = p[DuctBlue];
                    p[Trim] = p[Canopy];
                    p[Pcb] = M("Drone pcb", new Color(0.025f, 0.025f, 0.03f), 0.45f, 0f);
                    p[Label] = M("Drone label", new Color(0.12f, 0.12f, 0.14f), 0.35f, 0f);
                    p[PropCw] = Flat("Drone prop cw", new Color(0.84f, 0.87f, 0.92f), 0.80f);
                    p[PropCcw] = Flat("Drone prop ccw", new Color(0.84f, 0.87f, 0.92f), 0.80f);
                    break;
                case "era":
                    // carbon, black nylon and TPU, olive motor bells, black props with a grey tip tint on one pair
                    p[Plastic] = M("Drone nylon", new Color(0.04f, 0.04f, 0.045f), 0.3f, 0f);
                    p[Trim] = M("Drone trim", new Color(0.55f, 0.57f, 0.60f), 0.4f, 0f);
                    p[Label] = M("Drone label", new Color(0.12f, 0.12f, 0.14f), 0.3f, 0f);
                    p[PropCw] = M("Drone prop cw", new Color(0.86f, 0.88f, 0.90f), 0.45f, 0f);
                    p[PropCcw] = M("Drone prop ccw", new Color(0.86f, 0.88f, 0.90f), 0.45f, 0f);
                    break;
                case "whoop":
                    // smoke-grey duct frame, cyan canopy, black board, clear props (all four the same)
                    p[Plastic] = M("Drone guard", new Color(0.36f, 0.37f, 0.40f), 0.55f, 0f);
                    p[Trim] = M("Drone canopy", new Color(0.10f, 0.68f, 0.93f), 0.45f, 0f);
                    p[Pcb] = M("Drone pcb", new Color(0.025f, 0.025f, 0.03f), 0.45f, 0f);
                    p[Label] = M("Drone label", new Color(0.90f, 0.62f, 0.12f), 0.35f, 0f);
                    p[PropCw] = Flat("Drone prop cw", new Color(0.92f, 0.95f, 0.98f), 0.92f);
                    p[PropCcw] = Flat("Drone prop ccw", new Color(0.92f, 0.95f, 0.98f), 0.92f);
                    break;
                case "cine":
                    p[PropCw] = Flat("Drone prop cw", new Color(0.80f, 0.84f, 0.88f), 1f);
                    p[PropCcw] = Flat("Drone prop ccw", new Color(0.95f, 0.45f, 0.10f), 1f);
                    p[Plastic] = M("Drone duct", new Color(0.10f, 0.10f, 0.115f), 0.4f, 0f);
                    p[Trim] = M("Drone trim", new Color(0.50f, 0.53f, 0.57f), 0.45f, 0f);
                    p[Label] = M("Drone label", new Color(0.14f, 0.50f, 0.68f), 0.35f, 0f);
                    break;
                default:
                    p[Plastic] = M("Drone print", new Color(0.05f, 0.05f, 0.06f), 0.3f, 0f);
                    p[Trim] = M("Drone trim", new Color(0.55f, 0.57f, 0.60f), 0.4f, 0f);
                    p[Label] = M("Drone label", new Color(0.62f, 0.17f, 0.19f), 0.35f, 0f);
                    break;
            }
            cache[cls] = p;
            return p;
        }

        // The lit shader (sun shadow and the screen-space occlusion, radius 1.4 m) renders thin parts of a 3 to 6 cm drone coal black: clear
        // props and soft ducts are therefore flat tints of the always-present sprite shader, shaded by the vertex colours the mesh builder bakes
        // (MeshBuilder.BakeShade). Without that shader the lit material is the fallback.
        static Material Flat(string name, Color c, float alpha)
        {
            var sh = Shader.Find("Sprites/Default");
            c.a = alpha;
            if (sh == null) return M(name, c, 0.6f, 0f);
            return new Material(sh) { name = name, color = c };
        }

        static Material M(string name, Color c, float smooth, float metal)
        {
            var m = QuadVisual.Mat(c, smooth, metal);
            m.name = name;
            // Drawn after the opaque pass (still opaque, still writing depth): the ambient occlusion lies over everything
            // opaque with a 1.4 m radius, which turns thin parts of a 10 cm drone (duct rings, spokes, antenna) pitch black.
            m.renderQueue = DrawQueue;
            return m;
        }
    }
}
