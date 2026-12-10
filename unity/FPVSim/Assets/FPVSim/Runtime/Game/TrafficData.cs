using System;
using System.Collections.Generic;
using UnityEngine;

namespace FPVSim.Game
{
    /// <summary>
    /// Drivable roads of the city (OSM ways in Unity coordinates), written by the city importer and read by
    /// <see cref="Traffic"/> at runtime. The lane graph itself is built at scene start, so this asset stays small.
    /// </summary>
    public class TrafficData : ScriptableObject
    {
        [Serializable]
        public class Road
        {
            public string kind = "residential";
            public int lanes = 2;
            public bool oneway, bridge, tunnel;
            public Vector3[] pts;
        }

        public List<Road> roads = new List<Road>();

        static string Base(string kind)
        {
            if (string.IsNullOrEmpty(kind)) return "";
            return kind.EndsWith("_link", StringComparison.Ordinal) ? kind.Substring(0, kind.Length - 5) : kind;
        }

        /// <summary>Roads cars may use; service roads, footways, pedestrian zones etc. are left out.</summary>
        public static bool IsDrivable(string kind)
        {
            switch (Base(kind))
            {
                case "motorway":
                case "trunk":
                case "primary":
                case "secondary":
                case "tertiary":
                case "unclassified":
                case "residential":
                case "living_street":
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Typical inner-city driving speed in km/h.</summary>
        public static float SpeedKmh(string kind)
        {
            switch (Base(kind))
            {
                case "motorway": return 80f;
                case "trunk": return 60f;
                case "primary": return 50f;
                case "secondary": return 50f;
                case "tertiary": return 45f;
                case "unclassified": return 40f;
                case "living_street": return 12f;
                default: return 30f;
            }
        }

        /// <summary>How attractive a road is for traffic (spawn density and choice at junctions).</summary>
        public static float Weight(string kind)
        {
            switch (Base(kind))
            {
                case "motorway":
                case "trunk":
                case "primary": return 3f;
                case "secondary": return 2.5f;
                case "tertiary": return 2f;
                case "unclassified": return 1.2f;
                case "living_street": return 0.4f;
                default: return 1f;
            }
        }

        public static bool IsMajor(string kind)
        {
            switch (Base(kind))
            {
                case "motorway":
                case "trunk":
                case "primary":
                case "secondary":
                case "tertiary":
                    return true;
                default:
                    return false;
            }
        }
    }
}
