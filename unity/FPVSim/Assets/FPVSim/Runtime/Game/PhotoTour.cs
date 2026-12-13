using System.Collections;
using System.Collections.Generic;
using System.IO;
using FPVSim.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace FPVSim.Game
{
    /// <summary>
    /// Photo mode for checking the look in the real app: loads Koblenz, hides quad and OSD, puts the camera at fixed
    /// viewpoints and saves a picture of each, then quits.  App arguments (with -quality n):
    ///   -photos &lt;folder&gt;       a picture of the window of every view, and the workshop's pages
    ///   -photos4k &lt;folder&gt;     every view rendered at 3840 x 2160, whatever the window's size (a folder of its own)
    ///   -photoviews a,b,c       only these views (names as in Views)
    ///   -photolive              the graphics preset exactly as in the live game (without it Hoch draws with 4x MSAA
    ///                           and four shadow cascades, as before)
    ///   -photomotion v          after each picture the camera flies v m/s along its view (60 frames per second of
    ///                           game time) and saves the frames &lt;view&gt;_m1, _m2 ... around the view's place: edges
    ///                           and temporal smoothing in motion. -photoyaw w turns it w degrees per second as well,
    ///                           -photomotionframes n saves n frames (default 3)
    /// Both folders can be given in one run. With -photowiese the views are the meadow's: the grass, the three drones
    /// standing still (drohne_*, one with a broken prop and a folded arm) and the open menu (menu_offen, section
    /// Schaden; only the window picture shows it, the 4K one is the scene alone).
    /// </summary>
    public class PhotoTour : MonoBehaviour
    {
        public const int Width4K = 3840, Height4K = 2160;
        public static bool Requested => Dir != null || Dir4K != null;
        static string Dir => Arg("-photos");
        static string Dir4K => Arg("-photos4k");
        /// <summary>-photowiese: the tour stays on the test meadow and takes that map's views.</summary>
        public static bool Meadow => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-photowiese") >= 0;
        /// <summary>-photolive: the pictures use the preset as the game draws it live (Quality.cs).</summary>
        public static bool Live => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-photolive") >= 0;

        static float ArgFloat(string name, float fallback)
        {
            return float.TryParse(Arg(name), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : fallback;
        }

        static string Arg(string name)
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
            return null;
        }

        /// <summary>The views to take: all, or those named in a comma separated list (unknown names are reported).</summary>
        public static string[] Select(string[] all, string list, out string unknown)
        {
            unknown = "";
            if (string.IsNullOrWhiteSpace(list)) return all;
            var take = new System.Collections.Generic.List<string>();
            foreach (string raw in list.Split(','))
            {
                string name = raw.Trim();
                if (name.Length == 0) continue;
                if (System.Array.IndexOf(all, name) < 0) unknown += (unknown.Length > 0 ? ", " : "") + name;
                else if (!take.Contains(name)) take.Add(name);
            }
            return take.ToArray();
        }

        struct View
        {
            public string name; public Vector3 pos, look; public float hfov; public bool agl;
            // drone views (meadow only): preset id; pos.x/z is where it stands, yaw its heading, dist the camera's distance
            // along dir (from the front, a little above), lift the height of the aim point above the frame
            public string drone; public float yaw, dist, lift; public Vector3 dir; public bool damaged, pink;
            public bool plain, nopack;   // drone lifted off the grass in front of a plain white backdrop (reference comparison pictures)
            public bool fpv;             // drone views: from the drone's own FPV camera (lens position and camera angle of its preset)
            public Vector3 aim;          // drone views: aim point in the drone's own axes (x right, z forward), else its centre
            public string menu;   // null = no menu; else the menu is open on the section with this name
            // map page (menu = "Karte"): zoom 0 = keep the view of the selected entry, cats null = all, mapNoNames hides the names, whole = the whole map
            public float mapZoom, mapX, mapZ; public string mapSel, mapCats; public bool mapAerial, mapNoNames, mapWhole;
            public string mapDrone;   // map entry id: the (invisible) drone stands there, so the page shows the player's arrow
            public string dort;   // map entry id: the drone is put there as "Dorthin starten" does, the camera looks from the drone's place (dortHigh: from behind and above)
            public bool dortHigh;
            public bool follow, followFront;   // the view is put by the moving car nearest to pos: behind and above it (followFront: ahead of it, looking back at its headlights)
            // cable car: the cabin nearest to pos (x, z) on the loop is brought there and held; the camera stands at gCam and
            // looks at gAim, both in the cabin's own axes (origin at the carriage, x right, y up, z along its way)
            public bool gondel; public Vector3 gCam, gAim;
            public string toast, marker; public Vector3 markerAt; public bool badge, demo; public float scroll; public string select;   // a message, a start point marker, the REC badge, demo bindings in the radio
            public bool hit;      // y (and the aim's y) above the first surface hit straight down (paving, quay, steps), not the terrain; near plane 1 cm
            public View(string n, Vector3 p, Vector3 l, float f, bool aboveGround) : this() { name = n; pos = p; look = l; hfov = f; agl = aboveGround; }
        }

        // the Koblenz views: those listed below and two per playground (PlaygroundStarts.cs, generated by playgrounds.py):
        // sp_<id>_whoop from its start point at whoop height into the playground, sp_<id>_hoch an oblique overview
        static View[] koblenzViews;
        static View[] Views => koblenzViews ??= WithPlaygrounds(BaseViews);

        static View[] WithPlaygrounds(View[] baseViews)
        {
            var l = new List<View>(baseViews);
            foreach (var s in PlaygroundStarts.All)
            {
                l.Add(new View("sp_" + s.id + "_whoop", new Vector3(s.whoop[0], s.whoop[2], s.whoop[1]), new Vector3(s.whoop[3], s.whoop[5], s.whoop[4]), s.whoop[6], true));
                l.Add(new View("sp_" + s.id + "_hoch", new Vector3(s.hoch[0], s.hoch[2], s.hoch[1]), new Vector3(s.hoch[3], s.hoch[5], s.hoch[4]), s.hoch[6], true));
            }
            foreach (var v in MapViews()) l.Add(v);
            return l.ToArray();
        }

        /// <summary>The map page's views (karte_*) and, for every entry of the map, the two checks karte_dort_&lt;id&gt;_fpv / _hoch from where "Dorthin starten" puts the drone.</summary>
        static IEnumerable<View> MapViews()
        {
            var at = new Vector3(0f, 1.6f, -8f); var to = new Vector3(0f, 2f, 30f);
            yield return new View("karte_ganz", at, to, 100, false) { menu = "Karte", mapWhole = true, mapDrone = "P2" };
            yield return new View("karte_altstadt", at, to, 100, false) { menu = "Karte", mapZoom = 5f, mapX = -650f, mapZ = -420f, mapDrone = "flug_gasse" };
            yield return new View("karte_spielplaetze", at, to, 100, false) { menu = "Karte", mapWhole = true, mapCats = "spiel" };
            yield return new View("karte_eck_eintrag", at, to, 100, false) { menu = "Karte", mapSel = "deutsches_eck", mapDrone = "P2" };
            yield return new View("karte_spielplatz_eintrag", at, to, 100, false) { menu = "Karte", mapSel = "P2", mapCats = "spiel,start" };
            yield return new View("karte_festung_eintrag", at, to, 100, false) { menu = "Karte", mapSel = "festung" };
            yield return new View("karte_seilbahn_eintrag", at, to, 100, false) { menu = "Karte", mapSel = "seilbahn_seil" };
            yield return new View("karte_brucke_eintrag", at, to, 100, false) { menu = "Karte", mapSel = "europabruecke" };
            yield return new View("karte_luftbild", at, to, 100, false) { menu = "Karte", mapWhole = true, mapAerial = true };
            yield return new View("karte_luftbild_altstadt", at, to, 100, false) { menu = "Karte", mapZoom = 5f, mapX = -650f, mapZ = -420f, mapAerial = true };
            yield return new View("karte_ohne_namen", at, to, 100, false) { menu = "Karte", mapZoom = 3f, mapX = -300f, mapZ = -250f, mapNoNames = true };
            yield return new View("karte_nahaufnahme", at, to, 100, false) { menu = "Karte", mapZoom = 12f, mapX = -55f, mapZ = -56.6f };
            TextAsset ta = Resources.Load<TextAsset>("karte_daten");
            if (ta == null) yield break;
            var data = MapData.FromJson(ta.text);
            foreach (var e in data.entries)
            {
                yield return new View("karte_dort_" + e.id + "_fpv", at, to, 100, false) { dort = e.id };
                yield return new View("karte_dort_" + e.id + "_hoch", at, to, 100, false) { dort = e.id, dortHigh = true };
            }
        }

        // x/z in Unity metres (origin near the Deutsches Eck); y is above the terrain when agl (roofs and trees ignored)
        static readonly View[] BaseViews =
        {
            new View("eck_fpv",        new Vector3(-10, 1.5f, 22),   new Vector3(-60, 8, -45),    110, true),
            new View("rheinufer_fpv",  new Vector3(-36.5f, 2.5f, -156), new Vector3(-95, 3, -420),   110, true),
            new View("eck_hoch",       new Vector3(120, 70, 120),    new Vector3(-80, 0, -80),    95,  false),
            new View("festung",        new Vector3(-120, 45, 40),    new Vector3(450, 60, -150),  100, false),
            new View("felsen_nah",     new Vector3(120, 20, -120),   new Vector3(380, 70, -170),  100, false),
            new View("altstadt",       new Vector3(-250, 35, -300),  new Vector3(-450, 10, -420), 110, false),
            new View("gasse_fpv",      new Vector3(-630, 2.2f, -397), new Vector3(-600, 2.5f, -340), 100, true),   // Kornpfortstraße
            new View("baeume_nah",     new Vector3(-30, 6f, -230),   new Vector3(-60, 2, -150),   100, true),
            new View("baum_gegenlicht", new Vector3(-55, 2.2f, -175), new Vector3(-36, 39, -202),  100, true),   // up through a crown, into the sun
            new View("baum_krone",     new Vector3(-22, 9f, -204),   new Vector3(-39, 11, -204),  70,  true),   // crowns from outside the grove
            new View("denkmal_nah",    new Vector3(-44, 33, -31),    new Vector3(-55.5f, 30, -56), 90, false),
            new View("denkmal_front",  new Vector3(-20, 6.5f, -5),   new Vector3(-55.5f, 17, -56), 75, false),   // as photo deutsches_eck_02
            new View("denkmal_mauer",  new Vector3(-82, 17, -47),    new Vector3(-48, 13, -92),   100, false),
            // the equestrian statue (group centre about (-55, 32.6, -56.6); the horse looks to yaw 35 deg, i.e. towards +x +z): the group from
            // the front, the horse's right (as photo deutsches_eck_03) and left, behind; head, genius and rider close up; night
            new View("dk_front",       new Vector3(-38.9f, 33f, -33.7f),  new Vector3(-55.2f, 32.2f, -56.6f), 40, false),
            new View("dk_seite",       new Vector3(-30.4f, 34f, -73.9f),  new Vector3(-55.6f, 32.6f, -56.4f), 40, false),
            new View("dk_seite_links", new Vector3(-79.6f, 34f, -39.4f),  new Vector3(-55.6f, 32.6f, -56.4f), 40, false),
            new View("dk_hinten",      new Vector3(-72.2f, 34f, -81.2f),  new Vector3(-55.2f, 32.6f, -56.6f), 40, false),
            new View("dk_kopf",        new Vector3(-37.6f, 36.2f, -47.3f), new Vector3(-51.9f, 35.5f, -52f), 30, false),
            new View("dk_genius",      new Vector3(-59.4f, 32f, -35.4f),  new Vector3(-56.3f, 31f, -53f),    40, false),
            new View("dk_reiter_nah",  new Vector3(-50f, 36.5f, -59.9f),  new Vector3(-54.9f, 36.2f, -56.5f), 60, false),   // 6 m from the rider
            new View("dk_kopf_nah",    new Vector3(-46.2f, 37f, -50.1f),  new Vector3(-51.9f, 35.6f, -52f),  60, false),    // 6 m from the horse's head
            new View("dk_genius_nah",  new Vector3(-57.3f, 31.5f, -47.1f), new Vector3(-56.3f, 31.2f, -53f), 60, false),    // 6 m from the genius
            new View("dk_sockel",      new Vector3(-36f, 5f, -28.2f),     new Vector3(-55.5f, 11f, -56f),     60, false),    // the pedestal's front: courses, eagle relief
            new View("dk_halle",       new Vector3(-39.4f, 16f, -33.1f),  new Vector3(-50.9f, 19.5f, -49.5f), 50, false),    // the pillared hall and its shields
            new View("dk_treppe",      new Vector3(-29.7f, 8f, -19.1f),   new Vector3(-42.9f, 5f, -38f),      70, false),    // the stairs up to the bastion
            new View("dk_kopf_3m",     new Vector3(-49f, 36.4f, -51f),    new Vector3(-51.9f, 35.8f, -52f),   60, false),    // 3 m from the horse's head
            new View("dk_genius_3m",   new Vector3(-56.8f, 34.3f, -49.9f), new Vector3(-56.3f, 34f, -52.8f),  60, false),    // 3 m from the genius's face
            new View("dk_reiter_3m",   new Vector3(-51.9f, 37.8f, -56.3f), new Vector3(-54.8f, 37.4f, -56.4f), 60, false),   // 3 m from the emperor's face
            new View("dk_nacht",       new Vector3(-21.8f, 30f, -45.7f),  new Vector3(-55.2f, 33f, -56.4f),  45, false),    // with -night
            // Deutsches Eck, round 3 (docs/agenten/ECK.md): the same place from 5 cm to 150 m above the paving (y above the surface hit below),
            // then the edges, the round bastions, the flags, the lower quays, the inscriptions and the relief
            new View("eck_h005",       new Vector3(6f, 0.05f, 28f),   new Vector3(-40f, 0.6f, -30f),  90, false) { hit = true },
            new View("eck_h030",       new Vector3(6f, 0.3f, 28f),    new Vector3(-40f, 1.5f, -30f),  90, false) { hit = true },
            new View("eck_h1",         new Vector3(6f, 1f, 28f),      new Vector3(-45f, 4f, -40f),    90, false) { hit = true },
            new View("eck_h5",         new Vector3(8f, 5f, 30f),      new Vector3(-45f, 6f, -45f),    85, false) { hit = true },
            new View("eck_h20",        new Vector3(25f, 20f, 58f),    new Vector3(-30f, 0f, -35f),    80, false) { hit = true },
            new View("eck_h50",        new Vector3(55f, 50f, 85f),    new Vector3(-30f, 0f, -35f),    75, false) { hit = true },
            new View("eck_h100",       new Vector3(95f, 100f, 125f),  new Vector3(-30f, 0f, -35f),    70, false) { hit = true },
            new View("eck_h150",       new Vector3(125f, 150f, 160f), new Vector3(-30f, 0f, -35f),    65, false) { hit = true },
            new View("eck_kante_5cm",  new Vector3(12.6f, 0.05f, 14f), new Vector3(17.5f, 0.4f, 36f), 90, false) { hit = true },   // along the Rhine edge, whoop on the paving
            new View("eck_gelaender",  new Vector3(-12f, 0.9f, 29.5f), new Vector3(2f, 1.0f, 40.5f),  75, false) { hit = true },   // posts and railing on the Moselle edge
            new View("eck_spitze_nah", new Vector3(6f, 1.6f, 36f),    new Vector3(16f, 0.5f, 46f),    85, false) { hit = true },   // the round tip
            new View("eck_rondell",    new Vector3(-6f, 1.6f, -12f),  new Vector3(-0.6f, 2.5f, -23.6f), 70, false) { hit = true },  // a round bastion on the Rhine side
            new View("eck_fahnen",     new Vector3(-2f, 1.7f, 20f),   new Vector3(-30f, 8f, 18f),     80, false) { hit = true },   // the flags along the Moselle
            new View("eck_vom_wasser", new Vector3(-30f, 2.5f, 46f),  new Vector3(-28f, 3.5f, 16f),   85, false),                  // the Moselle quay from the water
            new View("eck_mosel_unten", new Vector3(-62f, 1.6f, 9f),  new Vector3(-45f, 3.0f, 9f),    80, false) { hit = true },   // the lower Moselle quay and its round bastion
            new View("eck_rhein_unten", new Vector3(26f, 2.6f, -45f), new Vector3(6f, 3.5f, -30f),    85, false),                  // the lower Rhine quay from the water
            new View("dk_inschrift",   new Vector3(-48.6f, 21.8f, -46.2f), new Vector3(-50.9f, 21.8f, -49.45f), 70, false),         // the hall's inscription from 4 m
            new View("dk_wilhelm",     new Vector3(-43.4f, 12.2f, -39.3f), new Vector3(-47.7f, 11.6f, -44.9f), 75, false),          // WILHELM DER GROSSE from 7 m
            new View("dk_relief_nah",  new Vector3(-45.2f, 9.6f, -41.6f), new Vector3(-47.9f, 9.8f, -45.4f), 70, false),            // the eagle and the serpents from 4.5 m
            // low flights through the Altstadt: lanes, squares, crossings, car parks, landmarks
            new View("gasse_firmung",  new Vector3(-468.5f, 2.5f, -453.9f), new Vector3(-585, 3, -424),  100, true),
            new View("gasse_gemuese",  new Vector3(-752, 2.5f, -352), new Vector3(-735, 3, -292),  100, true),
            new View("platz_plan",     new Vector3(-845, 3f, -452),   new Vector3(-765, 4, -482),  100, true),
            new View("platz_muenz",    new Vector3(-908, 3f, -354),   new Vector3(-835, 4, -316),  100, true),
            new View("strasse_kastor", new Vector3(-250, 2.5f, -246), new Vector3(-330, 2, -236),  100, true),
            new View("kreuzung_ampel", new Vector3(-700, 3.5f, -612), new Vector3(-775, 0.5f, -595), 100, true),
            new View("strasse_ring",   new Vector3(-570, 4f, -1158),  new Vector3(-440, 1, -1158), 100, true),
            new View("zebra_rhein",    new Vector3(-283.7f, 1.7f, -536.9f), new Vector3(-280.6f, 0.2f, -525.3f), 100, true),   // the zebra crossing in the Karmeliterstraße
            new View("gasse_mehl",     new Vector3(-738, 2.2f, -383), new Vector3(-705, 2.2f, -310), 100, true),
            new View("loehrstrasse",   new Vector3(-1000, 2.5f, -712), new Vector3(-930, 2, -570), 100, true),
            new View("balduin_deck",   new Vector3(-952, 16.5f, 120), new Vector3(-935, 15, -150), 100, false),
            new View("balduin_seite",  new Vector3(-1005, 5f, -120),  new Vector3(-945, 7, -40),   100, false),
            new View("pfaffendorf_unten", new Vector3(-260, 6f, -1230), new Vector3(-60, 14, -1330), 100, false),
            new View("kreuzung_clemens", new Vector3(-458, 3.5f, -684), new Vector3(-560, 3, -655), 100, true),
            new View("parkplatz_theater", new Vector3(-460.6f, 3.5f, -828), new Vector3(-458, 0, -858), 100, true),
            new View("autos_nah",      new Vector3(-449f, 1.6f, -849f), new Vector3(-457, 0.7f, -858.5f), 60, true),   // parked cars up close
            new View("daecher_nah",    new Vector3(-625f, 18.5f, -400f), new Vector3(-655, 13f, -360f), 80, true),     // low over the old town's roofs
            new View("daecher_flug",   new Vector3(-600f, 24f, -380f),   new Vector3(-745, 22f, -415f), 90, true),     // across the roofs to the Liebfrauenkirche
            new View("dach_ziegel",    new Vector3(-128f, 36f, -224f),   new Vector3(-104, 23f, -200f), 80, false),    // one of the few clay tile roofs
            new View("dach_schiefer",  new Vector3(-640f, 21.5f, -385f), new Vector3(-652, 16f, -368f), 70, true),     // slates from three metres
            // the ground from a whoop's height
            new View("boden_asphalt",  new Vector3(-560f, 0.45f, -1157f), new Vector3(-535, 0f, -1153f), 85, true),
            new View("boden_bordstein", new Vector3(-566f, 0.7f, -1155f), new Vector3(-556, 0.1f, -1149f), 80, true),
            new View("boden_rasen",    new Vector3(-562f, 0.6f, -1142f),  new Vector3(-545, 0f, -1128f), 85, true),
            new View("boden_gasse",    new Vector3(-628f, 0.45f, -393f),  new Vector3(-620, 0f, -378f), 85, true),
            new View("boden_platz",    new Vector3(-832f, 0.6f, -457f),   new Vector3(-815, 0f, -464f), 85, true),
            new View("boden_kante",    new Vector3(-243f, 0.5f, -521f),   new Vector3(-262, 0.1f, -516f), 85, true),   // a kerb in the old town
            new View("dach_flach",     new Vector3(-203f, 37f, -522f),    new Vector3(-167f, 26f, -498f), 80, false),   // flat roofs of post-war blocks: parapet, stair head, fans
            new View("boden_oben",     new Vector3(-700f, 40f, -612f),    new Vector3(-730, 0f, -600f), 80, true),     // streets from 40 m: is a repeat visible?
            new View("laden_nah",      new Vector3(-622f, 2.0f, -382f), new Vector3(-611, 3.0f, -388f), 80, true),    // a shop front in the Kornpfortstraße
            new View("parkplatz_ufer", new Vector3(-260, 8f, -140),   new Vector3(-300, 0, -175),  100, true),
            new View("kastor",         new Vector3(-215, 12f, -175),  new Vector3(-152, 18, -263), 100, true),
            new View("liebfrauen",     new Vector3(-700, 15f, -480),  new Vector3(-745, 25, -415), 100, true),
            new View("florin",         new Vector3(-591.6f, 2.5f, -311.6f), new Vector3(-650, 16, -282), 100, true),
            new View("schloss",        new Vector3(-480, 5f, -980),   new Vector3(-340, 12, -1030), 100, true),
            new View("alte_burg",      new Vector3(-830, 10f, -195),  new Vector3(-873, 8, -236),  100, true),
            // houses up close (Agent haeuser): 3 to 10 m from a facade at whoop height, at the squares of the old town and the Rhine
            new View("hs_florinsmarkt", new Vector3(-657.1f, 6.9f, -235.2f), new Vector3(-660.4f, 9.9f, -227.8f), 80, false),   // Schöffenhaus, Florinsmarkt
            new View("hs_schoeffen_3m", new Vector3(-659.2f, 7.4f, -231.1f), new Vector3(-660.4f, 10.4f, -227.8f), 80, false),   // the same from 3 m
            new View("hs_dreikoenig", new Vector3(-588.1f, 8.9f, -317.7f), new Vector3(-597.2f, 11.7f, -320.2f), 80, false),     // Dreikönigenhaus, Kornpfortstraße
            new View("hs_kraemer", new Vector3(-617.8f, 8.0f, -296.7f), new Vector3(-610.5f, 11.0f, -293.4f), 80, false),        // Krämerzunfthaus
            new View("hs_zum_kaufhaus", new Vector3(-607.3f, 6.7f, -224.8f), new Vector3(-600.7f, 10.7f, -226.2f), 80, false),   // Zum Alten Kaufhaus
            new View("hs_muenzplatz", new Vector3(-835.4f, 15.3f, -333.5f), new Vector3(-829.3f, 17.8f, -340.7f), 80, false),    // Alte Münze, Münzplatz
            new View("hs_jesuitenplatz", new Vector3(-555.7f, 13.1f, -530.8f), new Vector3(-557.9f, 15.9f, -520.2f), 80, false), // Rathaus, Jesuitenplatz
            new View("hs_drouven", new Vector3(-758.5f, 12.8f, -448.8f), new Vector3(-765.9f, 15.8f, -452.0f), 80, false),       // Drouvensches Haus, An der Liebfrauenkirche
            new View("hs_stadtkommandantur", new Vector3(-808.1f, 14.1f, -443.3f), new Vector3(-801.4f, 17.1f, -436.7f), 80, false), // Am Plan
            new View("hs_rheinufer", new Vector3(-171.7f, 7.4f, -598.5f), new Vector3(-160.4f, 10.9f, -592.6f), 80, false),      // Koblenzer Hof, Rheinufer
            // the priority squares from 0.3, 1, 5 and 20 m above the pavement, a little from the side (depth reads best obliquely)
            new View("hz_goerres_03", new Vector3(-441.2f, 0.3f, -530.1f), new Vector3(-446.1f, 2.2f, -525.5f), 80, true),
            new View("hz_goerres_1", new Vector3(-440.4f, 1f, -530.9f), new Vector3(-446.1f, 3.0f, -525.5f), 80, true),
            new View("hz_goerres_5", new Vector3(-437.7f, 5f, -532.2f), new Vector3(-446.1f, 5.0f, -525.5f), 80, true),
            new View("hz_goerres_20", new Vector3(-422.9f, 20f, -538.8f), new Vector3(-446.1f, 7.0f, -525.5f), 80, true),
            new View("hz_jesuiten_03", new Vector3(-560.6f, 0.3f, -463.9f), new Vector3(-565.6f, 2.2f, -468.3f), 80, true),
            new View("hz_jesuiten_1", new Vector3(-559.7f, 1f, -463.1f), new Vector3(-565.6f, 3.0f, -468.3f), 80, true),
            new View("hz_jesuiten_5", new Vector3(-558.1f, 5f, -460.6f), new Vector3(-565.6f, 5.0f, -468.3f), 80, true),
            new View("hz_jesuiten_20", new Vector3(-550.2f, 20f, -446.5f), new Vector3(-565.6f, 7.0f, -468.3f), 80, true),
            new View("hz_jesuiten_barock_1", new Vector3(-562.5f, 1.2f, -446.5f), new Vector3(-556.8f, 3.0f, -451.5f), 80, true),
            new View("hz_zentral_1", new Vector3(-700.8f, 1.2f, -668.1f), new Vector3(-697.2f, 3.5f, -680.2f), 80, true),
            new View("hz_zentral_5", new Vector3(-703.0f, 5f, -664.8f), new Vector3(-697.2f, 6.0f, -680.2f), 80, true),
            new View("hz_loehr_1", new Vector3(-902.7f, 1.2f, -499.9f), new Vector3(-908.9f, 3.5f, -505.8f), 80, true),
            new View("hz_loehr_5", new Vector3(-901.4f, 5f, -497.2f), new Vector3(-908.9f, 6.0f, -505.8f), 80, true),
            // the quay walls from just above the water (the rivers' surface lies at about 2.4 m)
            new View("kaimauer_eck",   new Vector3(12, 4.2f, 8),      new Vector3(-8, 3.2f, -2),    80, false),
            new View("kaimauer_mosel", new Vector3(-835, 4.5f, -195), new Vector3(-860, 3.5f, -228), 80, false),
            new View("kaimauer_rhein", new Vector3(-5, 4.5f, -170),   new Vector3(-45, 3.5f, -150), 80, false),
            new View("eck_spitze",     new Vector3(60, 35f, 40),      new Vector3(-20, 3, -20),     80, false),   // the tip from 30 m
            new View("deutschherren",  new Vector3(-60, 8f, -245),    new Vector3(-107, 6, -209),  100, true),
            // the Rheinseilbahn: valley station by St. Kastor, the span over the Rhine, the towers below the fortress
            new View("seilbahn_tal",   new Vector3(-96.2f, 21.7f, -342.3f), new Vector3(-92, 11, -290), 100, false),
            new View("seilbahn_tal_boden", new Vector3(-71.8f, 7.2f, -289.1f), new Vector3(-95.7f, 10.6f, -295f), 66, false),   // as photo seilbahn_04: the open end, from the line's side
            new View("seilbahn_stuetze", new Vector3(-82, 9, -244),   new Vector3(-58.5f, 17, -266), 85, false),
            new View("seilbahn_rhein", new Vector3(380, 45, -154),    new Vector3(250, 60, -10),   100, false),
            new View("seilbahn_berg",  new Vector3(595, 150, 215),    new Vector3(640, 124, 278),  100, false),
            new View("seilbahn_berg_platz", new Vector3(691f, 1.7f, 301f), new Vector3(660f, 8.5f, 291.5f), 66, true),   // as photo seilbahn_04: the roof's face, from the plateau
            // the cabins from close by (docs/seilbahn/SEILBAHN.md): pos is where the cabin is brought, camera and aim in its axes
            new View("gondel_nah",      new Vector3(250f, 0f, -30f), Vector3.zero, 60, false) { gondel = true, gCam = new Vector3(7.5f, -5.6f, 4.5f), gAim = new Vector3(0f, -3.6f, 0f) },
            new View("gondel_unten",    new Vector3(250f, 0f, -30f), Vector3.zero, 55, false) { gondel = true, gCam = new Vector3(3.5f, -10.5f, 5.5f), gAim = new Vector3(0f, -3.4f, 0f) },
            new View("gondel_laufwerk", new Vector3(250f, 0f, -30f), Vector3.zero, 60, false) { gondel = true, gCam = new Vector3(2.4f, -1.0f, 2.8f), gAim = new Vector3(0f, -0.4f, 0f) },
            new View("gondel_fenster",  new Vector3(250f, 0f, -30f), Vector3.zero, 70, false) { gondel = true, gCam = new Vector3(2.3f, -3.3f, 0.9f), gAim = new Vector3(-0.6f, -4.3f, -0.6f) },
            new View("gondel_front",    new Vector3(250f, 0f, -30f), Vector3.zero, 60, false) { gondel = true, gCam = new Vector3(-1.5f, -2.0f, 14f), gAim = new Vector3(0f, -2.6f, 0f) },
            new View("gondel_station",  new Vector3(-108f, 0f, -306f), Vector3.zero, 75, false) { gondel = true, gCam = new Vector3(4.6f, -4.4f, 3.5f), gAim = new Vector3(0f, -3.4f, -0.5f) },
            new View("seilbahn_fpv_unter", new Vector3(178f, 30f, -82f), new Vector3(297f, 70f, 10f), 110, false),   // FPV under the ropes over the Rhine, up the line
            new View("seilbahn_fpv_tief", new Vector3(-30f, 1.5f, -238f), new Vector3(-8f, 22f, -228f), 110, true),   // whoop on the bank, the ropes overhead
            new View("seilbahn_stuetze_kopf", new Vector3(-54.7f, 30f, -280.8f), new Vector3(-58.5f, 27.5f, -266.1f), 70, false),   // the valley tower's head
            new View("seilbahn_tal_umlenkung", new Vector3(-106.2f, 1.8f, -313.3f), new Vector3(-119f, 5f, -313.1f), 80, true),   // valley station: under the roof, the bullwheel
            new View("seilbahn_berg_umlenkung", new Vector3(643f, 1.8f, 289f), new Vector3(655.8f, 5f, 288.8f), 80, true),   // mountain station: as photo seilbahn_06
            // block 1 (Deutsches Eck and Rheinanlagen), see docs/agenten/BLOCK1.md
            new View("b1_rheinanlagen_tief", new Vector3(-45f, 2.0f, -300f), new Vector3(-20f, 2.5f, -120f), 100, true),   // low along the Rhine promenade
            new View("b1_kaimauer_mosel",  new Vector3(-230f, 4.3f, -30f),   new Vector3(-170f, 3.3f, -85f),  80,  false),  // the Moselle quay, just above the water
            new View("b1_denkmalplatz",    new Vector3(5f, 1.8f, 20f),       new Vector3(-45f, 4f, -40f),     100, true),   // across the plaza to the monument
            new View("b1_kastor_vorplatz", new Vector3(-190f, 2.0f, -215f),  new Vector3(-152f, 10f, -262f),  90,  true),   // Kastorhof, fountain and the basilica's front
            new View("b1_seilbahn_tal_strasse", new Vector3(-60f, 2.2f, -300f), new Vector3(-90f, 6f, -325f), 90,  true),   // the valley station from the street
            new View("b1_p1_whoop",        new Vector3(-175f, 0.5f, -176f),  new Vector3(-195f, 0.3f, -150f), 100, true),   // P1 water playground, whoop height
            new View("b1_p1_whoop2",       new Vector3(-195f, 0.5f, -126f),  new Vector3(-185f, 0.3f, -155f), 100, true),
            new View("b1_p1_3m",           new Vector3(-165f, 3.0f, -178f),  new Vector3(-192f, 0.3f, -148f), 90,  true),   // P1 from 3 m
            new View("b1_p2_whoop",        new Vector3(-330f, 0.5f, -218f),  new Vector3(-390f, 0.5f, -217f), 100, true),   // P2 Peter-Altmeier-Ufer, whoop height
            new View("b1_p2_3m",           new Vector3(-335f, 3.0f, -222f),  new Vector3(-375f, 1f, -217f),   90,  true),
            new View("b1_p2_geraete",      new Vector3(-372f, 0.7f, -211f),  new Vector3(-381f, 0.9f, -217.5f), 80, true),  // slide, springy and sandpit from close by
            new View("b1_p1_rutsche",      new Vector3(-165f, 2.2f, -149f),  new Vector3(-173f, 1.2f, -158f), 80,  true),   // P1 slide and timber posts, from the east
            new View("b1_p1_becken",       new Vector3(-196f, 3.0f, -137f),  new Vector3(-190f, 0.5f, -147f), 80,  true),   // P1 basin and sand beds
            new View("b1_p2_schaukel",     new Vector3(-350f, 2.6f, -212f),  new Vector3(-358.7f, 1.0f, -217.9f), 80, true), // P2 swing
            new View("b1_p2_rutsche",      new Vector3(-369f, 3.2f, -208f),  new Vector3(-381f, 0.8f, -217f), 80,  true),   // P2 slide, springy, sandpit
            new View("b1_kastorbrunnen",   new Vector3(-224f, 1.7f, -233f),  new Vector3(-208f, 2.6f, -227f), 70,  true),   // Kastorbrunnen from the west, as photo kastor_01
            // the Europabrücke (B9) over the Moselle, in the strip added in the west
            new View("europabruecke",  new Vector3(-1175, 8, 35),      new Vector3(-1305, 13, 80),  100, false),
            new View("europabruecke_deck", new Vector3(-1300, 17.6f, -120), new Vector3(-1300, 18.5f, 60), 100, false),
            new View("europabruecke_oben", new Vector3(-1300, 32f, -110), new Vector3(-1300, 15f, 30), 80, false),   // lamps and their light on the deck, from above
            new View("sand_kante_P6",  new Vector3(-668f, 1.2f, 136f), new Vector3(-653.6f, 0.2f, 136f), 70, true),   // P6 sand: timber edging, grain, from the side
            new View("sand_nah_P6",    new Vector3(-660f, 2.6f, 146f), new Vector3(-665f, 0f, 152f), 70, true),      // P6 sand from 2.6 m
            new View("autos_nacht",    new Vector3(-700f, 3.5f, -612f), new Vector3(-775f, 0.5f, -595f), 100, true),   // cars at the crossing: headlight beams at night
            new View("autos_nacht_hoch", new Vector3(-690f, 14f, -600f), new Vector3(-740f, 0f, -600f), 90, true),
            new View("autos_folgen",   new Vector3(-700f, 0f, -612f), new Vector3(-775f, 0.5f, -595f), 85, false) { follow = true },   // behind a moving car: its headlight cone on the road
            new View("autos_entgegen", new Vector3(-700f, 0f, -612f), new Vector3(-775f, 0.5f, -595f), 85, false) { follow = true, followFront = true },
            new View("bruecke_autos",  new Vector3(-1300f, 18f, 50f), new Vector3(-1300f, 18f, 60f), 85, false) { follow = true },   // a car on the Europabrücke
            new View("bruecke_rhein",  new Vector3(-60, 9f, -1080),   new Vector3(-170, 13, -1270), 100, false),
            // the country around the city (Umland): from high above the Eck, and low along the western edge
            new View("himmel_sonne",   new Vector3(-100, 60, 100),    new Vector3(300, 250, -470), 105, false),   // into the sun
            new View("himmel_west",    new Vector3(0, 45, 0),         new Vector3(-600, 170, 120), 105, false),
            new View("wolkenschatten", new Vector3(-400, 1100, -400), new Vector3(-400, 0, -380),  90,  false),   // straight down
            new View("umland_hoch",    new Vector3(-200, 320, -300),  new Vector3(900, 60, 900),   100, false),
            new View("umland_sued",    new Vector3(-300, 260, -200),  new Vector3(-900, 40, -2600), 100, false),
            new View("umland_rand",    new Vector3(-1330, 28, -700),  new Vector3(-1700, 20, -760), 100, false),
            // start points, menu and recorder
            new View("menu_startpunkte_koblenz", new Vector3(-10, 1.5f, 22), new Vector3(-60, 8, -45), 110, true) { menu = "Startpunkte" },
            new View("startpunkt_marker_koblenz", new Vector3(30, 1.8f, 40), new Vector3(-10, 3, 0), 100, true) { marker = "Deutsches Eck Terrasse", markerAt = new Vector3(5f, 0f, 20f) },
            new View("startpunkt_marker_rhein", new Vector3(-20, 1.8f, -135), new Vector3(-60, 3, -200), 100, true) { marker = "Rheinufer", markerAt = new Vector3(-36.5f, 0f, -156f), toast = "Startpunkt 3/6: Rheinufer" },
            // the Blender drones standing in the city (not only on the meadow): Deutsches Eck terrace and the Rhine bank, and one FPV picture
            new View("drohne_koblenz_erameps", new Vector3(5f, 0f, 20f), Vector3.zero, 28, false) { drone = "era5meps", yaw = 150f, dist = 0.95f, lift = 0.04f, dir = new Vector3(0.55f, 0.45f, 0.7f) },
            new View("drohne_koblenz_air65", new Vector3(5f, 0f, 20f), Vector3.zero, 22, false) { drone = "air65ii", yaw = 150f, dist = 0.42f, lift = 0.015f, dir = new Vector3(0.55f, 0.5f, 0.65f) },
            new View("drohne_koblenz_erameps_rhein", new Vector3(-36.5f, 0f, -156f), Vector3.zero, 30, false) { drone = "era5meps", yaw = 230f, dist = 1.0f, lift = 0.04f, dir = new Vector3(-0.6f, 0.4f, 0.7f) },
            new View("drohne_koblenz_erameps_fpv", new Vector3(5f, 0f, 20f), Vector3.zero, 100, false) { drone = "era5meps", yaw = 150f, fpv = true },
        };

        // all drones from the side, from above, from the front, from behind and diagonally (names drohne_<tag>_seite ...)
        static IEnumerable<View> DroneSet(string tag, string id, float dist, float fov, float lift)
        {
            var at = new Vector3(6f, 0f, 9f);
            yield return new View("drohne_" + tag + "_seite", at, Vector3.zero, fov, false) { drone = id, yaw = 200f, dist = dist, lift = lift, dir = new Vector3(-1f, 0.03f, 0f) };
            yield return new View("drohne_" + tag + "_oben", at, Vector3.zero, fov, false) { drone = id, yaw = 200f, dist = dist * 0.85f, lift = lift, dir = new Vector3(0f, 1f, -0.04f) };
            yield return new View("drohne_" + tag + "_vorn", at, Vector3.zero, fov, false) { drone = id, yaw = 200f, dist = dist, lift = lift, dir = new Vector3(0f, 0.08f, 1f) };
            yield return new View("drohne_" + tag + "_hinten", at, Vector3.zero, fov, false) { drone = id, yaw = 200f, dist = dist, lift = lift, dir = new Vector3(0.15f, 0.12f, -1f) };
            yield return new View("drohne_" + tag + "_schraeg", at, Vector3.zero, fov, false) { drone = id, yaw = 200f, dist = dist, lift = lift, dir = new Vector3(0.55f, 0.5f, 0.65f) };
        }

        static View[] BuildMeadowViews()
        {
            var l = new List<View>(MeadowBase);
            l.AddRange(DroneSet("meteor", "meteor75pro", 0.55f, 16, 0.02f));
            l.AddRange(DroneSet("pavo", "pavo20", 0.75f, 20, 0.03f));
            l.AddRange(DroneSet("nazgul", "nazgul5", 0.95f, 24, 0.04f));
            l.AddRange(DroneSet("era", "era5", 0.95f, 24, 0.04f));
            l.AddRange(DroneSet("air65", "air65ii", 0.52f, 14, 0.015f));
            l.AddRange(DroneSet("erameps", "era5meps", 0.95f, 24, 0.045f));
            l.AddRange(DroneExtra);
            foreach (int ba in new[] { 0, 8, 16 })
                foreach (int be in new[] { 50, 58, 66 })
                {
                    float ra = ba * Mathf.Deg2Rad, re = be * Mathf.Deg2Rad;
                    l.Add(new View("drohne_air65_ref3_b" + ba + "_e" + be, new Vector3(6f, 0f, 9f), Vector3.zero, 54, false) { drone = "air65ii", yaw = 200f, dist = 0.21f, lift = 0.012f,
                        dir = new Vector3(Mathf.Sin(ra) * Mathf.Cos(re), Mathf.Sin(re), -Mathf.Cos(ra) * Mathf.Cos(re)), plain = true });
                }
            // camera sweep for the reference comparison (azimuth from the front towards the left, elevation), the bare frame
            foreach (int az in new[] { 38, 44 })
                foreach (int el in new[] { 42, 48, 54 })
                {
                    float ra = az * Mathf.Deg2Rad, re = el * Mathf.Deg2Rad;
                    l.Add(new View("drohne_air65_ref1_a" + az + "_e" + el, new Vector3(6f, 0f, 9f), Vector3.zero, 54, false) { drone = "air65ii", yaw = 200f, dist = 0.21f, lift = 0.012f,
                        dir = new Vector3(-Mathf.Sin(ra) * Mathf.Cos(re), Mathf.Sin(re), Mathf.Cos(ra) * Mathf.Cos(re)), plain = true, nopack = true });
                }
            return l.ToArray();
        }

        static readonly View[] DroneExtra =
        {
            new View("drohne_era_rosa", new Vector3(6f, 0f, 9f), Vector3.zero, 24, false) { drone = "era5", yaw = 200f, dist = 0.95f, lift = 0.04f, dir = new Vector3(0.55f, 0.5f, 0.65f), pink = true },
            new View("drohne_era_nah", new Vector3(6f, 0f, 9f), Vector3.zero, 20, false) { drone = "era5", yaw = 200f, dist = 0.55f, lift = 0.035f, dir = new Vector3(0.9f, 0.35f, 0.55f) },
            // reference comparisons (docs/drohnen/AIR65_MESSUNG.md): perspective of the three product pictures, plain white behind
            new View("drohne_air65_ref1", new Vector3(6f, 0f, 9f), Vector3.zero, 54, false) { drone = "air65ii", yaw = 200f, dist = 0.21f, lift = 0.012f, dir = new Vector3(-0.587f, 0.643f, 0.492f), plain = true, nopack = true },
            new View("drohne_air65_ref2", new Vector3(6f, 0f, 9f), Vector3.zero, 54, false) { drone = "air65ii", yaw = 200f, dist = 0.21f, lift = 0.012f, dir = new Vector3(0.54f, 0.64f, 0.54f), plain = true },
            new View("drohne_air65_ref3", new Vector3(6f, 0f, 9f), Vector3.zero, 54, false) { drone = "air65ii", yaw = 200f, dist = 0.21f, lift = 0.012f, dir = new Vector3(-0.07f, 0.85f, -0.5f), plain = true },
            new View("drohne_air65_nah", new Vector3(6f, 0f, 9f), Vector3.zero, 14, false) { drone = "air65ii", yaw = 200f, dist = 0.3f, lift = 0.015f, dir = new Vector3(0.7f, 0.45f, 0.55f) },
            // ERA 5 O4 MEPS (Blender model, docs/drohnen/ERA5_MODELL.md): close, a motor close up, the FPV camera, and the perspective of the
            // owner's photos (bare frame from below, frame obliquely from the front left; plain white behind)
            new View("drohne_erameps_nah", new Vector3(6f, 0f, 9f), Vector3.zero, 20, false) { drone = "era5meps", yaw = 200f, dist = 0.55f, lift = 0.04f, dir = new Vector3(0.9f, 0.35f, 0.55f) },
            new View("drohne_erameps_motor", new Vector3(6f, 0f, 9f), Vector3.zero, 9, false) { drone = "era5meps", yaw = 200f, dist = 0.55f, lift = 0.0f, aim = new Vector3(0.077f, 0.018f, 0.0815f), dir = new Vector3(0.80f, 0.35f, 0.50f) },
            new View("drohne_erameps_fpv", new Vector3(6f, 0f, 9f), Vector3.zero, 100, false) { drone = "era5meps", yaw = 200f, fpv = true },
            new View("drohne_erameps_ref1", new Vector3(6f, 0f, 9f), Vector3.zero, 30, false) { drone = "era5meps", yaw = 200f, dist = 0.62f, lift = 0.02f, dir = new Vector3(0f, -1f, 0.02f), plain = true, nopack = true },
            new View("drohne_erameps_schaden", new Vector3(6f, 0f, 9f), Vector3.zero, 24, false) { drone = "era5meps", yaw = 200f, dist = 0.95f, lift = 0.04f, dir = new Vector3(0.8f, 0.3f, -0.6f), damaged = true },
            new View("drohne_air65_schaden", new Vector3(6f, 0f, 9f), Vector3.zero, 16, false) { drone = "air65ii", yaw = 200f, dist = 0.45f, lift = 0.015f, dir = new Vector3(0.8f, 0.4f, -0.5f), damaged = true },
            new View("drohne_erameps_ref3", new Vector3(6f, 0f, 9f), Vector3.zero, 30, false) { drone = "era5meps", yaw = 200f, dist = 0.62f, lift = 0.02f, dir = new Vector3(-0.55f, 0.55f, 0.63f), plain = true, nopack = true },
        };

        static GameObject plainBackdrop;
        /// <summary>A white unlit sheet 0.2 m behind the aim point as seen from the camera; off for every other picture.</summary>
        static void PlainBackdrop(bool on, Vector3 at, Vector3 towardsCamera)
        {
            if (!on) { if (plainBackdrop != null) plainBackdrop.SetActive(false); return; }
            if (plainBackdrop == null)
            {
                plainBackdrop = GameObject.CreatePrimitive(PrimitiveType.Quad);
                plainBackdrop.name = "Photo backdrop";
                Object.Destroy(plainBackdrop.GetComponent<Collider>());
                var sh = Shader.Find("Sprites/Default");
                if (sh != null) plainBackdrop.GetComponent<Renderer>().sharedMaterial = new Material(sh) { color = Color.white };
                plainBackdrop.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                plainBackdrop.transform.localScale = new Vector3(3f, 3f, 1f);
            }
            plainBackdrop.SetActive(true);
            plainBackdrop.transform.SetPositionAndRotation(at - towardsCamera.normalized * 0.2f, Quaternion.LookRotation(-towardsCamera.normalized, Vector3.up));
        }

        static View[] meadowViews;
        static View[] MeadowViews => meadowViews ??= BuildMeadowViews();   // built on first use: the fields it reads are declared below

        static readonly View[] MeadowBase =
        {
            new View("wiese_start",  new Vector3(0f, 1.6f, -8f),   new Vector3(0f, 2f, 30f),   100, false),   // from the pad along the gates
            new View("wiese_ring",   new Vector3(20f, 0.8f, 55f),  new Vector3(0f, 3f, 80f),   100, false),   // low towards the tree line
            new View("wiese_hoch",   new Vector3(0f, 14f, -45f),   new Vector3(0f, 2f, 40f),   100, false),   // the whole course from above
            new View("wiese_boden",  new Vector3(3f, 0.5f, 3f),    new Vector3(10f, 0f, 12f),  85, false),    // the grass from close by
            // the drones, standing still on the grass (only in the photo mode: SimManager.PhotoDrone); camera 1.2 to 1.5 m away, narrow lens
            new View("drohne_whoop",   new Vector3(6f, 0f, 9f), Vector3.zero, 16, false) { drone = "meteor75pro", yaw = 200f, dist = 1.2f, lift = 0.015f, dir = new Vector3(0.55f, 0.55f, 0.65f) },
            new View("drohne_whoop_iso",   new Vector3(6f, 0f, 9f), Vector3.zero, 16, false) { drone = "meteor75pro", yaw = 200f, dist = 0.8f, lift = 0.02f, dir = new Vector3(-0.5f, 0.6f, 0.75f) },
            new View("drohne_whoop_oben",  new Vector3(6f, 0f, 9f), Vector3.zero, 16, false) { drone = "meteor75pro", yaw = 200f, dist = 0.55f, lift = 0.02f, dir = new Vector3(0f, 1f, -0.04f) },
            new View("drohne_whoop_seite", new Vector3(6f, 0f, 9f), Vector3.zero, 16, false) { drone = "meteor75pro", yaw = 200f, dist = 0.55f, lift = 0.02f, dir = new Vector3(-1f, 0.03f, 0f) },
            new View("drohne_cine",    new Vector3(6f, 0f, 9f), Vector3.zero, 22, false) { drone = "pavo20",      yaw = 200f, dist = 1.4f, lift = 0.03f, dir = new Vector3(0.55f, 0.55f, 0.65f) },
            new View("drohne_5zoll",   new Vector3(6f, 0f, 9f), Vector3.zero, 26, false) { drone = "nazgul5",     yaw = 200f, dist = 1.3f, lift = 0.04f, dir = new Vector3(0.55f, 0.5f, 0.65f) },
            new View("drohne_schaden", new Vector3(6f, 0f, 9f), Vector3.zero, 24, false) { drone = "nazgul5",     yaw = 200f, dist = 1.0f, lift = 0.03f, dir = new Vector3(0.8f, 0.3f, -0.6f), damaged = true },
            // the pause menu over the meadow, on the section "Schaden"
            new View("menu_offen",   new Vector3(0f, 1.6f, -8f),   new Vector3(0f, 2f, 30f),   100, false) { menu = "Schaden" },
            new View("menu_fliegen", new Vector3(0f, 1.6f, -8f), new Vector3(0f, 2f, 30f), 100, false) { menu = "Fliegen" },
            new View("menu_grafik", new Vector3(0f, 1.6f, -8f), new Vector3(0f, 2f, 30f), 100, false) { menu = "Grafik" },
            new View("menu_kamera", new Vector3(0f, 1.6f, -8f), new Vector3(0f, 2f, 30f), 100, false) { menu = "Kamera" },
            new View("menu_funke", new Vector3(0f, 1.6f, -8f), new Vector3(0f, 2f, 30f), 100, false) { menu = "Funke" },
            new View("menu_anzeige", new Vector3(0f, 1.6f, -8f), new Vector3(0f, 2f, 30f), 100, false) { menu = "Anzeige" },
            new View("menu_hilfe", new Vector3(0f, 1.6f, -8f), new Vector3(0f, 2f, 30f), 100, false) { menu = "Hilfe" },
            // start points, key map, recorder
            new View("menu_startpunkte", new Vector3(0f, 1.6f, -8f), new Vector3(0f, 2f, 30f), 100, false) { menu = "Startpunkte" },
            new View("menu_belegung", new Vector3(0f, 1.6f, -8f), new Vector3(0f, 2f, 30f), 100, false) { menu = "Belegung", demo = true },
            new View("menu_aufnahme", new Vector3(0f, 1.6f, -8f), new Vector3(0f, 2f, 30f), 100, false) { menu = "Aufnahme" },
            new View("menu_aufnahme_unten", new Vector3(0f, 1.6f, -8f), new Vector3(0f, 2f, 30f), 100, false) { menu = "Aufnahme", scroll = 900f },
            new View("menu_belegung_detail", new Vector3(0f, 1.6f, -8f), new Vector3(0f, 2f, 30f), 100, false) { menu = "Belegung", demo = true, select = "record", scroll = 980f },
            new View("menu_belegung_unten", new Vector3(0f, 1.6f, -8f), new Vector3(0f, 2f, 30f), 100, false) { menu = "Belegung", demo = true, scroll = 1500f },
            new View("startpunkt_marker", new Vector3(0f, 1.6f, -8f), new Vector3(0f, 2f, 30f), 100, false) { marker = "Eigener Punkt 1", markerAt = new Vector3(4f, 0f, 14f) },
            new View("karte_wiese", new Vector3(0f, 1.6f, -8f), new Vector3(0f, 2f, 30f), 100, false) { menu = "Karte", mapWhole = true },
            new View("karte_wiese_zoom", new Vector3(0f, 1.6f, -8f), new Vector3(0f, 2f, 30f), 100, false) { menu = "Karte", mapZoom = 0f, mapSel = "tor1" },
            new View("rec_anzeige", new Vector3(0f, 1.6f, -8f), new Vector3(0f, 2f, 30f), 100, false) { badge = true },
            new View("neustart_toast", new Vector3(0f, 1.6f, -8f), new Vector3(0f, 2f, 30f), 100, false) { toast = "NEUSTART: Startpunkt 2  Rheinufer" },
        };

        public Camera cam;

        /// <summary>A "diff all" with an OSD like a freestyle pilot's: name, battery, timer, crosshair, altitude, throttle.</summary>
        static string OsdDemo
        {
            get
            {
                string P(int x, int y) => (((x & 31) | ((y & 31) << 5)) | 0x0800).ToString();
                return "set craft_name = KOBLENZ5\nset osd_craft_name_pos = " + P(11, 0) + "\nset osd_vbat_pos = " + P(23, 14) +
                       "\nset osd_avg_cell_voltage_pos = " + P(23, 13) + "\nset osd_tim_1_pos = " + P(23, 0) +
                       "\nset osd_crosshairs_pos = " + P(13, 6) + "\nset osd_altitude_pos = " + P(2, 14) +
                       "\nset osd_throttle_pos = " + P(2, 13) + "\nset osd_mah_drawn_pos = " + P(2, 15) +
                       "\nset osd_current_pos = " + P(11, 15) + "\nset osd_flymode_pos = " + P(12, 14) + "\n";
            }
        }

        IEnumerator Start()
        {
            string dir = Dir, dir4k = Dir4K;
            if (dir != null) Directory.CreateDirectory(dir);
            if (dir4k != null) Directory.CreateDirectory(dir4k);
            QualitySettings.vSyncCount = 0;
            foreach (var b in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
                if (b is Osd || b is VideoFeed || b is CameraRig || b is QuadVisual) b.enabled = false;
            var radio = FindAnyObjectByType<RadioInput>();
            if (radio != null) radio.enabled = false;
            var quad = FindAnyObjectByType<QuadController>();
            if (quad != null) { quad.Body.isKinematic = true; quad.transform.position = new Vector3(0f, -500f, 0f); }
            foreach (var r in quad != null ? quad.GetComponentsInChildren<Renderer>() : new Renderer[0]) r.enabled = false;

            if (float.TryParse(Arg("-menusize"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var msz)) MenuPrefs.SizeOverride = msz;
            var views = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Koblenz" ? Views : MeadowViews;
            var all = new string[views.Length];
            for (int i = 0; i < all.Length; i++) all[i] = views[i].name;
            var take = Select(all, Arg("-photoviews"), out string unknown);
            if (unknown.Length > 0) Debug.LogWarning("FPV Sim: Fotomodus – unbekannte Ansichten: " + unknown);

            // 4K: the camera draws into a texture of that size; multisampling as on the screen
            RenderTexture rt = null; Texture2D shot = null;
            if (dir4k != null)
            {
                rt = new RenderTexture(Width4K, Height4K, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
                { antiAliasing = Mathf.Max(1, QualitySettings.antiAliasing), name = "Foto4K" };
                rt.Create();
                shot = new Texture2D(Width4K, Height4K, TextureFormat.RGB24, false, false);
            }

            float moveSpeed = ArgFloat("-photomotion", 0f), moveYaw = ArgFloat("-photoyaw", 0f);
            int moveFrames = Mathf.Clamp(Mathf.RoundToInt(ArgFloat("-photomotionframes", 3f)), 1, 240);
            var mapAsset = Resources.Load<TextAsset>("karte_daten");
            MapData mapData = mapAsset != null ? MapData.FromJson(mapAsset.text) : null;
            yield return new WaitForSeconds(2f);   // traffic spreads out, trees and probes are ready
            int taken = 0;
            var sim0 = FindAnyObjectByType<SimManager>();
            foreach (var v in views)
            {
                if (System.Array.IndexOf(take, v.name) < 0) continue;
                var pos = v.pos; var look = v.look;
                var terrain = Terrain.activeTerrain;
                if (sim0 != null)
                {
                    sim0.PhotoMenu(v.menu, v.scroll, v.select);
                    if (v.menu == "Karte") sim0.PhotoMap(v.mapZoom, v.mapX, v.mapZ, v.mapSel, v.mapCats, v.mapAerial, !v.mapNoNames, v.mapWhole);
                    if (v.dort != null)
                    {
                        var en = mapData?.Find(v.dort);
                        if (en == null || !sim0.PhotoResolve(MapData.ToStartPoint(en), out Vector3 sp, out Quaternion sr, out string sn)) { Debug.LogWarning("FPV Sim: Fotomodus – kein Start für " + v.dort); continue; }
                        Vector3 fw = sr * Vector3.forward;
                        if (v.dortHigh) { pos = sp - fw * 14f + Vector3.up * 9f; look = sp; }
                        else { pos = sp + Vector3.up * 0.1f; look = pos + fw * 20f + Vector3.up * 0.5f; }
                        Debug.Log("FPV Sim: Fotomodus – " + v.dort + " Start bei " + sp.ToString("F1") + " Gier " + sr.eulerAngles.y.ToString("F0") + (sn.Length > 0 ? " (" + sn + ")" : ""));
                    }
                    sim0.PhotoRecBadge(v.badge);
                    if (v.marker != null)
                    {
                        float gy = terrain != null ? terrain.SampleHeight(v.markerAt) + terrain.transform.position.y : 0f;
                        sim0.PhotoMarker(new Vector3(v.markerAt.x, gy, v.markerAt.z), v.marker);
                    }
                    else sim0.PhotoMarkerOff();
                    if (v.toast != null) Toast.Show(v.toast, 1e6f); else Toast.Show("", 0f);
                    if (v.demo && radio != null) radio.PhotoDemoProfile();
                }
                if (v.drone != null && sim0 != null)
                {
                    // a drone standing on the grass, the camera in front of it and a little above
                    DroneMaterials.PhotoTpuPink(v.pink);
                    DroneRig.PhotoNoPack = v.nopack;
                    var d = sim0.PhotoDrone(v.drone, v.pos.x, v.pos.z, v.yaw);
                    if (d == null) continue;
                    quad = d;
                    for (int k = 0; k < 4; k++) yield return null;   // the rig is built and has seen the quad standing
                    if (v.damaged) d.PhotoDamage(0, d.Spec.frame.crashSpeed * 1.3f);
                    for (int k = 0; k < 2; k++) yield return null;
                    if (v.plain) d.transform.position += Vector3.up * 3f;   // clear of the grass: the backdrop must not cut the ground
                    Vector3 at = d.transform.TransformPoint(v.aim) + Vector3.up * v.lift;
                    Vector3 front = Quaternion.Euler(0f, v.yaw, 0f) * v.dir.normalized;
                    pos = at + front * v.dist; look = at;
                    if (v.fpv)
                    {
                        var fs = d.Spec.frame;
                        pos = d.transform.TransformPoint(new Vector3(0f, fs.cameraUp, fs.cameraForward + 0.004f));
                        look = pos + d.transform.rotation * (Quaternion.Euler(-fs.cameraTiltDeg, 0f, 0f) * Vector3.forward);
                    }
                    PlainBackdrop(v.plain, at, front);
                }
                else if (quad != null)
                {
                    PlainBackdrop(false, Vector3.zero, Vector3.forward);
                    quad.transform.position = new Vector3(0f, -500f, 0f);
                    quad.Body.isKinematic = true;
                }
                if (Meadow && v.menu == "Karte" && quad != null) { quad.transform.SetPositionAndRotation(new Vector3(2f, 1.5f, 4f), Quaternion.Euler(0f, 30f, 0f)); quad.Body.isKinematic = true; }
                string mapDroneId = v.mapDrone ?? (v.menu == "Karte" && !Meadow && mapData != null ? "P2" : null);
                if (mapDroneId != null && quad != null && mapData?.Find(mapDroneId) is MapEntry me
                    && sim0.PhotoResolve(MapData.ToStartPoint(me), out Vector3 mp, out Quaternion mr, out string mn))
                {
                    quad.transform.SetPositionAndRotation(mp + Vector3.up * 12f, mr);
                    quad.Body.isKinematic = true;
                }
                if (v.hit && Physics.Raycast(new Vector3(pos.x, 400f, pos.z), Vector3.down, out var gh, 800f, ~0, QueryTriggerInteraction.Ignore))
                {
                    pos.y += gh.point.y; look.y += gh.point.y;
                }
                else if (v.agl && terrain != null)
                {
                    float g = terrain.SampleHeight(pos) + terrain.transform.position.y;
                    pos.y += g; look.y += g;
                }
                Gondeln.Hold = v.gondel;
                if (v.gondel)
                {
                    var gl = FindAnyObjectByType<Gondeln>();
                    var cabin = gl != null ? gl.PhotoBring(v.pos) : null;
                    if (cabin != null)
                    {
                        yield return null;
                        pos = cabin.TransformPoint(v.gCam); look = cabin.TransformPoint(v.gAim);
                        Debug.Log("FPV Sim: Fotomodus – " + cabin.name + " bei " + cabin.position.ToString("F1"));
                    }
                    else Debug.LogWarning("FPV Sim: Fotomodus – keine Seilbahnkabine");
                }
                if (v.follow)
                {
                    var tr = FindAnyObjectByType<Traffic>();
                    if (tr != null && tr.NearestCar(v.pos, 500f, out var cp, out var cf))
                    {
                        if (v.followFront) { pos = cp + cf * 22f + Vector3.up * 1.7f; look = cp + Vector3.up * 0.7f; }
                        else { pos = cp - cf * 11f + Vector3.up * 2.6f; look = cp + cf * 14f + Vector3.up * 0.3f; }
                        Debug.Log("FPV Sim: Fotomodus – Auto bei " + cp.ToString("F1"));
                    }
                    else Debug.LogWarning("FPV Sim: Fotomodus – kein fahrendes Auto in der Naehe von " + v.pos);
                }
                var camData = cam.GetUniversalAdditionalCameraData();
                if (camData != null) camData.renderPostProcessing = !v.plain;   // plain white behind: no tonemapping or vignette, so white stays white
                cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos, Vector3.up));
                cam.nearClipPlane = v.fpv || v.hit ? 0.01f : 0.05f;
                cam.farClipPlane = 7000f;
                if (dir != null)
                {
                    cam.fieldOfView = Camera.HorizontalToVerticalFieldOfView(v.hfov, cam.aspect);
                    for (int k = 0; k < 20; k++) yield return null;   // shadows, LOD and auto-exposure settle
                    ScreenCapture.CaptureScreenshot(Path.Combine(dir, v.name + ".png"));
                    yield return null;
                    yield return null;
                    if (moveSpeed > 0f || moveYaw != 0f)
                    {
                        // fly through the view at a fixed 60 frames per second of game time: 30 frames to fill the
                        // temporal smoothing's history, then the saved ones, centred on the view's place
                        Time.captureFramerate = 60;
                        Vector3 fwd = (look - pos).normalized;
                        const int Warm = 30;
                        for (int f = 0; f < Warm + moveFrames; f++)
                        {
                            float tt = (f - Warm - (moveFrames - 1) * 0.5f) / 60f;
                            var dirNow = Quaternion.AngleAxis(moveYaw * tt, Vector3.up) * fwd;
                            cam.transform.SetPositionAndRotation(pos + fwd * (moveSpeed * tt), Quaternion.LookRotation(dirNow, Vector3.up));
                            if (f >= Warm) ScreenCapture.CaptureScreenshot(Path.Combine(dir, v.name + "_m" + (f - Warm + 1) + ".png"));
                            yield return null;
                        }
                        Time.captureFramerate = 0;
                        cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos, Vector3.up));
                        yield return null;
                    }
                }
                if (rt != null)
                {
                    cam.targetTexture = rt;
                    cam.fieldOfView = Camera.HorizontalToVerticalFieldOfView(v.hfov, (float)Width4K / Height4K);
                    for (int k = 0; k < (dir != null ? 8 : 20); k++) yield return null;
                    yield return new WaitForEndOfFrame();
                    var before = RenderTexture.active;
                    RenderTexture.active = rt;
                    shot.ReadPixels(new Rect(0, 0, Width4K, Height4K), 0, 0, false);
                    RenderTexture.active = before;
                    File.WriteAllBytes(Path.Combine(dir4k, v.name + ".png"), shot.EncodeToPNG());
                    cam.targetTexture = null;
                    cam.ResetAspect();
                    yield return null;
                }
                taken++;
            }
            Gondeln.Hold = false;
            if (rt != null) { rt.Release(); Destroy(rt); Destroy(shot); }
            // the workshop's tuning pages, as the player sees them
            var sim = FindAnyObjectByType<SimManager>();
            var ws = FindAnyObjectByType<Workshop>();
            if (dir != null && sim != null && ws != null)
            {
                sim.OpenWorkshop();
                string[] names = { "werkstatt_teile", "werkstatt_rates", "werkstatt_pids", "werkstatt_kamera", "werkstatt_import" };
                for (int t = 0; t < names.Length; t++)
                {
                    ws.Tab = t;
                    for (int k = 0; k < 5; k++) yield return null;
                    ScreenCapture.CaptureScreenshot(Path.Combine(dir, names[t] + ".png"));
                    yield return null; yield return null;
                }
                ws.Close();
            }
            // the OSD: the game's own layout, and the layout of a real drone as read over USB
            var osdc = FindAnyObjectByType<Osd>();
            if (dir != null && osdc != null)
            {
                var own = osdc.setup ?? SetupData.From(Presets.Nazgul5());
                var demo = own.Clone();
                BetaflightCli.Apply(demo, OsdDemo);
                foreach (var set in new[] { ("osd_klassisch", own), ("osd_echte_drohne", demo) })
                {
                    osdc.setup = set.Item2; osdc.visible = true; osdc.enabled = true;
                    for (int k = 0; k < 5; k++) yield return null;
                    ScreenCapture.CaptureScreenshot(Path.Combine(dir, set.Item1 + ".png"));
                    yield return null; yield return null;
                }
                osdc.enabled = false;
            }
            if (sim0 != null) { sim0.PhotoMenu(null); sim0.PhotoMarkerOff(); sim0.PhotoRecBadge(false); Toast.Show("", 0f); }
            yield return new WaitForSecondsRealtime(0.5f);
            Debug.Log($"FPV Sim: Fotomodus fertig – {taken} Ansichten" + (dir != null ? $" in {dir}" : "") +
                      (dir4k != null ? $", {Width4K} x {Height4K} in {dir4k}" : ""));
            Application.Quit();
        }
    }
}
