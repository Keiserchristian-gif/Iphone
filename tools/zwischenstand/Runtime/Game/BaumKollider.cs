using System.Collections.Generic;
using UnityEngine;

namespace FPVSim.Game
{
    /// <summary>
    /// Colliders of the new trees, only around the camera: per tree its trunk and thick limbs as capsules (the
    /// shapes come from the Blender trees, baeume.bytes), from a pool of capsule objects. Leaves and twigs do not
    /// collide: a drone flies through a crown and hits the wood. Every quarter second the trees within
    /// <see cref="Radius"/> metres get capsules, the rest give theirs back. -dbgBaumKollider 0 switches them off.
    /// </summary>
    [DisallowMultipleComponent]
    public class BaumKollider : MonoBehaviour
    {
        public float Radius = 70f;
        const float Cell = 25f;
        static readonly bool DebugOff = Quality.DebugArg("-dbgBaumKollider") == 0;

        TreeField.Site[] sites;
        readonly Dictionary<long, List<int>> grid = new Dictionary<long, List<int>>();
        readonly Dictionary<int, List<CapsuleCollider>> active = new Dictionary<int, List<CapsuleCollider>>();
        readonly Stack<CapsuleCollider> pool = new Stack<CapsuleCollider>();
        readonly HashSet<int> wanted = new HashSet<int>();
        readonly List<int> drop = new List<int>();
        Transform root;
        float next;

        public int ActiveTrees => active.Count;

        public void Init(TreeField.Site[] s)
        {
            sites = s;
            grid.Clear();
            for (int i = 0; i < s.Length; i++)
            {
                long k = Key(Mathf.FloorToInt(s[i].pos.x / Cell), Mathf.FloorToInt(s[i].pos.z / Cell));
                if (!grid.TryGetValue(k, out var l)) grid[k] = l = new List<int>();
                l.Add(i);
            }
            if (root == null)
            {
                root = new GameObject("Baumkollider").transform;
                root.SetParent(transform, false);
            }
        }

        static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;

        void Update()
        {
            if (sites == null || DebugOff || Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.25f;
            var cam = Camera.main;
            if (cam == null) return;
            var p = cam.transform.position;
            wanted.Clear();
            int r = Mathf.CeilToInt(Radius / Cell);
            int cx = Mathf.FloorToInt(p.x / Cell), cz = Mathf.FloorToInt(p.z / Cell);
            float r2 = Radius * Radius;
            for (int dx = -r; dx <= r; dx++)
                for (int dz = -r; dz <= r; dz++)
                {
                    if (!grid.TryGetValue(Key(cx + dx, cz + dz), out var l)) continue;
                    foreach (int i in l)
                    {
                        var d = sites[i].pos - p; d.y = 0f;
                        if (d.sqrMagnitude < r2) wanted.Add(i);
                    }
                }
            drop.Clear();
            foreach (var kv in active) if (!wanted.Contains(kv.Key)) drop.Add(kv.Key);
            foreach (int i in drop)
            {
                foreach (var c in active[i]) { c.enabled = false; pool.Push(c); }
                active.Remove(i);
            }
            foreach (int i in wanted) if (!active.ContainsKey(i)) Place(i);
        }

        void Place(int i)
        {
            var s = sites[i];
            var caps = BaumBibliothek.Types[s.type].data.Capsules;
            var list = new List<CapsuleCollider>(caps.Length);
            var m = Matrix4x4.TRS(s.pos, Quaternion.Euler(0f, s.rot * Mathf.Rad2Deg, 0f), new Vector3(s.sxz, s.sy, s.sxz));
            foreach (var c in caps)
            {
                var a = m.MultiplyPoint3x4(new Vector3(c.Ax, c.Ay, c.Az));
                var b = m.MultiplyPoint3x4(new Vector3(c.Bx, c.By, c.Bz));
                float rad = Mathf.Max(0.04f, c.R * s.sxz);
                var len = (b - a).magnitude;
                if (len < 0.05f) continue;
                var col = pool.Count > 0 ? pool.Pop() : NewCapsule();
                var t = col.transform;
                t.position = (a + b) * 0.5f;
                t.rotation = Quaternion.FromToRotation(Vector3.up, (b - a) / len);
                col.radius = rad;
                col.height = len + rad * 2f;
                col.enabled = true;
                list.Add(col);
            }
            active[i] = list;
        }

        CapsuleCollider NewCapsule()
        {
            var go = new GameObject("Ast");
            go.transform.SetParent(root, false);
            go.layer = gameObject.layer;
            var c = go.AddComponent<CapsuleCollider>();
            c.direction = 1;
            return c;
        }

        void OnDisable()
        {
            foreach (var kv in active) foreach (var c in kv.Value) if (c != null) { c.enabled = false; pool.Push(c); }
            active.Clear();
        }
    }
}
