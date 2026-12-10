using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using FPVSim.Game;
using UnityEditor;
using UnityEngine;

namespace FPVSim.EditorTools
{
    /// <summary>
    /// Import step for the car traffic: reads the drivable roads from features.json into a
    /// <see cref="TrafficData"/> asset, creates the car materials and adds the "Verkehr" object to the scene.
    /// Called by <see cref="CityImporter"/>; never throws, a city without road data simply has no traffic.
    /// </summary>
    public static class TrafficImporter
    {
        public static void Build(string dir, string gen)
        {
            try
            {
                var data = ScriptableObject.CreateInstance<TrafficData>();
                string path = Path.Combine(dir, "features.json");
                if (File.Exists(path)) ParseRoads(File.ReadAllText(path), data.roads);
                if (data.roads.Count == 0)
                {
                    UnityEngine.Object.DestroyImmediate(data);
                    Debug.Log("FPV Sim: Verkehr: keine befahrbaren Straßen in features.json");
                    return;
                }
                AssetDatabase.CreateAsset(data, gen + "/Verkehr.asset");

                var traffic = new GameObject("Verkehr").AddComponent<Traffic>();
                traffic.data = data;
                traffic.paints = new Material[Traffic.PaintColours.Length];
                for (int i = 0; i < traffic.paints.Length; i++)
                    traffic.paints[i] = Mat("Auto_Lack_" + i, Traffic.PaintColours[i], 0.72f, gen);
                traffic.busPaint = Mat("Auto_Bus", Traffic.BusColour, 0.6f, gen);
                traffic.glass = Mat("Auto_Glas", Traffic.GlassColour, 0.9f, gen);
                traffic.tyre = Mat("Auto_Reifen", Traffic.TyreColour, 0.2f, gen);

                int lanes = traffic.BuildGraph();
                Debug.Log($"FPV Sim: Verkehr: {traffic.carCount} Autos, {lanes} Fahrspuren ({data.roads.Count} Straßen)");
            }
            catch (Exception e)
            {
                Debug.LogWarning("FPV Sim: Verkehr übersprungen: " + e.Message);
            }
        }

        static Material Mat(string name, Color colour, float smooth, string gen)
        {
            var m = SceneBuilder.SaveMat(name, colour, smooth, null, null, gen);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// Reads the "roads" list: objects like
        /// {"kind": "residential", "lanes": 2, "oneway": false, "bridge": false, "tunnel": false, "pts": [[x,y,z],...]}.
        /// JsonUtility cannot read the nested point arrays, so this is parsed by hand. Only drivable roads are kept.
        /// </summary>
        public static void ParseRoads(string json, List<TrafficData.Road> result)
        {
            int i = json.IndexOf("\"roads\"", StringComparison.Ordinal);
            if (i < 0) return;
            i = json.IndexOf('[', i);
            if (i < 0) return;
            i++;
            while (i < json.Length)
            {
                char ch = json[i];
                if (ch == ']') break;
                if (ch != '{') { i++; continue; }
                int end = json.IndexOf('}', i); // road objects contain no nested objects
                if (end < 0) break;
                string obj = json.Substring(i + 1, end - i - 1);
                i = end + 1;

                string kind = Text(obj, "kind");
                if (!TrafficData.IsDrivable(kind)) continue;
                var pts = Points(obj);
                if (pts.Length < 2) continue;
                result.Add(new TrafficData.Road
                {
                    kind = kind,
                    lanes = int.TryParse(Token(obj, "lanes"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? n : 2,
                    oneway = Token(obj, "oneway") == "true",
                    bridge = Token(obj, "bridge") == "true",
                    tunnel = Token(obj, "tunnel") == "true",
                    pts = pts,
                });
            }
        }

        /// <summary>Raw value of a number or boolean field, "" if the field is missing.</summary>
        static string Token(string obj, string key)
        {
            int i = obj.IndexOf("\"" + key + "\"", StringComparison.Ordinal);
            if (i < 0) return "";
            i = obj.IndexOf(':', i);
            if (i < 0) return "";
            int j = i + 1;
            while (j < obj.Length && obj[j] != ',' && obj[j] != '}' && obj[j] != '[') j++;
            return obj.Substring(i + 1, j - i - 1).Trim();
        }

        static string Text(string obj, string key)
        {
            return Token(obj, key).Trim('"');
        }

        static Vector3[] Points(string obj)
        {
            var list = new List<Vector3>();
            int i = obj.IndexOf("\"pts\"", StringComparison.Ordinal);
            if (i < 0) return list.ToArray();
            i = obj.IndexOf('[', i);
            if (i < 0) return list.ToArray();
            i++;
            int depth = 1, count = 0, numStart = -1;
            float x = 0f, y = 0f, z = 0f;
            for (; i < obj.Length && depth > 0; i++)
            {
                char ch = obj[i];
                bool sep = ch == ',' || ch == ']' || ch == '[' || char.IsWhiteSpace(ch);
                if (!sep)
                {
                    if (numStart < 0) numStart = i;
                    continue;
                }
                if (numStart >= 0)
                {
                    float.TryParse(obj.Substring(numStart, i - numStart), NumberStyles.Float, CultureInfo.InvariantCulture, out float f);
                    if (count == 0) x = f; else if (count == 1) y = f; else if (count == 2) z = f;
                    count++;
                    numStart = -1;
                }
                if (ch == '[') { depth++; count = 0; }
                else if (ch == ']')
                {
                    depth--;
                    if (depth == 1 && count >= 3) list.Add(new Vector3(x, y, z));
                    count = 0;
                }
            }
            return list.ToArray();
        }
    }
}
