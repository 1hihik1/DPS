using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace DPS.EditorTools
{
    /// <summary>
    /// Builds Assets/Prefabs/PassportProp.prefab: the opened booklet handed through the driver's
    /// window. Every typed value sits on a blank band of tex_passport_spread_1 measured from the
    /// texture itself, so no field collides with the pre-printed labels, rules or roundels.
    ///
    /// Front of the booklet is local -Z, the project-wide convention: TMP is read looking along its
    /// own +Z, and Unity's Quad primitive also faces -Z, so a spawn rotation of +90 deg about Y
    /// (the one cashSpawn already uses) turns the spread toward the booth on a car facing +Z.
    /// </summary>
    public static class DPSPassportBuilder
    {
        const string TexPath = "Assets/Art/Decals/tex_passport_spread_1.png";
        const string FontPath = "Assets/Fonts/Arial_Cyrillic SDF.asset";
        const string MatFolder = "Assets/Materials/DPS_FX";
        const string PrefabPath = "Assets/Prefabs/PassportProp.prefab";

        // The art is a 2:1 spread of an opened A6 booklet, so the pair of pages is 280 x 140 mm.
        const float PageW = 0.28f;
        const float PageH = 0.14f;
        const float PageBlockT = 0.005f;
        const float SheetZ = -PageBlockT * 0.5f - 0.0002f;
        const float LabelZ = SheetZ - 0.0012f;

        static readonly Color Ink = new Color(0.15f, 0.12f, 0.11f);

        // Texture is 1024 x 512 pixels and maps 1:1 onto PageW x PageH.
        static float Lx(float px) => -PageW * 0.5f + px * (PageW / 1024f);
        static float Ly(float td) => PageH * 0.5f - td * (PageH / 512f);

        [MenuItem("DPS/Passport - Build Prop Prefab")]
        public static void BuildFromMenu() => Build();

        public static void Build()
        {
            var sheet = Mat("M_PassportPage", "Universal Render Pipeline/Unlit");
            sheet.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath));
            sheet.SetColor("_BaseColor", Color.white);
            sheet.SetFloat("_Cull", 0f);

            var cover = Mat("M_PassportCover", "Universal Render Pipeline/Lit");
            cover.SetColor("_BaseColor", new Color(0.19f, 0.05f, 0.07f));
            cover.SetFloat("_Smoothness", 0.30f);
            cover.SetFloat("_Metallic", 0f);

            var block = Mat("M_PassportBlock", "Universal Render Pipeline/Lit");
            block.SetColor("_BaseColor", new Color(0.88f, 0.83f, 0.76f));
            block.SetFloat("_Smoothness", 0.05f);

            var photo = Mat("M_PassportPhoto", "Universal Render Pipeline/Unlit");
            photo.SetColor("_BaseColor", new Color(0.69f, 0.63f, 0.56f));

            var figure = Mat("M_PassportSilhouette", "Universal Render Pipeline/Unlit");
            figure.SetColor("_BaseColor", new Color(0.44f, 0.40f, 0.37f));

            var root = new GameObject("PassportProp");
            try
            {
                var v = new GameObject("Visuals").transform;
                v.SetParent(root.transform, false);

                // The burgundy board is the back of the booklet, so it sits behind the page block.
                Plate("Cover", v, new Vector3(0f, 0f, PageBlockT * 0.5f + 0.0055f),
                    new Vector3(PageW + 0.005f, PageH + 0.005f, 0.011f), cover);
                Plate("Pages", v, Vector3.zero, new Vector3(PageW, PageH, PageBlockT), block);
                Quad("Spread", v, new Vector3(0f, 0f, SheetZ), new Vector2(PageW, PageH), sheet);

                BuildPhoto(v, photo, figure);
                BuildFields(root.transform);

                var body = root.AddComponent<Rigidbody>();
                body.mass = 0.05f;
                body.isKinematic = true;
                body.useGravity = true;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

                var box = root.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, 0f, 0.0005f);
                box.size = new Vector3(PageW + 0.005f, PageH + 0.005f, PageBlockT + 0.011f);

                var grab = root.AddComponent<XRGrabInteractable>();
                GrabTuning.Apply(grab, throwable: false);
                root.AddComponent<NearOnlyGrabFilter>();

                var item = root.AddComponent<PassportItem>();
                var so = new SerializedObject(item);
                so.FindProperty("grabInteractable").objectReferenceValue = grab;
                so.FindProperty("seriesText").objectReferenceValue = Child<TMP_Text>(root.transform, "SeriesText");
                so.FindProperty("fullNameText").objectReferenceValue = Child<TMP_Text>(root.transform, "FullNameText");
                so.FindProperty("birthText").objectReferenceValue = Child<TMP_Text>(root.transform, "BirthText");
                so.FindProperty("expiryText").objectReferenceValue = Child<TMP_Text>(root.transform, "ExpiryText");
                so.FindProperty("cityText").objectReferenceValue = Child<TMP_Text>(root.transform, "CityText");
                so.ApplyModifiedPropertiesWithoutUndo();

                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    t.gameObject.layer = 0;

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                Debug.Log("[DPS Passport] built " + PrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }

            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ art

        /// <summary>Tinted head-and-shoulders inside the blank insert of the printed photo frame.</summary>
        static void BuildPhoto(Transform parent, Material photo, Material figure)
        {
            // Measured blank insert of the frame: x 44..229, td 136..336.
            var size = new Vector2(Lx(229f) - Lx(44f), Ly(136f) - Ly(336f)) - new Vector2(0.004f, 0.004f);
            var cx = (Lx(44f) + Lx(229f)) * 0.5f;
            var cy = (Ly(136f) + Ly(336f)) * 0.5f;

            Quad("Photo", parent, new Vector3(cx, cy, SheetZ - 0.0001f), size, photo);

            // A passport photo silhouette: a round head on a flat, wide shoulder slab. A second
            // ellipse for the shoulders reads as a big blob, so the body is a rectangle whose top
            // edge is hidden behind the head.
            Ellipse("PhotoHead", parent, new Vector3(cx, cy + size.y * 0.10f, SheetZ - 0.0003f),
                size.x * 0.32f, size.y * 0.32f, figure);
            // Shoulders run flush with the bottom of the insert, the way a real passport photo is
            // cropped, and overlap the jaw so the two shapes read as one figure.
            Quad("PhotoShoulders", parent, new Vector3(cx, cy - size.y * 0.22f, SheetZ - 0.0003f),
                new Vector2(size.x * 0.78f, size.y * 0.56f), figure);
        }

        static void BuildFields(Transform parent)
        {
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);

            // Left page: series and number, in the blank strip under «ПАСПОРТ», left of the roundel
            // (which starts at x 415) and above the printed rule at td 163. Verified ink-free:
            // x 262..405, td 100..124.
            Field(parent, font, "SeriesText", 260f, 100f, 406f, 125f, TextAlignmentOptions.Left);

            // Right page below the registration box, over the faint watermark only. The bands are
            // measured clear of the printed box (bottom rule td 268) and of the «12» roundel, whose
            // ink starts at td 429, so the whole column ends at td 424.
            var name = Field(parent, font, "FullNameText", 592f, 266f, 982f, 306f, TextAlignmentOptions.Center);
            name.fontStyle = FontStyles.Bold;

            Field(parent, font, "BirthText", 592f, 312f, 982f, 332f, TextAlignmentOptions.Center);
            Field(parent, font, "CityText", 592f, 338f, 982f, 358f, TextAlignmentOptions.Center);

            // «Годен до» is one line across the full page width and the tallest thing on the spread:
            // the expiry has to be readable at arm's length in VR, without lifting the booklet to
            // the eye. Width, not height, is what caps it.
            Field(parent, font, "ExpiryText", 592f, 366f, 982f, 424f, TextAlignmentOptions.Center);
        }

        // -------------------------------------------------------------- helpers

        /// <summary>
        /// World-space TMP field fitted to a blank band of the texture, given in texture pixels.
        /// The size passed in is a TMP point size, not metres: TMP sizes in its own units and the
        /// RectTransform only clips it, so a band in metres would give sub-pixel glyphs.
        /// </summary>
        static TextMeshPro Field(Transform parent, TMP_FontAsset font, string name,
                                 float px0, float td0, float px1, float td1, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);

            var rect = go.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(Lx(px1) - Lx(px0), Ly(td0) - Ly(td1));
            go.transform.localPosition = new Vector3((Lx(px0) + Lx(px1)) * 0.5f, (Ly(td0) + Ly(td1)) * 0.5f, LabelZ);
            go.transform.localRotation = Quaternion.identity;

            var tmp = go.AddComponent<TextMeshPro>();
            if (font != null)
            {
                tmp.font = font;
                tmp.fontSharedMaterial = font.material;
            }
            tmp.text = string.Empty;
            tmp.color = Ink;
            tmp.alignment = align;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMax = AutoSize(rect.sizeDelta.y);
            tmp.fontSizeMin = tmp.fontSizeMax * 0.45f;

            var r = go.GetComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return tmp;
        }

        /// <summary>
        /// Tallest point size that fills a band of the given height. Measured on this font, a line's
        /// preferred height is about 0.112 of its point size in the same world units as the
        /// RectTransform, so the cap is band / 0.112 with a little air for the ascenders.
        /// </summary>
        static float AutoSize(float bandHeight) => Mathf.Max(0.004f, bandHeight * 0.9f / 0.112f);

        static T Child<T>(Transform parent, string name) where T : Component
        {
            var t = parent.Find(name);
            return t != null ? t.GetComponent<T>() : null;
        }

        static void Plate(string name, Transform parent, Vector3 localPos, Vector3 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Strip(go);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            Style(go.GetComponent<Renderer>(), mat);
        }

        static void Quad(string name, Transform parent, Vector3 localPos, Vector2 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            Strip(go);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            Style(go.GetComponent<Renderer>(), mat);
        }

        /// <summary>Filled ellipse lying in the paper plane: the cylinder's Y axis becomes the sheet normal.</summary>
        static void Ellipse(string name, Transform parent, Vector3 localPos, float width, float height, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            Strip(go);
            go.transform.SetParent(parent, false);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localPosition = localPos;
            // Cylinder radius is 0.5 and its height is 2, so scale is (width, thickness, height).
            go.transform.localScale = new Vector3(width, 0.0006f, height);
            Style(go.GetComponent<Renderer>(), mat);
        }

        static void Strip(GameObject go)
        {
            var col = go.GetComponent<Collider>();
            if (col != null)
                Object.DestroyImmediate(col);
        }

        static void Style(Renderer r, Material mat)
        {
            if (r == null)
                return;
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        static Material Mat(string name, string shaderName)
        {
            if (!AssetDatabase.IsValidFolder(MatFolder))
                AssetDatabase.CreateFolder("Assets/Materials", "DPS_FX");

            var path = MatFolder + "/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find(shaderName);
            if (mat == null)
            {
                mat = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
