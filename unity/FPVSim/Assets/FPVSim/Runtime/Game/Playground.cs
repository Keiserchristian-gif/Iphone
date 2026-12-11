using UnityEngine;

namespace FPVSim.Game
{
    /// <summary>Marks a built playground (Editor/PlaygroundImporter.cs) and keeps its record for the tests and the report.</summary>
    public sealed class Playground : MonoBehaviour
    {
        public string id, playgroundName, osm;
        public int items;
        public string[] itemList;       // "type source" per item, e.g. "slide luftbild"
    }
}
