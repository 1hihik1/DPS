using System.Collections.Generic;
using UnityEngine;

namespace DPS.EditorTools
{
    // Raycast test: which city meshes are fully hidden behind other city meshes from the booth area.
    public static class DPSCityVisibility
    {
        static readonly Vector3[] Eyes =
        {
            new Vector3(-2.8f, 1.55f, 0f), new Vector3(-2.8f, 1.9f, 4.5f), new Vector3(-2.8f, 1.9f, -4.5f),
            new Vector3(1.5f, 1.7f, 0f), new Vector3(-6.5f, 1.7f, 0f), new Vector3(0f, 1.7f, 3f), new Vector3(0f, 1.7f, -3f)
        };

        public static HashSet<MeshRenderer> FindHidden(List<MeshRenderer> occluders, List<MeshRenderer> targets)
        {
            var cols = new Dictionary<Collider, MeshRenderer>();
            var hidden = new HashSet<MeshRenderer>();
            try
            {
                foreach (var r in occluders)
                {
                    var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                    var mc = r.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mesh;
                    cols[mc] = r;
                }
                Physics.SyncTransforms();
                foreach (var r in targets)
                    if (!IsVisible(r, cols)) hidden.Add(r);
            }
            finally
            {
                foreach (var c in cols.Keys) Object.DestroyImmediate(c);
            }
            return hidden;
        }

        static bool IsVisible(MeshRenderer r, Dictionary<Collider, MeshRenderer> cols)
        {
            var b = r.bounds;
            for (int s = 0; s < 27; s++)
            {
                var f = new Vector3(s % 3 - 1, (s / 3) % 3 - 1, s / 9 - 1) * 0.9f;
                var p = b.center + Vector3.Scale(b.extents, f);
                foreach (var e in Eyes)
                    if (!IsBlocked(e, p, r, cols)) return true;
            }
            return false;
        }

        static bool IsBlocked(Vector3 eye, Vector3 p, MeshRenderer self, Dictionary<Collider, MeshRenderer> cols)
        {
            var dir = p - eye;
            float len = dir.magnitude;
            if (len < 1.5f) return false;
            foreach (var h in Physics.RaycastAll(eye, dir / len, len - 1f, ~0, QueryTriggerInteraction.Ignore))
                if (cols.TryGetValue(h.collider, out var o) && o != self) return true;
            return false;
        }
    }
}
