using UnityEngine;

namespace FPVSim.Game
{
    /// <summary>Colours, sizes and GUIStyles of the settings menu. Built once (first OnGUI), never per frame.</summary>
    public sealed class MenuStyle
    {
        // palette
        public static readonly Color PanelBg = new Color(0.070f, 0.080f, 0.098f, 0.95f);
        public static readonly Color SideBg = new Color(0.045f, 0.052f, 0.066f, 0.95f);
        public static readonly Color Accent = new Color(0.22f, 0.74f, 0.96f, 1f);
        public static readonly Color Text = new Color(0.91f, 0.93f, 0.96f, 1f);
        public static readonly Color Dim = new Color(0.58f, 0.63f, 0.70f, 1f);

        // metrics (menu pixels, scaled as a whole by the menu)
        public const int Body = 15, Small = 13, Head = 26, Brand = 20;
        public const float RowH = 38f, LabelW = 230f, ValueW = 72f, Pad = 28f;

        public readonly GUIStyle Panel, Sidebar, Brand_, SideItem, SideItemOn, Title, Desc, GroupTitle, Card,
            RowLabel, Hint, HintInline, Warn, WarnInline, ActionLabel, ActionLabelWarn, ActionSub, CellSet, CellEmpty, CellLearn, SmallButton, SmallOn, Input, DotOn, DotOff, RecLabel, Value, Button, ButtonPrimary, SegOff, SegOn, SwitchOn, SwitchOff, Divider, SliderClear, Thumb, Footer,
            TrackOn, TrackOff, TrackBar, Fill, Chip, ChipValue, ChipLabel, Gimbal, LampOn, LampOff, KeyCap, BarLabel, BarValue;
        public readonly Texture2D KnobTex, DotTex, DimTex, WhiteTex, AccentTex;

        static MenuStyle instance;
        public static MenuStyle Get() => instance ??= new MenuStyle();

