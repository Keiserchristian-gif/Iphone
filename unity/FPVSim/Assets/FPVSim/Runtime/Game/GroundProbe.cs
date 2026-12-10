using UnityEngine;

namespace FPVSim.Game
{
    /// <summary>
    /// The walkable surface at a point of the city: street and pavement meshes, bridge decks or the terrain
    /// (see Editor/StreetImporter.cs). Used at import for parked cars and street furniture, and by the tests.
    /// </summary>
    public static class GroundProbe
    {
        public const string StreetRoot = "Straßen", BridgeRoot = "Brücken";

        /// <summary>
        /// Height of the street, bridge or terrain surface at x/z. preferDeck: the highest of them (a bridge deck);
        /// otherwise the one closest to the terrain (the street under a bridge). False when only the terrain is there.
        /// </summary>
        public static bool SurfaceHeight(float x, float z, bool preferDeck, out float y)
        {
            var terrain = Terrain.activeTerrain;
            float g = terrain != null ? terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y : 0f;
            y = g;
            var hits = Physics.RaycastAll(new Vector3(x, g + 120f, z), Vector3.down, 260f, ~0, QueryTriggerInteraction.Ignore);
            bool street = false;
            float best = float.MaxValue;
            foreach (var h in hits)
            {
                bool isTerrain = h.collider is TerrainCollider;
                if (!isTerrain && !IsStreet(h.collider)) continue;
                float score = preferDeck ? -h.point.y : Mathf.Abs(h.point.y - (g + 0.1f));
                if (score < best) { best = score; y = h.point.y; street = !isTerrain; }
            }
            return street;
        }

        public static bool IsStreet(Collider c)
        {
            var p = c.transform.parent;
            return p != null && (p.name == StreetRoot || p.name == BridgeRoot);
        }
    }
}
