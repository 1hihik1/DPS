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

        static readonly Color Ink = new Color32(0x12, 0x16, 0x22, 0xFF);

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
                so.FindProperty("surnameText").objectReferenceValue = Child<TMP_Text>(root.transform, "SurnameText");
                so.FindProperty("firstNameText").objectReferenceValue = Child<TMP_Text>(root.transform, "FirstNameText");
                so.FindProperty("patronymicText").objectReferenceValue = Child<TMP_Text>(root.transform, "PatronymicText");
                so.FindProperty("birthDateText").objectReferenceValue = Child<TMP_Text>(root.transform, "BirthDateText");
                so.FindProperty("birthPlaceText").objectReferenceValue = Child<TMP_Text>(root.transform, "BirthPlaceText");
                so.FindProperty("cityText").objectReferenceValue = Child<TMP_Text>(root.transform, "CityText");
                so.FindProperty("issuedText").objectReferenceValue = Child<TMP_Text>(root.transform, "IssuedText");
                so.FindProperty("expiryText").objectReferenceValue = Child<TMP_Text>(root.transform, "ExpiryText");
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

            // Left page. Every value is placed in the blank band between its printed label and the
            // rule the form expects to be written on, so the spread reads like a filled-in booklet
            // instead of a caption block dropped on the page. Bands are measured from the texture.
            Field(parent, font, "SeriesText", 196f, 99f, 410f, 126f, TextAlignmentOptions.Left, false);
            Field(parent, font, "SurnameText", 272f, 138f, 498f, 161f, TextAlignmentOptions.Left, true);
            Field(parent, font, "FirstNameText", 272f, 197f, 498f, 219f, TextAlignmentOptions.Left, true);
            Field(parent, font, "PatronymicText", 272f, 252f, 498f, 277f, TextAlignmentOptions.Left, true);

            // «Дата рождения» owns the right half of the Пол row.
            Field(parent, font, "BirthDateText", 372f, 312f, 498f, 332f, TextAlignmentOptions.Left, false);
            Field(parent, font, "BirthPlaceText", 272f, 365f, 498f, 384f, TextAlignmentOptions.Left, true);

            // Facing page: the registration block has ruled slots of its own. The title and the city
            // are centred on the same axis, the way the printed form lays them out.
            Field(parent, font, "CityText", 590f, 113f, 968f, 136f, TextAlignmentOptions.Center, true);
            Field(parent, font, "IssuedText", 766f, 172f, 952f, 189f, TextAlignmentOptions.Left, false);

            // Below the block the page is watermark only, so «Годен до» gets the whole quarter page.
            // Width, not height, is what caps it here: this is the one field the player must read at
            // arm's length in VR without lifting the booklet to the eye.
            Field(parent, font, "ExpiryText", 590f, 278f, 946f, 420f, TextAlignmentOptions.Center, true);
        }

        // -------------------------------------------------------------- helpers

        /// <summary>
        /// World-space TMP field fitted to a blank band of the texture, given in texture pixels.
        /// The size passed in is a TMP point size, not metres: TMP sizes in its own units and the
        /// RectTransform only clips it, so a band in metres would give sub-pixel glyphs.
        /// </summary>
        static TextMeshPro Field(Transform parent, TMP_FontAsset font, string name,
                                 float px0, float td0, float px1, float td1, TextAlignmentOptions align,
                                 bool bold)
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
            if (bold)
                tmp.fontStyle = FontStyles.Bold;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.enableAutoSizing = true;
            // Bands are about one printed line tall, so the glyphs have to shrink to the width more
            // often than to the height. font_sizeMin is the width-fitting limit; cap it well below
            // the band height so the smallest result still reads at arm's length.
            tmp.fontSizeMax = AutoSize(rect.sizeDelta.y);
            tmp.fontSizeMin = Mathf.Max(0.012f, tmp.fontSizeMax * 0.30f);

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
