using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace DPS.EditorTools
{
    public static class DPSCityOptimizer
    {
        const string MatFolder = "Assets/Materials/DPS_City";
        const float CullDistance = 105f;
        const float FarClip = 110f;
        const float ClutterSize = 2.5f;
        const float ClutterDistance = 25f;
        const string TreeMaterial = "Material.219";
        static readonly Bounds Corridor = MakeBounds(-4.4f, 2.2f, 0.15f, 6f, -37f, 42f);
        static readonly Color PineGreen = new Color(0.08f, 0.18f, 0.10f);
        static readonly Color GroundColor = new Color(0.05f, 0.06f, 0.055f);

        static Bounds MakeBounds(float x0, float x1, float y0, float y1, float z0, float z1)
        {
            var b = new Bounds();
            b.SetMinMax(new Vector3(x0, y0, z0), new Vector3(x1, y1, z1));
            return b;
        }

        [MenuItem("DPS/Optimize City For Quest")]
        public static void Optimize()
        {
            var root = GameObject.Find("DPS_City");
            if (root == null) { Debug.LogError("[DPSCityOptimizer] DPS_City not found"); return; }

            int stripped = StripComponents(root);
            var ground = EnsureGround(root);
            int corridor = 0, culled = 0, clutter = 0, empty = 0, matsConverted = 0;
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var matMap = new Dictionary<Material, Material>();
            var kept = new List<MeshRenderer>();
            var solids = new List<MeshRenderer>();

            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                if (r.gameObject == ground || !(r is MeshRenderer mr)) continue;
                var mesh = r.GetComponent<MeshFilter>() ? r.GetComponent<MeshFilter>().sharedMesh : null;
                if (mesh == null || mesh.vertexCount == 0) { Disable(r); empty++; continue; }
                r.gameObject.SetActive(true);
                var b = r.bounds;
                float dist = Vector3.Distance(b.ClosestPoint(Vector3.zero), Vector3.zero);
                bool flatGround = b.size.y < 0.6f || Mathf.Max(b.size.x, b.size.z) > 15f;
                float maxSize = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                if (!flatGround && b.Intersects(Corridor) && maxSize < 30f) { Disable(r); corridor++; continue; }
                if (dist > CullDistance) { Disable(r); culled++; continue; }
                if (b.size.magnitude < ClutterSize && dist > ClutterDistance) { Disable(r); clutter++; continue; }
                kept.Add(mr);
                if (b.size.y >= 0.6f) solids.Add(mr);
            }

            var hidden = DPSCityVisibility.FindHidden(kept, solids);
            foreach (var r in hidden) Disable(r);

            foreach (var r in kept)
            {
                if (hidden.Contains(r)) continue;
                var b = r.bounds;
                bool isTree = IsTree(r.name) || System.Array.Exists(r.sharedMaterials, m => m != null && m.name.StartsWith(TreeMaterial));
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                    mats[i] = GetEditableMaterial(mats[i], lit, isTree, matMap, ref matsConverted);
                r.sharedMaterials = mats;
                var flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic;
                if (b.size.x >= 4f && b.size.y >= 4f && b.size.z >= 4f) flags |= StaticEditorFlags.OccluderStatic;
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, flags);
            }

            PlaceGround(root, ground);

            var cam = Camera.main;
            if (cam != null)
            {
                Undo.RecordObject(cam, "DPS city camera");
                cam.farClipPlane = FarClip;
                cam.useOcclusionCulling = true;
                EditorUtility.SetDirty(cam);
            }

            AssetDatabase.SaveAssets();
            StaticOcclusionCulling.smallestOccluder = 4f;
            StaticOcclusionCulling.smallestHole = 0.5f;
            StaticOcclusionCulling.backfaceThreshold = 100f;
            EditorSceneManager.MarkSceneDirty(root.scene);
            bool oc = StaticOcclusionCulling.Compute();

            Debug.Log($"[DPSCityOptimizer] stripped={stripped} corridor={corridor} distance={culled} clutter={clutter} " +
                      $"hidden={hidden.Count} empty={empty} kept={kept.Count - hidden.Count} materials={matMap.Count} " +
                      $"converted={matsConverted} groundY={ground.transform.position.y:F3} occlusion={(oc ? "baked" : "FAILED")}");
        }

        static void Disable(Renderer r)
        {
            GameObjectUtility.SetStaticEditorFlags(r.gameObject, 0);
            r.gameObject.SetActive(false);
        }

        static void PlaceGround(GameObject root, GameObject ground)
        {
            float minY = float.MaxValue;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (r.gameObject == ground) continue;
                var b = r.bounds;
                bool flat = b.size.y < 0.6f && Mathf.Max(b.size.x, b.size.z) > 2f;
                if (flat && b.min.y > -2f && b.min.y < 1f && Vector3.Distance(b.ClosestPoint(Vector3.zero), Vector3.zero) < 60f)
                    minY = Mathf.Min(minY, b.min.y);
            }
            if (minY == float.MaxValue) minY = -0.1f;
            ground.transform.position = new Vector3(0f, minY - 0.25f - 0.05f, 0f);
        }

        static int StripComponents(GameObject root)
        {
            int n = 0;
            var types = new[] { typeof(Collider), typeof(Light), typeof(Camera), typeof(AudioListener), typeof(Animator) };
            foreach (var t in types)
                foreach (var c in root.GetComponentsInChildren(t, true))
                { Object.DestroyImmediate(c); n++; }
            return n;
        }

        static bool IsTree(string name)
        {
            var n = name.ToLowerInvariant();
            return n.Contains("tree") || n.Contains("pine") || n.Contains("spruce") || n.Contains("foliage");
        }

        static Material GetEditableMaterial(Material src, Shader lit, bool isTree, Dictionary<Material, Material> map, ref int converted)
        {
            if (src == null) return null;
            string baseName = src.name.EndsWith("_tree") ? src.name.Substring(0, src.name.Length - 5) : src.name;
            string srcPath = AssetDatabase.GetAssetPath(src);
            bool userMat = srcPath.StartsWith("Assets/") && srcPath.EndsWith(".mat") && !srcPath.StartsWith(MatFolder);
            Material m = userMat && !isTree ? src : null;
            if (m == null)
            {
                string path = $"{MatFolder}/{Sanitize(baseName)}{(isTree ? "_tree" : "")}.mat";
                m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null) { EnsureFolder(); m = new Material(src); AssetDatabase.CreateAsset(m, path); }
            }
            if (!map.ContainsKey(m)) { ProcessMaterial(m, lit, isTree, ref converted); map[m] = m; }
            return m;
        }

        static void ProcessMaterial(Material m, Shader lit, bool isTree, ref int converted)
        {
            bool bad = m.shader == null || m.shader.name == "Hidden/InternalErrorShader" || !m.shader.name.StartsWith("Universal Render Pipeline");
            if (bad && lit != null)
            {
                Color c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
                Texture t = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
                m.shader = lit;
                m.SetColor("_BaseColor", c);
                if (t != null) m.SetTexture("_BaseMap", t);
                converted++;
            }
            m.enableInstancing = true;
            if (m.HasProperty("_BaseColor"))
            {
                var c = m.GetColor("_BaseColor");
                Color.RGBToHSV(c, out float h, out float s, out float v);
                bool paleGrey = s < 0.15f && v > 0.6f;
                if (isTree && (paleGrey || m.GetTexture("_BaseMap") == null)) c = new Color(PineGreen.r, PineGreen.g, PineGreen.b, c.a);
                else if (v > 0.75f)
                    c = Color.HSVToRGB(h, Mathf.Min(s, 0.6f), 0.75f);
                m.SetColor("_BaseColor", c);
            }
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", Mathf.Min(m.GetFloat("_Smoothness"), 0.4f));
            EditorUtility.SetDirty(m);
        }

        static GameObject EnsureGround(GameObject root)
        {
            var t = root.transform.Find("CityGroundBackdrop");
            GameObject go = t != null ? t.gameObject : GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "CityGroundBackdrop";
            go.transform.SetParent(root.transform, false);
            go.transform.rotation = Quaternion.identity;
            go.transform.localScale = new Vector3(300f, 0.1f, 300f);
            var col = go.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
            string path = $"{MatFolder}/CityGroundBackdrop.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { EnsureFolder(); mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, path); }
            mat.SetColor("_BaseColor", GroundColor);
            mat.SetFloat("_Smoothness", 0.05f);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
            return go;
        }

        static void EnsureFolder()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
            if (!AssetDatabase.IsValidFolder(MatFolder)) AssetDatabase.CreateFolder("Assets/Materials", "DPS_City");
        }

        static string Sanitize(string s)
        {
            foreach (var c in System.IO.Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s;
        }
    }
}
