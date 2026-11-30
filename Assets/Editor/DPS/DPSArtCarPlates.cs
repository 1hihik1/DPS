using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace DPS.EditorTools
{
    /// <summary>
    /// Adds ui_plate_bg backing behind front+rear TMP plates on all cars and keeps text sharp black,
    /// centered in the left ~76% so it never overlaps the right ~22% divider + RUS flag. Idempotent.
    /// </summary>
    public static class DPSArtCarPlates
    {
        public const string PlateBgPath = DPSArtImport.PlateBg;
        public const string MatFolder = "Assets/Materials/DPS_FX";
        public const string MatPath = MatFolder + "/M_PlateBg.mat";
        const string BgName = "PlateBg";

        static readonly string[] Fleet =
        {
            "Assets/Prefabs/CarPrefab_VAZ.prefab",
            "Assets/Prefabs/CarPrefab_VAZ06.prefab",
            "Assets/Prefabs/CarPrefab_Niva.prefab",
        };

        public static void ApplyPlateBackingFleet()
        {
            var mat = PlateMaterial();
            foreach (var p in Fleet)
            {
                if (!System.IO.File.Exists(System.IO.Path.GetFullPath(p)) && AssetDatabase.LoadAssetAtPath<GameObject>(p) == null) continue;
                var contents = PrefabUtility.LoadPrefabContents(p);
                try { ApplyPlateBacking(contents, mat); PrefabUtility.SaveAsPrefabAsset(contents, p); }
                finally { PrefabUtility.UnloadPrefabContents(contents); }
            }
            AssetDatabase.SaveAssets();
        }

        public static void ApplyPlateBacking(GameObject root) => ApplyPlateBacking(root, PlateMaterial());

        public static void ApplyPlateBacking(GameObject root, Material mat)
        {
            if (root == null) return;
            foreach (var t in root.GetComponentsInChildren<TMP_Text>(true))
            {
                if (t.name != "FrontPlateText" && t.name != "RearPlateText") continue;
                StylePlate(t);
                BuildBacking(t, mat);
            }
        }

        static void StylePlate(TMP_Text t)
        {
            t.color = Color.black;
            t.alignment = TextAlignmentOptions.Center;
            t.enableAutoSizing = true;
            t.fontSizeMin = 0.01f;
            t.fontSizeMax = Mathf.Max(t.fontSizeMax, 0.75f);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            // keep text inside left ~76%; right ~24% reserved for the ui_plate_bg divider + RUS flag.
            var rt = t.rectTransform;
            float w = rt.rect.width;
            float right = w * 0.24f + w * 0.01f;
            t.margin = new Vector4(w * 0.02f, rt.rect.height * 0.06f, right, rt.rect.height * 0.06f);
            // sharp black text on top of backing
            var mr = t.GetComponent<MeshRenderer>();
            if (mr != null) { mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false; }
        }

        static void BuildBacking(TMP_Text t, Material mat)
        {
            var old = t.transform.Find(BgName);
            GameObject go;
            if (old != null) go = old.gameObject;
            else
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                go.name = BgName;
                var col = go.GetComponent<Collider>();
                if (col != null) Object.DestroyImmediate(col);
                go.transform.SetParent(t.transform, false);
            }
            // TMP text is read looking along +forward, so local -Z is toward the viewer: backing goes +Z (behind) by 4 mm.
            go.transform.localPosition = new Vector3(0f, 0f, 0.004f);
            go.transform.localRotation = Quaternion.identity;
            var rt = t.rectTransform;
            float w = rt.rect.width, h = rt.rect.height;
            // ui_plate_bg is 4:1; fit it around the plate, slightly proud.
            float bw = w * 1.14f, bh = bw / 4f;
            bh = Mathf.Max(bh, h * 1.25f);
            go.transform.localScale = new Vector3(bw, bh, 1f);
            var r = go.GetComponent<Renderer>();
            if (r != null) { r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; }
        }

        public static Material PlateMaterial()
        {
            DPSCarKit.EnsureFolder(MatFolder);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
            if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, MatPath); }
            else if (mat.shader != shader) mat.shader = shader;
            var tex = DPSArtImport.Tex(PlateBgPath);
            if (tex != null) mat.SetTexture("_BaseMap", tex);
            if (tex != null) mat.SetTexture("_MainTex", tex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetColor("_Color", Color.white);
            mat.SetFloat("_Surface", 0f);
            mat.SetFloat("_ZWrite", 1f);
            mat.SetFloat("_Smoothness", 0.1f);
            mat.SetFloat("_Metallic", 0f);
            mat.renderQueue = -1;
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
