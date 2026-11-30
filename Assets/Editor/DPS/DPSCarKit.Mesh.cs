using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace DPS.EditorTools
{
    public static partial class DPSCarKit
    {
        /// <summary>
        /// Mounts the fbx under Visuals: strips junk/hidden parts, splits multi-material meshes into one renderer per
        /// material (so the paint property block never tints glass/trim), then normalizes length.
        /// extract("mesh|material", rawTriCentre) returns a tag to move that triangle into a separate renderer (e.g. a roof rack).
        /// </summary>
        public static Transform Mount(Transform root, string modelPath, string name, float length, string splitAsset,
            System.Func<string, Vector3, string> extract, params string[] strip)
        {
            var model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(modelPath), root.Find("Visuals"), false).transform;
            model.name = name;
            foreach (var c in model.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var l in model.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(l);
            foreach (var c in model.GetComponentsInChildren<Camera>(true)) Object.DestroyImmediate(c);
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
                if (mf != null && (System.Array.IndexOf(strip, mf.name) >= 0 || ((mf.sharedMesh == null || mf.sharedMesh.vertexCount == 0) && mf.transform.childCount == 0)))
                    Object.DestroyImmediate(mf.gameObject);
            Split(model, splitAsset, extract);

            var rs = model.GetComponentsInChildren<Renderer>(true);
            RawB = rs[0].bounds;
            foreach (var r in rs) RawB.Encapsulate(r.bounds);
            Scale = length / RawB.size.z;
            Origin = new Vector3(RawB.center.x, RawB.min.y, RawB.max.z);
            model.localPosition = P(0f, 0f, 0f);
            model.localScale = Vector3.one * Scale;
            return model;
        }

        static void Split(Transform model, string assetPath, System.Func<string, Vector3, string> extract)
        {
            var meshes = new List<Mesh>();
            foreach (var mr in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mf = mr.GetComponent<MeshFilter>();
                var src = mf != null ? mf.sharedMesh : null;
                if (src == null) continue;
                var toRaw = model.worldToLocalMatrix * mr.transform.localToWorldMatrix;
                var v = src.vertices;
                var hasExtract = false;
                var mats = mr.sharedMaterials;
                var parts = new List<KeyValuePair<string, int[]>>();
                for (var s = 0; s < src.subMeshCount; s++)
                {
                    // Triangles are grouped by tag: null keeps the material name, any other tag becomes its own renderer.
                    var groups = new Dictionary<string, List<int>>();
                    var tris = src.GetTriangles(s);
                    for (var k = 0; k < tris.Length; k += 3)
                    {
                        var a = toRaw.MultiplyPoint3x4(v[tris[k]]); var b = toRaw.MultiplyPoint3x4(v[tris[k + 1]]); var c = toRaw.MultiplyPoint3x4(v[tris[k + 2]]);
                        var tag = extract != null ? extract(mr.name + "|" + mats[s].name, (a + b + c) / 3f) : null;
                        if (tag != null) hasExtract = true;
                        var key = mr.name + "|" + (tag ?? mats[s].name);
                        if (!groups.TryGetValue(key, out var list)) groups[key] = list = new List<int>();
                        list.Add(tris[k]); list.Add(tris[k + 1]); list.Add(tris[k + 2]);
                    }
                    foreach (var g in groups) parts.Add(new KeyValuePair<string, int[]>(g.Key, g.Value.ToArray()));
                }
                if (src.subMeshCount < 2 && !hasExtract) continue;

                foreach (var p in parts)
                {
                    var m = SubMesh(src, p.Value);
                    m.name = p.Key;
                    meshes.Add(m);
                    var go = new GameObject(p.Key);
                    go.transform.SetParent(mr.transform, false);
                    go.AddComponent<MeshFilter>().sharedMesh = m;
                    var matName = p.Key.Substring(p.Key.IndexOf('|') + 1);
                    var mat = System.Array.Find(mats, x => x != null && x.name == matName);
                    go.AddComponent<MeshRenderer>().sharedMaterial = mat != null ? mat : mats[0];
                }
                Object.DestroyImmediate(mr);
                Object.DestroyImmediate(mf);
            }

            EnsureFolder(assetPath.Substring(0, assetPath.LastIndexOf('/')));
            AssetDatabase.DeleteAsset(assetPath);
            if (meshes.Count == 0) return;
            AssetDatabase.CreateAsset(meshes[0], assetPath);
            for (var i = 1; i < meshes.Count; i++) AssetDatabase.AddObjectToAsset(meshes[i], assetPath);
        }

        static Mesh SubMesh(Mesh src, int[] tris)
        {
            var v = src.vertices; var n = src.normals; var uv = src.uv;
            var map = new Dictionary<int, int>();
            var V = new List<Vector3>(); var N = new List<Vector3>(); var U = new List<Vector2>();
            var T = new int[tris.Length];
            for (var k = 0; k < tris.Length; k++)
            {
                if (!map.TryGetValue(tris[k], out var j))
                {
                    j = V.Count; map[tris[k]] = j; V.Add(v[tris[k]]);
                    if (n.Length > 0) N.Add(n[tris[k]]);
                    if (uv.Length > 0) U.Add(uv[tris[k]]);
                }
                T[k] = j;
            }
            var m = new Mesh { indexFormat = V.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(V);
            if (U.Count > 0) m.SetUVs(0, U);
            m.SetTriangles(T, 0);
            if (N.Count > 0) m.SetNormals(N); else m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        public static int Triangles(Transform model)
        {
            var t = 0;
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null) t += (int)(mf.sharedMesh.GetIndexCount(0) / 3);
            return t;
        }
    }
}
