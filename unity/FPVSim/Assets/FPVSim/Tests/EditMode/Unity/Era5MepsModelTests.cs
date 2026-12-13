using FPVSim.Core;
using FPVSim.Game;
using NUnit.Framework;
using UnityEngine;

namespace FPVSim.Tests
{
    /// <summary>
    /// The ERA 5 O4 MEPS model from Blender (Resources/Drones/era5meps, tools/drohnen/era5): loads with four LOD levels, true to scale,
    /// motor bells spin with the props, damage states, camera on the lens. The old ERA 5 (era5) stays procedural.
    /// </summary>
    public class Era5MepsModelTests
    {
        const string Id = "era5meps";
        GameObject go;

        [TearDown]
        public void TearDown()
        {
            DroneRig.UseBlenderModels = true;
            if (go != null) Object.DestroyImmediate(go);
            BlenderDroneModel.ClearCache();
        }

        DroneRig Make(QuadSpec spec, out Transform model)
        {
            go = new GameObject("Quad test");
            go.AddComponent<Rigidbody>();
            var q = go.AddComponent<QuadController>();
            q.Init(spec, null);
            model = new GameObject("Model").transform;
            model.SetParent(go.transform, false);
            return DroneRig.Create(q, model);
        }

        static Bounds LocalBounds(Transform root)
        {
            var b = new Bounds();
            bool any = false;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(false))
            {
                var n = mf.gameObject.name;
                var r = mf.GetComponent<Renderer>();
                if (mf.sharedMesh == null || r == null || !r.enabled || n.Contains("_Blur") || n.Contains("_Broken")) continue;
                if (n.EndsWith("_L1") || n.EndsWith("_L2") || n.EndsWith("_L3")) continue;
                bool prop = false;                          // spinning props: their rotated mesh bounds would overstate the size
                for (var a = mf.transform; a != null && a != root; a = a.parent) prop |= a.name.StartsWith("Propeller_");
                if (prop) continue;
                var mb = mf.sharedMesh.bounds;
                var M = root.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                for (int k = 0; k < 8; k++)
                {
                    var p = M.MultiplyPoint3x4(new Vector3((k & 1) == 0 ? mb.min.x : mb.max.x, (k & 2) == 0 ? mb.min.y : mb.max.y, (k & 4) == 0 ? mb.min.z : mb.max.z));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            return b;
        }

        [Test]
        public void Era5Meps_ModelFilesAreThere()
        {
            Assert.IsNotNull(BlenderDroneModel.LoadPrefab(Id), "Resources/Drones/era5meps/era5meps.fbx fehlt");
            var def = BlenderDroneModel.LoadDef(Id);
            Assert.Greater(def.materials.Length, 20);
            Assert.AreEqual(4, def.lodHeights.Length, "vier LOD-Stufen");
            foreach (var m in def.materials)
                foreach (var t in new[] { m.albedo, m.normal, m.mask })
                    if (!string.IsNullOrEmpty(t))
                        Assert.IsNotNull(Resources.Load<Texture2D>(BlenderDroneModel.Folder(Id) + BlenderDroneModel.StripExt(t)), "Textur fehlt: " + t);
        }

        [Test]
        public void Era5Meps_LoadsWithFourLodsTrueToScale()
        {
            var spec = Presets.Era5Meps();
            var rig = Make(spec, out var model);
            Assert.IsTrue(rig.FromBlender);
            var lg = model.GetComponentInChildren<LODGroup>();
            Assert.IsNotNull(lg, "LODGroup");
            Assert.AreEqual(4, lg.lodCount, "LOD0 bis LOD3");
            Assert.That(rig.TriangleCount, Is.InRange(150000, 260000), "LOD0-Dreiecke (Ziel 150 000 bis 250 000)");
            // without props: 2 x 77 mm motor offsets plus skids (186.6 mm), length from the camera skid to the antenna tips (225.9 mm);
            // lowest point on the origin's underside
            var b = LocalBounds(model);
            Assert.That(b.size.x, Is.InRange(0.180f, 0.195f), "Breite ohne Propeller");
            Assert.That(b.size.z, Is.InRange(0.215f, 0.235f), "Laenge ohne Propeller");
            Assert.That(b.min.y, Is.EqualTo(-0.2f * spec.frame.height).Within(0.0005f), "Unterkante");
            int corners = 0;
            foreach (Transform t in model.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith("Corner ")) corners++;
            Assert.AreEqual(4, corners);
        }

        [Test]
        public void Era5Meps_MotorBellsSpinWithTheProps()
        {
            Make(Presets.Era5Meps(), out var model);
            int hubs = 0;
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.Contains("_Hub_L0")) continue;
                hubs++;
                Assert.IsTrue(t.parent.name.StartsWith("Propeller_"), t.name + " haengt nicht am Propeller-Drehpunkt");
            }
            Assert.AreEqual(4, hubs, "vier Glocken");
            int stators = 0;
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith("Motor2207_") && t.name.EndsWith("_L0")) stators++;
            Assert.AreEqual(4, stators, "vier feste Statoren");
        }

        [Test]
        public void Era5Meps_FpvCameraSitsAtTheLens()
        {
            var spec = Presets.Era5Meps();
            Make(spec, out var model);
            Transform lens = null;
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) if (t.name == "FPV_Camera") lens = t;
            Assert.IsNotNull(lens);
            var p = go.transform.InverseTransformPoint(lens.position);
            Assert.That(p.z, Is.EqualTo(spec.frame.cameraForward).Within(0.002f), "vorn");
            Assert.That(p.y, Is.EqualTo(spec.frame.cameraUp).Within(0.002f), "oben");
            Assert.That(Mathf.Abs(p.x), Is.LessThan(0.001f));
        }

        [Test]
        public void Era5Meps_BrokenPropShowsAndCollidersAreHidden()
        {
            var rig = Make(Presets.Era5Meps(), out var model);
            var q = go.GetComponent<QuadController>();
            q.Dyn.PropBroken[1] = true;
            rig.Tick(0.02f);
            int whole = 0, broken = 0;
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Whole" && t.gameObject.activeSelf) whole++;
                if (t.name == "Broken" && t.gameObject.activeSelf) broken++;
            }
            Assert.AreEqual(3, whole);
            Assert.AreEqual(1, broken);
            int colliders = 0;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                if (r.gameObject.name.StartsWith("Collider")) { colliders++; Assert.IsFalse(r.enabled, r.gameObject.name + " sichtbar"); }
            Assert.Greater(colliders, 0, "eigene Kollisionsformen");
        }

        [Test]
        public void Era5_OldModelStaysProcedural()
        {
            var rig = Make(Presets.Era5(), out _);
            Assert.IsFalse(rig.FromBlender, "era5 hat kein Blender-Modell, bleibt prozedural");
            Assert.Greater(rig.TriangleCount, 0);
            Object.DestroyImmediate(go);
            DroneRig.UseBlenderModels = false;
            var fallback = Make(Presets.Era5Meps(), out _);
            Assert.IsFalse(fallback.FromBlender);
            Assert.Greater(fallback.TriangleCount, 0, "prozeduraler Ersatz fuer era5meps");
        }
    }
}
