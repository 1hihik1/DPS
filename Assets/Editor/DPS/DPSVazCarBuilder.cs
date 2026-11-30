using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace DPS.EditorTools
{
    /// <summary>
    /// Builds Assets/Prefabs/CarPrefab_VAZ.prefab: a copy of CarPrefab (every gameplay component kept) whose
    /// procedural shell is replaced by vaz2.fbx. Idempotent; CarPrefab itself is never modified.
    /// Hard-coded points are in raw vaz2.fbx space (+Z forward, driver on -X), measured with raycasts.
    /// </summary>
    public static class DPSVazCarBuilder
    {
        const string SourcePath = "Assets/Prefabs/CarPrefab.prefab";
        const string TargetPath = "Assets/Prefabs/CarPrefab_VAZ.prefab";
        const string ModelPath = "Assets/Models/Cars/vaz2.fbx";
        const string MatFolder = "Assets/Materials/DPS_VAZ";
        const string ScenePath = "Assets/Scenes/DPS_Game.unity";
        const float TargetLength = 4.3f; // CarPrefab is 4.33 m; a real VAZ-2101 is 4.1-4.3 m.
        const float BackShift = 0.32f;   // extra gap between the front bumper and the closed barrier

        // Artist names are misleading: "Door hend.002" / "Interior.003" are the front door skins, "Interior.004" the right door glass.
        static readonly string[] PaintParts = { "Body", "Body.001", "Body.003", "Door.001", "Door.004", "Door.007", "Hood", "Door hend.002", "Interior.003", "Trunk" };
        static readonly string[] ChromeParts = { "Bump", "Door hend.001", "Door.005", "Grile.001", "Logo", "Logo_zhiguli", "Mirror", "Mirror.001", "Wheel cap", "Wheel screw" };
        static readonly string[] InteriorParts = { "Interior.001", "Floor", "Body.006" };
        static readonly Color Charcoal = new Color(0.08f, 0.08f, 0.09f);

        static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();
        static float s_Scale = 1f;
        static Vector3 s_Center; // raw x/z centre and wheel-bottom y
        static float Cx => s_Center.x;

        // Raw fbx point -> CarPrefab root local space.
        static Vector3 P(float x, float y, float z) => (new Vector3(x, y, z) - s_Center) * s_Scale + Vector3.back * BackShift;

        [MenuItem("DPS/Build VAZ Car Prefab")]
        public static void Build()
        {
            var active = SceneManager.GetActiveScene();
            if (active.path != ScenePath)
            {
                if (active.isDirty) EditorSceneManager.SaveScene(active);
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            var wired = WireShiftManager(BuildPrefab());
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            Debug.Log("[DPS VAZ] CarPrefab_VAZ built, scale " + s_Scale.ToString("F4") + ", ShiftManager wired: " + wired);
        }

        /// <summary>Wires the full fbx fleet (never the primitive CarPrefab). Kept for older callers.</summary>
        public static bool WireShiftManager(GameObject vaz) => DPSCarKit.WireFleet();

        /// <summary>Rebuilds the VAZ prefab from the current CarPrefab. Returns null when the model is missing.</summary>
        public static GameObject BuildPrefab()
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(SourcePath);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (source == null || model == null)
            {
                Debug.LogWarning("[DPS VAZ] CarPrefab or vaz2.fbx missing; VAZ variant skipped.");
                return null;
            }

            var root = (GameObject)Object.Instantiate(source, Vector3.zero, Quaternion.identity);
            root.name = "CarPrefab_VAZ";
            try { Assemble(root.transform, model); return PrefabUtility.SaveAsPrefabAsset(root, TargetPath); }
            finally { Object.DestroyImmediate(root); }
        }

        static void Assemble(Transform root, GameObject model)
        {
            var car = root.GetComponent<CarController>();
            var visuals = root.Find("Visuals");
            Mats.Clear();

            // The procedural shell goes; only the driver figure is kept and re-seated.
            for (var i = visuals.childCount - 1; i >= 0; i--)
                if (!visuals.GetChild(i).name.StartsWith("Driver_")) Object.DestroyImmediate(visuals.GetChild(i).gameObject);
            Object.DestroyImmediate(root.Find("TrunkLidPivot/Visuals").gameObject);
            Object.DestroyImmediate(root.Find("TrunkHandleZone/Visuals").gameObject);

            var vaz = Object.Instantiate(model, visuals, false).transform;
            vaz.name = "VAZ_2101";
            Sanitize(vaz);
            var b = RawBounds(vaz);
            var shell = Part(vaz, "Body").GetComponent<Renderer>().bounds;
            s_Scale = TargetLength / b.size.z;
            s_Center = new Vector3(shell.center.x, b.min.y, b.center.z); // body x: the single left mirror skews the bounds
            vaz.localPosition = P(0f, 0f, 0f);
            vaz.localScale = Vector3.one * s_Scale;

            // Driver door glass sinks into the door on arrival; Plane.002 (front vent glass) stays fixed.
            var window = new GameObject("DriverWindow").transform;
            window.SetParent(visuals, false);
            window.localPosition = P(-0.582f, 1.0f, -0.287f);
            Part(vaz, "window_leftDoor").SetParent(window, true);
            Set(car, "driverWindow", window);
            SetV3(car, "windowClosedLocalPos", window.localPosition);
            SetV3(car, "windowOpenLocalPos", window.localPosition + Vector3.down * 0.4f * s_Scale);

            // Trunk lid hinges at its front edge; a dark liner hides its culled underside once opened.
            var pivot = root.Find("TrunkLidPivot");
            pivot.localPosition = P(Cx, 0.79f, -1.9f);
            pivot.localRotation = Quaternion.identity;
            var lid = Part(vaz, "Trunk");
            lid.SetParent(pivot, true);
            Panel(pivot, "TrunkInnerLiner", P(Cx, 0.72f, -2.2f) - pivot.localPosition, new Vector3(1.2f, 0.008f, 0.54f), -5.7f);
            root.Find("TrunkHandleZone").localPosition = P(Cx, 0.66f, -2.6f);

            // Trunk cavity: floor y 0.27, inner walls x Cx +/- 0.735, rear wall z -2.54, seat step z -1.82.
            Box(root, "TrunkInterior/Floor", P(Cx, 0.22f, -2.18f), new Vector3(1.5f, 0.1f, 0.76f));
            Box(root, "TrunkInterior/Wall_L", P(Cx - 0.765f, 0.5f, -2.18f), new Vector3(0.06f, 0.5f, 0.76f));
            Box(root, "TrunkInterior/Wall_R", P(Cx + 0.765f, 0.5f, -2.18f), new Vector3(0.06f, 0.5f, 0.76f));
            Box(root, "TrunkInterior/Wall_Rear", P(Cx, 0.5f, -2.57f), new Vector3(1.5f, 0.5f, 0.06f));
            root.Find("TrunkInterior/CargoPoint_0").localPosition = P(Cx - 0.45f, 0.42f, -2.33f);
            root.Find("TrunkInterior/CargoPoint_1").localPosition = P(Cx, 0.42f, -2.33f);
            root.Find("TrunkInterior/CargoPoint_2").localPosition = P(Cx + 0.45f, 0.42f, -2.33f);
            root.Find("TrunkInterior/ContrabandPoint").localPosition = P(Cx, 0.44f, -2.0f);

            // Visual-only liner (the colliders above already hold the cargo), inset from the outer skin.
            var liner = new GameObject("TrunkLiner").transform;
            liner.SetParent(visuals, false);
            Panel(liner, "Floor", P(Cx, 0.262f, -2.18f), new Vector3(1.44f, 0.02f, 0.70f));
            Panel(liner, "Bulkhead", P(Cx, 0.52f, -1.85f), new Vector3(1.40f, 0.50f, 0.02f));
            Panel(liner, "Side_L", P(Cx - 0.70f, 0.44f, -2.18f), new Vector3(0.02f, 0.34f, 0.64f));
            Panel(liner, "Side_R", P(Cx + 0.70f, 0.44f, -2.18f), new Vector3(0.02f, 0.34f, 0.64f));

            // Body collider: cabin + bonnet; the trunk volume is closed by the TrunkInterior colliders.
            var body = root.GetComponent<BoxCollider>();
            var min = P(shell.min.x, b.min.y, -1.82f);
            var max = P(shell.max.x, b.max.y, b.max.z);
            body.center = (min + max) * 0.5f;
            body.size = max - min;
            body.isTrigger = false;
            root.gameObject.layer = 0;

            // Plates sit 5 mm proud of the Number mesh: front flat, Soviet rear plate leans back ~8 deg.
            Plate(car, "frontPlate", P(Cx, 0.2325f, 1.515f), new Vector3(0f, 180f, 0f), new Vector2(0.44f, 0.1f), false);
            Plate(car, "rearPlate", P(Cx, 0.516f, -2.568f), new Vector3(-8f, 0f, 0f), new Vector2(0.27f, 0.165f), true);

            var torso = visuals.Find("Driver_Torso");
            if (torso != null) { torso.localPosition = P(-0.33f, 0.65f, -0.38f); torso.localScale = new Vector3(0.36f, 0.45f, 0.25f); }
            var head = visuals.Find("Driver_Head");
            if (head != null) head.localPosition = P(-0.33f, 0.98f, -0.33f);
            root.Find("DriverBreathZone").localPosition = P(-0.83f, 0.98f, -0.3f);
            root.Find("CashSpawn").localPosition = P(-0.83f, 0.9f, -0.15f);
            var bubble = root.Find("DialogueCanvas");
            bubble.localPosition = new Vector3(bubble.localPosition.x, bubble.localPosition.y, P(0f, 0f, -0.33f).z);
            DPSCarExtras.Apply(root, new Vector3(-0.42f, 0.46f, -0.17f));

            // Keep license-plate ui_plate_bg framing on rebuild.
            DPSArtCarPlates.ApplyPlateBacking(root.gameObject);

            // Paint: one shared white material, tinted per spawn through CarController's property block.
            var panels = new List<Object>();
            foreach (var n in PaintParts)
                if (n != "Body" && n != "Trunk") panels.Add(Part(vaz, n).GetComponent<Renderer>());
            Set(car, "bodyRenderer", Part(vaz, "Body").GetComponent<Renderer>());
            SetArr(car, "bodyPanels", panels.ToArray());
            SetArr(car, "extraBodyRenderers", new Object[] { lid.GetComponent<Renderer>() });

            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                if (r.transform.IsChildOf(vaz) || r.transform.IsChildOf(window) || r.transform == lid)
                    r.sharedMaterial = Pick(r.name, r.sharedMaterial);
            }
        }

        static void Sanitize(Transform vaz)
        {
            foreach (var c in vaz.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var l in vaz.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(l);
            foreach (var c in vaz.GetComponentsInChildren<Camera>(true)) Object.DestroyImmediate(c);
            foreach (var mf in vaz.GetComponentsInChildren<MeshFilter>(true))
                if ((mf.sharedMesh == null || mf.sharedMesh.vertexCount == 0) && mf.transform.childCount == 0)
                    Object.DestroyImmediate(mf.gameObject); // e.g. the empty "Door hend" node
        }

        static Bounds RawBounds(Transform vaz)
        {
            var renderers = vaz.GetComponentsInChildren<Renderer>(true);
            var b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            return b;
        }

        /// <summary>Collider-free dark matte cube; rawSize is in fbx metres.</summary>
        static void Panel(Transform parent, string name, Vector3 localPos, Vector3 rawSize, float pitch = 0f)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localEulerAngles = new Vector3(pitch, 0f, 0f);
            go.transform.localScale = rawSize * s_Scale;
            go.GetComponent<Renderer>().sharedMaterial = Mat("Liner", Charcoal, 0.1f, 0f, null);
        }

        static Material Pick(string part, Material src)
        {
            if (part.StartsWith("Windows") || part == "window_leftDoor" || part == "Plane.002" || part == "Interior.004")
                return Mat("Glass", new Color(0.05f, 0.08f, 0.11f, 0.55f), 0.9f, 0f, src, true);
            if (System.Array.IndexOf(PaintParts, part) >= 0) return Mat("Paint", Color.white, 0.7f, 0.15f, src);
            if (System.Array.IndexOf(ChromeParts, part) >= 0) return Mat("Chrome", new Color(0.78f, 0.78f, 0.8f), 0.85f, 0.8f, src);
            if (System.Array.IndexOf(InteriorParts, part) >= 0) return Mat("Interior", new Color(0.2f, 0.13f, 0.09f), 0.2f, 0f, src);
            if (part == "Light") return Mat("Headlight", new Color(1f, 1f, 0.9f), 0.9f, 0f, src, false, new Color(1.6f, 1.55f, 1.3f));
            if (part == "Light.001") return Mat("Taillight", new Color(0.6f, 0.02f, 0.02f), 0.8f, 0f, src, false, new Color(1.2f, 0.05f, 0.03f));
            if (part == "Number") return Mat("Plate", new Color(0.92f, 0.92f, 0.9f), 0.2f, 0f, src);
            return Mat("Dark", new Color(0.05f, 0.05f, 0.055f), 0.3f, 0f, src);
        }

        static Material Mat(string name, Color color, float smooth, float metal, Material src, bool glass = false, Color emission = default)
        {
            if (Mats.TryGetValue(name, out var cached)) return cached;
            EnsureFolder(MatFolder);
            var path = MatFolder + "/M_VAZ_" + name + ".mat";
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                // The fbx only references the immutable package Lit.mat, so each VAZ material is an editable copy.
                var glassTemplate = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/DPS/M_P3_CarGlass.mat");
                var template = glass && glassTemplate != null ? glassTemplate : src;
                mat = template != null ? new Material(template) : new Material(lit);
                AssetDatabase.CreateAsset(mat, path);
            }

            if (mat.shader != lit) mat.shader = lit;
            mat.name = "M_VAZ_" + name;
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smooth);
            mat.SetFloat("_Metallic", metal);
            mat.SetFloat("_Cull", (float)CullMode.Back);
            if (emission.maxColorComponent > 0f) { mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", emission); }
            else mat.DisableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return Mats[name] = mat;
        }

        static void Plate(CarController car, string field, Vector3 pos, Vector3 euler, Vector2 size, bool wrap)
        {
            var text = (TMP_Text)new SerializedObject(car).FindProperty(field).objectReferenceValue;
            text.transform.localPosition = pos;
            text.transform.localEulerAngles = euler;
            text.rectTransform.sizeDelta = size * s_Scale;
            text.enableAutoSizing = true;
            text.fontSizeMin = 0.02f;
            text.fontSizeMax = 0.75f;
            text.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap; // Soviet rear plates are two-row.
        }

        static void Box(Transform root, string path, Vector3 center, Vector3 rawSize)
        {
            var box = root.Find(path).GetComponent<BoxCollider>();
            box.center = center;
            box.size = rawSize * s_Scale;
        }

        static Transform Part(Transform vaz, string name)
        {
            foreach (var t in vaz.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            throw new System.Exception("[DPS VAZ] vaz2.fbx part missing: " + name);
        }

        static void Set(Object target, string field, Object value) => Prop(target, field, p => p.objectReferenceValue = value);
        static void SetV3(Object target, string field, Vector3 value) => Prop(target, field, p => p.vector3Value = value);
        static void SetArr(Object target, string field, Object[] values) => Prop(target, field, p =>
        {
            p.arraySize = values.Length;
            for (var i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        });

        static void Prop(Object target, string field, System.Action<SerializedProperty> apply)
        {
            var so = new SerializedObject(target);
            apply(so.FindProperty(field));
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void EnsureFolder(string folder)
        {
            var current = "Assets";
            foreach (var part in folder.Substring(7).Split('/'))
            {
                if (!AssetDatabase.IsValidFolder(current + "/" + part)) AssetDatabase.CreateFolder(current, part);
                current += "/" + part;
            }
        }
    }
}