        MenuStyle()
        {
            var clear = Color.clear;
            Panel = Box(Round(PanelBg, 14, new Color(1, 1, 1, 0.08f)), 14);
            Sidebar = Box(Round(SideBg, 12, clear), 12);
            Card = Box(Round(new Color(1, 1, 1, 0.045f), 10, clear), 10);
            Card.padding = new RectOffset(16, 16, 4, 4);
            Card.margin = new RectOffset(0, 0, 0, 14);

            Brand_ = Label(Brand, FontStyle.Bold, Text);
            Title = Label(Head, FontStyle.Bold, Text);
            Desc = Label(Body, FontStyle.Normal, Dim); Desc.wordWrap = true;
            GroupTitle = Label(Small, FontStyle.Bold, Dim);
            GroupTitle.margin = new RectOffset(4, 0, 6, 6);
            RowLabel = Label(Body, FontStyle.Normal, Text); RowLabel.alignment = TextAnchor.MiddleLeft;
            Hint = Label(Small, FontStyle.Normal, Dim); Hint.wordWrap = true; Hint.padding = new RectOffset(0, 0, 0, 8);
            HintInline = Label(Small, FontStyle.Normal, Dim); HintInline.alignment = TextAnchor.MiddleLeft; HintInline.wordWrap = false;
            var orange = new Color(1f, 0.69f, 0.29f, 1f);
            Warn = Label(Small, FontStyle.Normal, orange); Warn.wordWrap = true; Warn.padding = new RectOffset(0, 0, 0, 8);
            WarnInline = Label(Small, FontStyle.Normal, orange); WarnInline.alignment = TextAnchor.MiddleLeft;
            ActionLabel = Label(14, FontStyle.Normal, Text); ActionLabel.alignment = TextAnchor.LowerLeft; ActionLabel.wordWrap = false; ActionLabel.clipping = TextClipping.Clip;
            ActionLabelWarn = new GUIStyle(ActionLabel); ActionLabelWarn.normal.textColor = orange;
            ActionSub = Label(12, FontStyle.Normal, Dim); ActionSub.alignment = TextAnchor.UpperLeft; ActionSub.clipping = TextClipping.Clip;
            RecLabel = Label(Body, FontStyle.Bold, new Color(1f, 0.32f, 0.32f, 1f)); RecLabel.alignment = TextAnchor.MiddleLeft;
            Value = Label(Body, FontStyle.Bold, Accent); Value.alignment = TextAnchor.MiddleRight;
            Footer = Label(11, FontStyle.Normal, Dim); Footer.wordWrap = true;

            SideItem = Btn(null, new Color(1, 1, 1, 0.06f), new Color(1, 1, 1, 0.10f), Dim, Text, Body, TextAnchor.MiddleLeft);
            SideItem.padding = new RectOffset(16, 8, 0, 0);
            SideItem.margin = new RectOffset(0, 0, 0, 3);
            SideItemOn = new GUIStyle(SideItem);
            var on = Round(new Color(Accent.r, Accent.g, Accent.b, 0.20f), 8, clear);
            SideItemOn.normal.background = SideItemOn.hover.background = SideItemOn.active.background = on;
            SideItemOn.normal.textColor = SideItemOn.hover.textColor = SideItemOn.active.textColor = Color.white;
            SideItemOn.fontStyle = FontStyle.Bold;

            Button = Btn(new Color(1, 1, 1, 0.09f), new Color(1, 1, 1, 0.16f), new Color(1, 1, 1, 0.22f), Text, Color.white, Body, TextAnchor.MiddleCenter);
            ButtonPrimary = Btn(Accent * new Color(1, 1, 1, 0.9f), Accent, Accent * 0.85f, new Color(0.02f, 0.08f, 0.12f), new Color(0.02f, 0.08f, 0.12f), Body, TextAnchor.MiddleCenter);
            ButtonPrimary.fontStyle = FontStyle.Bold;
            SmallButton = new GUIStyle(Button) { fontSize = Small }; SmallButton.padding = new RectOffset(8, 8, 0, 0);
            CellSet = new GUIStyle(SmallButton) { alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip };
            CellEmpty = new GUIStyle(CellSet); CellEmpty.normal.textColor = Dim; CellEmpty.fontStyle = FontStyle.Italic;
            CellLearn = Btn(new Color(Accent.r, Accent.g, Accent.b, 0.28f), new Color(Accent.r, Accent.g, Accent.b, 0.36f), new Color(Accent.r, Accent.g, Accent.b, 0.45f), Color.white, Color.white, Small, TextAnchor.MiddleLeft);
            CellLearn.padding = new RectOffset(8, 8, 0, 0); CellLearn.clipping = TextClipping.Clip;
            SegOff = new GUIStyle(Button); SegOff.margin = new RectOffset(0, 4, 0, 0);
            SmallOn = Btn(new Color(Accent.r, Accent.g, Accent.b, 0.28f), new Color(Accent.r, Accent.g, Accent.b, 0.36f), new Color(Accent.r, Accent.g, Accent.b, 0.45f), Color.white, Color.white, Small, TextAnchor.MiddleCenter); SmallOn.padding = new RectOffset(4, 4, 0, 0);
            SegOn = Btn(new Color(Accent.r, Accent.g, Accent.b, 0.28f), new Color(Accent.r, Accent.g, Accent.b, 0.36f), new Color(Accent.r, Accent.g, Accent.b, 0.45f), Color.white, Color.white, Body, TextAnchor.MiddleCenter);
            SegOn.fontStyle = FontStyle.Bold; SegOn.margin = new RectOffset(0, 4, 0, 0);
            SwitchOn = Btn(Accent * new Color(1, 1, 1, 0.9f), Accent, Accent * 0.85f, new Color(0.02f, 0.08f, 0.12f), new Color(0.02f, 0.08f, 0.12f), Body, TextAnchor.MiddleCenter);
            SwitchOn.fontStyle = FontStyle.Bold;
            SwitchOff = Btn(new Color(1, 1, 1, 0.09f), new Color(1, 1, 1, 0.16f), new Color(1, 1, 1, 0.22f), Dim, Text, Body, TextAnchor.MiddleCenter);
            SwitchOff.fontStyle = FontStyle.Bold;

            Divider = new GUIStyle { fixedHeight = 1, margin = new RectOffset(0, 0, 0, 0) };
            Divider.normal.background = Solid(new Color(1, 1, 1, 0.07f));

            SliderClear = new GUIStyle { fixedHeight = 18, margin = new RectOffset(4, 4, 0, 0) };   // groove and fill are drawn by the menu
            Thumb = new GUIStyle { fixedWidth = 18, fixedHeight = 18 };
            Thumb.normal.background = Round(Accent, 9, clear, 18);
            Thumb.hover.background = Thumb.active.background = Round(Color.white, 9, clear, 18);

            // modern controls: pill switch, filled groove, chips, gimbal monitor, key caps
            KnobTex = Round(Color.white, 11, clear, 22);
            DotTex = Round(Accent, 9, clear, 18);
            DimTex = Solid(new Color(0, 0, 0, 0.52f));
            WhiteTex = Solid(Color.white);
            AccentTex = Solid(Accent);
            TrackOn = Box(Round(Accent, 14, clear), 14);
            TrackOff = Box(Round(new Color(1, 1, 1, 0.16f), 14, clear), 14);
            TrackBar = Box(Round(new Color(1, 1, 1, 0.13f), 3, clear), 3);
            Fill = Box(Round(Accent, 3, clear), 3);
            Chip = Box(Round(new Color(1, 1, 1, 0.06f), 9, clear), 9);
            Chip.padding = new RectOffset(14, 14, 9, 9);
            ChipValue = Label(20, FontStyle.Bold, Text);
            ChipLabel = Label(Small, FontStyle.Normal, Dim);
            Gimbal = Box(Round(new Color(0, 0, 0, 0.30f), 12, new Color(1, 1, 1, 0.10f)), 12);
            LampOff = Label(Small, FontStyle.Bold, Dim);
            LampOff.alignment = TextAnchor.MiddleCenter; LampOff.border = new RectOffset(10, 10, 10, 10);
            LampOff.normal.background = Round(new Color(1, 1, 1, 0.07f), 10, clear);
            LampOff.padding = new RectOffset(12, 12, 2, 2); LampOff.margin = new RectOffset(0, 6, 0, 0);
            LampOn = new GUIStyle(LampOff);
            LampOn.normal.background = Round(new Color(Accent.r, Accent.g, Accent.b, 0.28f), 10, clear);
            LampOn.normal.textColor = Color.white;
            KeyCap = Label(Small, FontStyle.Bold, Text);
            KeyCap.alignment = TextAnchor.MiddleCenter; KeyCap.border = new RectOffset(6, 6, 6, 6);
            KeyCap.normal.background = Round(new Color(1, 1, 1, 0.10f), 6, new Color(1, 1, 1, 0.12f));
            KeyCap.padding = new RectOffset(9, 9, 2, 2); KeyCap.margin = new RectOffset(0, 8, 0, 0);
            DotOn = Box(Round(Accent, 9, clear, 18), 9); DotOff = Box(Round(new Color(1, 1, 1, 0.12f), 9, clear, 18), 9);
            Input = new GUIStyle(GUI.skin.textField) { fontSize = Body, alignment = TextAnchor.MiddleLeft, border = new RectOffset(8, 8, 8, 8) };
            var inBg = Round(new Color(0, 0, 0, 0.35f), 8, new Color(1, 1, 1, 0.14f)); var inFocus = Round(new Color(0, 0, 0, 0.45f), 8, Accent);
            Input.normal.background = inBg; Input.hover.background = inBg; Input.focused.background = inFocus; Input.active.background = inFocus;
            Input.normal.textColor = Input.focused.textColor = Input.hover.textColor = Input.active.textColor = Text;
            Input.padding = new RectOffset(10, 10, 0, 0); Input.margin = new RectOffset(0, 0, 0, 0);
            BarLabel = Label(Small, FontStyle.Normal, Dim); BarLabel.alignment = TextAnchor.MiddleLeft;
            BarValue = Label(Small, FontStyle.Bold, Accent); BarValue.alignment = TextAnchor.MiddleRight;
        }

