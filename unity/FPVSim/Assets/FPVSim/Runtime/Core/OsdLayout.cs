using System;
using System.Collections.Generic;

namespace FPVSim.Core
{
    /// <summary>One element of a Betaflight OSD ("osd_vbat_pos" and so on) with its grid cell.</summary>
    [Serializable]
    public class OsdItem
    {
        public string id = "";   // the CLI name without "osd_" and "_pos", e.g. "vbat", "tim_1", "craft_name"
        public int x, y;         // character cell, top left
        public bool visible;     // shown in OSD profile 1
    }

    /// <summary>
    /// The OSD of a real flight controller: which elements are on and where. Since Betaflight 4.4 every element is
    /// off by default except the warnings, so a "diff all" lists every element that is on.
    /// </summary>
    [Serializable]
    public class OsdLayout
    {
        public int cols = 30, rows = 16;
        public OsdItem[] items = new OsdItem[0];

        public bool HasItems => items != null && items.Length > 0;

        public OsdItem Find(string id)
        {
            if (items == null) return null;
            foreach (var i in items) if (i != null && i.id == id) return i;
            return null;
        }

        public bool IsShown(string id) { var i = Find(id); return i != null && i.visible; }

        public OsdLayout Clone() => new OsdLayout
        {
            cols = cols, rows = rows,
            items = items == null ? new OsdItem[0] : Array.ConvertAll(items, i => i == null ? null : new OsdItem { id = i.id, x = i.x, y = i.y, visible = i.visible }),
        };

        /// <summary>
        /// Betaflight packs an element into 16 bits: x in bits 0-4 and 10 (the extra bit is for HD canvases), y in
        /// bits 5-9, and "visible in OSD profile 1/2/3" in bits 11, 12 and 13 (osd.h: OSD_POS, OSD_X, OSD_Y).
        /// </summary>
        public static OsdItem Decode(string id, int raw)
        {
            return new OsdItem
            {
                id = id,
                x = (raw & 0x1F) | ((raw & 0x400) >> 5),
                y = (raw >> 5) & 0x1F,
                visible = (raw & 0x0800) != 0,
            };
        }

        /// <summary>The element names the game's OSD can draw; the others are read but not shown.</summary>
        public static readonly string[] Supported =
        {
            "vbat", "avg_cell_voltage", "current", "mah_drawn", "throttle", "altitude", "flymode", "craft_name",
            "tim_1", "link_quality", "rssi", "crosshairs", "gps_speed", "disarmed",
        };

        public static bool IsSupported(string id) => Array.IndexOf(Supported, id) >= 0;
    }
}
