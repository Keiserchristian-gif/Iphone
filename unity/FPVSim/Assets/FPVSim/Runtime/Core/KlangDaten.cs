// ERZEUGT von tools/umgebungsklang/klangkarte.py aus data/citydata (Wassermaske, Strassen, Seilbahn). Nicht von Hand aendern.
namespace FPVSim.Core
{
    /// <summary>Lagedaten fuer die Soundkulisse, Spielwelt in Metern (x Ost, z Nord), je Punkt zwei Werte x, z.</summary>
    public static class KlangDaten
    {
        /// <summary>Mittellinie des Rheins von Sued nach Nord (aus der Wassermaske, Mittelwert je 80 m Streifen).</summary>
        public static readonly float[] RheinLinie = { -209f, -1403f, -122f, -1219f, -79f, -1099f, -58f, -1030f, -15f, -862f, 27f, -739f, 33f, -698f, 41f, -573f, 56f, -457f, 97f, -262f, 133f, -140f, 156f, -20f, 169f, 100f, 166f, 141f, 213f, 261f, 254f, 381f, 302f, 517f, 343f, 622f, 382f, 742f };
        /// <summary>Mittellinie der Mosel von West zum Deutschen Eck.</summary>
        public static readonly float[] MoselLinie = { -1400f, -68f, -1221f, -128f, -1180f, -139f, -1000f, -147f, -895f, -139f, -741f, -117f, -694f, -81f, -580f, -84f, -453f, -81f, -261f, -41f, -120f, 8f, -60f, 25f, -10f, 40f };
        /// <summary>Station Tal, Stuetzen, Station Berg.</summary>
        public static readonly float[] SeilbahnLinie = { -102f, -300f, -59f, -266f, 596f, 242f, 623f, 263f, 638f, 275f };
        /// <summary>Punkte entlang der Haupt-, Fern- und Bundesstrassen (alle 100 m, je 100-m-Zelle einer).</summary>
        public static readonly float[] VerkehrPunkte = { 58f, -1383f, 338f, -223f, 277f, -859f, 505f, -484f, 401f, -461f, 572f, -432f, -1098f, -906f, 286f, -835f, 276f, -724f, 246f, -613f, 233f, -497f, -898f, -1021f, 901f, -59f, 844f, -148f, 746f, -210f, 659f, -255f, 588f, -333f, -688f, -1116f, -1033f, -942f, -570f, -1163f, 291f, -1039f, 270f, -400f, 284f, -1114f, 277f, -1182f, 244f, -1288f, 20f, -1364f, -490f, -1163f, -406f, -1166f, -316f, -1192f, -227f, -1238f, -138f, -1283f, -49f, -1329f, -796f, -1097f, -852f, -1071f, -1003f, -960f, -841f, -1047f, -1209f, -859f, 239f, -434f, 429f, 243f, 486f, 444f, 511f, 542f, 552f, 679f, 579f, 818f, 358f, -114f, 378f, -5f, 353f, -449f, 293f, -335f, -176f, -1258f, 389f, 60f, 215f, -1374f, -1303f, -440f, -1302f, -338f, -1302f, -237f, -1268f, -771f, -1315f, -1054f, -1297f, -945f, -1377f, -1402f, -1349f, -1305f, -1297f, -569f, -1241f, -832f, -1327f, -1047f, -1277f, -711f, -1389f, -331f, -1319f, -450f, -1378f, -373f, -1306f, -1218f, -1362f, -1313f, -1397f, -180f, -1313f, 382f, -1311f, 281f, -1311f, 179f, -1295f, 547f, -1390f, 551f, -1339f, 609f, -1245f, 468f, -1384f, 811f, -1311f, 93f, -1312f, -8f, -1312f, -109f, -1375f, 740f };
        /// <summary>Mittelpunkte der Altstadtgassen-Zellen (viele Fussgaenger-/Anliegerstrassen auf engem Raum).</summary>
        public static readonly float[] GassenZentren = { -764f, -409f, -943f, -671f, -686f, -324f, -681f, -414f, -761f, -322f, -753f, -493f, -856f, -407f, -866f, -673f, -592f, -425f, -928f, -397f, -684f, -481f, -585f, -479f, -865f, -469f, -933f, -595f, -764f, -589f, -404f, -490f, -666f, -611f, -596f, -326f, -518f, -416f, -207f, -241f, -854f, -321f, -928f, -347f, -421f, -586f, -178f, -254f, -917f, -776f, -472f, -680f, -765f, -685f, -499f, -318f };
    }
}
