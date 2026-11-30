using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace DPS.EditorTools
{
    /// <summary>Lightweight URP Additive glow (no real-time lights). M_GlowSoft + soft glow quads. Idempotent.</summary>
    public static class DPSArtGlow
    {
        public const string MatFolder = "Assets/Materials/DPS_FX";
        public const string MatPath = MatFolder + "/M_GlowSoft.mat";
        const string GlowName = "DPS_Glow";

        static readonly string[] Fleet =
        {
            "Assets/Prefabs/CarPrefab_VAZ.prefab",
            "Assets/Prefabs/CarPrefab_VAZ06.prefab",
            "Assets/Prefabs/CarPrefab_Niva.prefab",
        };

        public static Material GlowMaterial()
        {
            DPSCarKit.EnsureFolder(MatFolder);
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, MatPath); }
            else if (mat.shader != shader) mat.shader = shader;
            var tex = DPSArtImport.Tex(DPSArtImport.GlowSoft);
            if (tex != null) { mat.SetTexture("_BaseMap", tex); mat.SetTexture("_MainTex", tex); }
            // Additive blending, no depth write.
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 2f); // URP BlendMode.Additive
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.One);
            mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
            mat.SetFloat("_BlendOp", 0f);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_AlphaClip", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.EnableKeyword("_BLENDMODE_ADD"); // URP Particles Unlit additive
            mat.renderQueue = (int)RenderQueue.Transparent + 50;
            mat.SetColor("_BaseColor", Color.white);
            mat.SetColor("_Color", Color.white);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Subtle soft glow on headlights (all cars) + booth lamp/beacon. 0 real-time lights.</summary>
        public static void Build()
        {
            var mat = GlowMaterial();
            // Headlight glow on the 3 cars (edit prefab contents, not the asset in-place).
            foreach (var p in Fleet)
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(p) == null) continue;
                var contents = PrefabUtility.LoadPrefabContents(p);
                try
                {
                    var col = new Color(1f, 0.93f, 0.7f, 0.25f);
                    if (FindHeadlights(contents.transform, out var hl, out var hr))
                    {
                        MakeGlow(contents.transform, "Headlight_L", hl, Vector3.forward, 0.32f, col, mat, true);
                        MakeGlow(contents.transform, "Headlight_R", hr, Vector3.forward, 0.32f, col, mat, true);
                    }
                    else Debug.LogWarning("[DPSArt] no headlight renderer found in " + p);
                    PrefabUtility.SaveAsPrefabAsset(contents, p);
                }
                finally { PrefabUtility.UnloadPrefabContents(contents); }
            }
            AssetDatabase.SaveAssets();

            // Booth ceiling lamp + roof beacon (scene).
            var boothLight = GameObject.Find("DPS_World/Booth/BoothLight");
            if (boothLight != null)
                MakeGlow(boothLight.transform, "LampGlow", new Vector3(0f, -0.02f, 0f), Vector3.down, 0.5f, new Color(1f, 0.9f, 0.6f, 0.5f), mat, false);
            var beacon = GameObject.Find("DPS_World/Booth/BeaconLight");
            if (beacon != null)
                MakeGlow(beacon.transform, "BeaconGlow", new Vector3(0f, 0.05f, 0f), Vector3.up, 0.35f, new Color(0.6f, 0.7f, 1f, 0.45f), mat, false);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        }

        /// <summary>Left/right headlight lens centers (root-local) from M_*Headlight mesh vertices; glow sits 2.5 cm in front.</summary>
        static bool FindHeadlights(Transform root, out Vector3 left, out Vector3 right)
        {
            left = right = Vector3.zero;
            Vector3 lMin = Vector3.positiveInfinity, lMax = Vector3.negativeInfinity, rMin = lMin, rMax = lMax;
            int nl = 0, nr = 0;
            var w2l = root.worldToLocalMatrix;
            foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var m = mr.sharedMaterial;
                if (m == null || m.name.IndexOf("Headlight", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                var mf = mr.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
                var l2r = w2l * mr.transform.localToWorldMatrix;
                foreach (var v in mf.sharedMesh.vertices)
                {
                    var p = l2r.MultiplyPoint3x4(v);
                    if (p.z < 0f) continue; // front only
                    if (p.x < 0f) { lMin = Vector3.Min(lMin, p); lMax = Vector3.Max(lMax, p); nl++; }
                    else { rMin = Vector3.Min(rMin, p); rMax = Vector3.Max(rMax, p); nr++; }
                }
            }
            if (nl == 0 || nr == 0) return false;
            // vertices give per-side X; renderer bounds give robust lens Y center and front-most Z.
            Bounds wb = default; bool hb = false;
            foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var m = mr.sharedMaterial;
                if (m == null || m.name.IndexOf("Headlight", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (!hb) { wb = mr.bounds; hb = true; } else wb.Encapsulate(mr.bounds);
            }
            var c = w2l.MultiplyPoint3x4(wb.center); var mx = w2l.MultiplyPoint3x4(wb.max);
            left = new Vector3((lMin.x + lMax.x) * 0.5f, c.y, mx.z + 0.025f);
            right = new Vector3((rMin.x + rMax.x) * 0.5f, c.y, mx.z + 0.025f);
            return true;
        }

        static void MakeGlow(Transform parent, string name, Vector3 localPos, Vector3 facing, float size,
            Color color, Material mat, bool onPrefab)
        {
            string full = GlowName + "_" + name;
            var old = parent.Find(full);
            GameObject go;
            if (old != null) go = old.gameObject;
            else
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                go.name = full;
                var col = go.GetComponent<Collider>();
                if (col != null) Object.DestroyImmediate(col);
                go.transform.SetParent(parent, false);
            }
            go.transform.localPosition = localPos;
            // Unity Quad's visible face is its -Z side: point quad forward opposite to 'facing'.
            go.transform.localRotation = Quaternion.LookRotation(-facing);
            go.transform.localScale = new Vector3(size, size, size);
            var r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            // tint per-instance
            var mpb = new MaterialPropertyBlock();
            r.GetPropertyBlock(mpb);
            mpb.SetColor("_BaseColor", color);
            mpb.SetColor("_Color", color);
            r.SetPropertyBlock(mpb);
        }
    }
}
