using FPVSim.Core;
using FPVSim.Game;
using NUnit.Framework;
using UnityEngine;

namespace FPVSim.Tests
{
    /// <summary>
    /// The Air65 II model from Blender (Resources/Drones/air65ii): loads, sits where the procedural model sat, keeps the damage states,
    /// the camera on the lens, and stays inside its triangle budget. The procedural model remains as fallback.
    /// </summary>
    public class BlenderDroneTests
    {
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

        static Bounds LocalBounds(Transform root, bool lod0Only)
        {
            var b = new Bounds();
            bool any = false;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(false))
            {
                var n = mf.gameObject.name;
                if (mf.sharedMesh == null || n.Contains("_Blur") || (lod0Only && (n.EndsWith("_L1") || n.EndsWith("_L2")))) continue;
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
        public void Air65_ModelFilesAreThere()
        {
            Assert.IsNotNull(BlenderDroneModel.LoadPrefab("air65ii"), "Resources/Drones/air65ii/air65ii.fbx fehlt");
            var def = BlenderDroneModel.LoadDef("air65ii");
            Assert.Greater(def.materials.Length, 20);
            foreach (var m in def.materials)
                foreach (var t in new[] { m.albedo, m.normal, m.mask })
                    if (!string.IsNullOrEmpty(t))
                        Assert.IsNotNull(Resources.Load<Texture2D>(BlenderDroneModel.Folder("air65ii") + BlenderDroneModel.StripExt(t)), "Textur fehlt: " + t);
        }

        [Test]
        public void Air65_MaterialsKeepTheQueueOfTheTable()
        {
            // The .mat assets written before a build come back from URP's import with queue 2000; the loader must still use the
            // table's 2600 (after the SSAO depth pass), else ambient occlusion paints the small frame dark and speckled.
            var def = BlenderDroneModel.LoadDef("air65ii");
            int n = 0;
            foreach (var d in def.materials)
            {
                if (d == null || d.queue <= 0) continue;
                Assert.AreEqual(d.queue, def.Get("air65ii", d.name).renderQueue, "Queue von " + d.name);
                n++;
            }
            Assert.Greater(n, 20);
        }

        [Test]
        public void Air65_LoadsTheBlenderModelWithLodsInBudget()
        {
            var spec = Presets.Air65II();
            var rig = Make(spec, out var model);
            Assert.IsTrue(rig.FromBlender);
            Assert.IsNotNull(model.GetComponentInChildren<LODGroup>(), "LODGroup");
            Assert.That(rig.TriangleCount, Is.InRange(60000, 160000), "LOD0-Dreiecke");
            // true to scale: 65 mm motor to motor diagonally, 36 mm rings -> 82 mm across the rings; lowest point on the frame's underside
            var b = LocalBounds(model, true);
            Assert.That(b.size.x, Is.InRange(0.078f, 0.090f), "Breite");
            Assert.That(b.size.z, Is.InRange(0.078f, 0.095f), "Laenge");
            Assert.That(b.min.y, Is.EqualTo(-0.2f * spec.frame.height).Within(0.0005f), "Unterkante");
            // four corners with their props over the simulated motors
            int corners = 0;
            foreach (Transform t in model.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith("Corner ")) corners++;
            Assert.AreEqual(4, corners);
        }

        [Test]
        public void Air65_FpvCameraSitsAtTheLens()
        {
            var spec = Presets.Air65II();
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
        public void Air65_BrokenPropAndLostGuardShow()
        {
            var spec = Presets.Air65II();
            var rig = Make(spec, out var model);
            var q = go.GetComponent<QuadController>();
            q.Dyn.PropBroken[2] = true;
            rig.Tick(0.02f);
            int whole = 0, broken = 0;
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Whole" && t.gameObject.activeSelf) whole++;
                if (t.name == "Broken" && t.gameObject.activeSelf) broken++;
            }
            Assert.AreEqual(3, whole);
            Assert.AreEqual(1, broken);
            int guards = 0;
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith("Guard ") && !t.name.StartsWith("Guard broken")) guards++;
            Assert.AreEqual(4, guards, "abnehmbare Ringe");
        }

        [Test]
        public void ProceduralFallbackStays()
        {
            DroneRig.UseBlenderModels = false;
            var rig = Make(Presets.Air65II(), out _);
            Assert.IsFalse(rig.FromBlender);
            Assert.Greater(rig.TriangleCount, 0);
        }
    }
}
