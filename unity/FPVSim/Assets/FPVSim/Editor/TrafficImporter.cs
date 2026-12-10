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
                    traffic.paints[i] = Mat("Auto_Lack_" + i, Traffic.PaintColours[i], Traffic.PaintSmoothness, gen, Traffic.PaintMetallic);
                traffic.busPaint = Mat("Auto_Bus", Traffic.BusColour, 0.6f, gen);
                traffic.glass = Mat("Auto_Glas", Traffic.GlassColour, Traffic.GlassSmoothness, gen, Traffic.GlassMetallic);
                traffic.tyre = Mat("Auto_Reifen", Traffic.TyreColour, 0.2f, gen);
                traffic.silver = Mat("Auto_Silber", Traffic.SilverColour, Traffic.SilverSmoothness, gen, Traffic.SilverMetallic);
                traffic.tailLight = Mat("Auto_Ruecklicht", Traffic.TailLightColour, Traffic.TailLightSmoothness, gen);

                int lanes = traffic.BuildGraph();
                Debug.Log($"FPV Sim: Verkehr: {traffic.carCount} Autos, {lanes} Fahrspuren ({data.roads.Count} Straßen)");
                BuildParked(dir, traffic);
            }
            catch (Exception e)
            {
                Debug.LogWarning("FPV Sim: Verkehr übersprungen: " + e.Message);
            }
        }

        /// <summary>
        /// Parked cars from parked.json (tools/citypipeline/parking.py): one <see cref="ParkedCars"/> that draws them
        /// instanced with the traffic's paints, and a static box collider per car. Heights come from the street surface
        /// (StreetImporter runs first; the lowest corner, so no wheel hangs in the air).
        /// </summary>
        static void BuildParked(string dir, Traffic traffic)
        {
            string path = Path.Combine(dir, "parked.json");
            if (!File.Exists(path)) return;
            var list = JsonUtility.FromJson<ParkedFile>(WrapRows(File.ReadAllText(path)));
            var root = new GameObject("Parkende Autos");
            var pc = root.AddComponent<ParkedCars>();
            pc.paints = traffic.paints; pc.glass = traffic.glass; pc.tyre = traffic.tyre;
            pc.silver = traffic.silver; pc.tailLight = traffic.tailLight;
            var data = new List<float>();
            var sizes = new Vector3[3]; var centres = new Vector3[3];
            for (int m = 0; m < 3; m++) ParkedCars.ColliderOf(m, out sizes[m], out centres[m]);
            int n = 0;
            foreach (var row in list.cars)
            {
                var c = row.v;
                if (c == null || c.Length < 6) continue;
                int model = Mathf.Clamp((int)c[4], 0, 2);
                var rot = Quaternion.Euler(0f, c[3], 0f);
                // the street surface (not a bridge deck above): lowest of centre and corners, so no wheel hangs in the air
                GroundProbe.SurfaceHeight(c[0], c[2], false, out float y);
                var half = sizes[model] * 0.5f;
                for (int k = 0; k < 4; k++)
                {
                    var corner = new Vector3(c[0], 0f, c[2]) + rot * new Vector3((k & 1) == 0 ? -half.x : half.x, 0f, (k & 2) == 0 ? -half.z : half.z);
                    GroundProbe.SurfaceHeight(corner.x, corner.z, false, out float yc);
                    y = Mathf.Min(y, yc);
                }
                data.AddRange(new[] { c[0], y, c[2], c[3], model, c[5] });
                var go = new GameObject("Auto");
                go.transform.SetParent(root.transform, false);
                go.transform.SetPositionAndRotation(new Vector3(c[0], y, c[2]), rot);
                var box = go.AddComponent<BoxCollider>();
                box.size = sizes[model]; box.center = centres[model];
                go.isStatic = true;
                n++;
            }
            pc.cars = data.ToArray();
            root.isStatic = true;
            Debug.Log($"FPV Sim: {n} parkende Autos");
        }

        [Serializable] class ParkedRow { public float[] v; }
        [Serializable] class ParkedFile { public ParkedRow[] cars; }

        /// <summary>JsonUtility can't read nested arrays: [[..],[..]] -> [{"v":[..]},{"v":[..]}].</summary>
        static string WrapRows(string json)
        {
            int start = json.IndexOf('[');
            var sb = new System.Text.StringBuilder(json.Length + json.Length / 4);
            sb.Append(json, 0, start + 1);
            int depth = 0;
            for (int i = start + 1; i < json.Length; i++)
            {
                char ch = json[i];
                if (ch == '[') { depth++; if (depth == 1) { sb.Append("{\"v\":["); continue; } }
                else if (ch == ']') { if (depth == 1) { depth--; sb.Append("]}"); continue; } if (depth == 0) { sb.Append(json, i, json.Length - i); break; } depth--; }
                sb.Append(ch);
            }
            return sb.ToString();
        }

        static Material Mat(string name, Color colour, float smooth, string gen, float metallic = 0f)
        {
            var m = SceneBuilder.SaveMat(name, colour, smooth, null, null, gen);
            m.SetFloat("_Metallic", metallic);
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