        /// <summary>Rounded 9-slice texture and plain colour texture for pages with their own drawing (the map).</summary>
        public static Texture2D MakeRound(Color fill, int radius, Color outline, int size = 0) => Round(fill, radius, outline, size);
        public static Texture2D MakeSolid(Color c) => Solid(c);

        // building blocks

        GUIStyle Box(Texture2D bg, int r)
        {
            var s = new GUIStyle { border = new RectOffset(r, r, r, r) };
            s.normal.background = bg;
            return s;
        }

        GUIStyle Label(int size, FontStyle fs, Color c)
        {
            var s = new GUIStyle(GUI.skin.label) { fontSize = size, fontStyle = fs, alignment = TextAnchor.UpperLeft };
            s.normal.textColor = c;
            s.margin = new RectOffset(0, 0, 0, 0);
            return s;
        }

        GUIStyle Btn(Color? bg, Color hover, Color active, Color text, Color textHover, int size, TextAnchor al)
        {
            var s = new GUIStyle(GUI.skin.button) { fontSize = size, alignment = al, border = new RectOffset(8, 8, 8, 8) };
            s.padding = new RectOffset(14, 14, 0, 0);
            s.margin = new RectOffset(0, 0, 0, 0);
            Texture2D n = bg.HasValue ? Round(bg.Value, 8, Color.clear) : null;
            s.normal.background = n; s.focused.background = n;
            s.hover.background = Round(hover, 8, Color.clear);
            s.active.background = Round(active, 8, Color.clear);
            s.normal.textColor = s.focused.textColor = text;
            s.hover.textColor = s.active.textColor = textHover;
            if (n == null) s.fixedHeight = 0;
            return s;
        }

        static Texture2D Solid(Color c)
        {
            var t = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            t.SetPixel(0, 0, c); t.Apply();
            return t;
        }

        /// <summary>Rounded square, antialiased, with an optional 1 px outline. 9-slice with border = radius.</summary>
        static Texture2D Round(Color fill, int radius, Color outline, int size = 0)
        {
            if (size == 0) size = radius * 2 + 4;
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false)
            { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float qx = Mathf.Abs(x + 0.5f - half) - (half - radius);
                    float qy = Mathf.Abs(y + 0.5f - half) - (half - radius);
                    float d = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f)) + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                    float a = Mathf.Clamp01(0.5f - d);                 // 1 inside, 0 outside, soft edge
                    float edge = Mathf.Clamp01(1.5f + d);              // 1 within the outer pixel ring
                    var c = outline.a > 0f ? Color.Lerp(fill, outline, edge) : fill;
                    t.SetPixel(x, y, new Color(c.r, c.g, c.b, c.a * a));
                }
            t.Apply();
            return t;
        }
    }
}
