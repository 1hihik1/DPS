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
    /// Shared helpers for the fbx car variants (VAZ-06, Niva). P() maps raw fbx metres to CarPrefab root space:
    /// x centred, wheels at y 0, front bumper at FrontZ. Shared materials come from Assets/Materials/DPS_VAZ unchanged.
    /// </summary>
    public static partial class DPSCarKit
    {
        public const string SourcePath = "Assets/Prefabs/CarPrefab.prefab";
        public const string ScenePath = "Assets/Scenes/DPS_Game.unity";
        public static readonly string[] Fleet = { "Assets/Prefabs/CarPrefab_VAZ.prefab", "Assets/Prefabs/CarPrefab_VAZ06.prefab", "Assets/Prefabs/CarPrefab_Niva.prefab" };
        const string SharedMats = "Assets/Materials/DPS_VAZ";
        const float FrontZ = 1.83f; // same barrier clearance as CarPrefab_VAZ

        public static float Scale = 1f;
        public static Vector3 Origin;
        public static Bounds RawB;

        public static Vector3 P(float x, float y, float z) =>
            new Vector3((x - Origin.x) * Scale, (y - Origin.y) * Scale, (z - Origin.z) * Scale + FrontZ);

        public static void OpenScene()
        {
            var active = SceneManager.GetActiveScene();
            if (active.path == ScenePath) return;
            if (active.isDirty) EditorSceneManager.SaveScene(active);
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        /// <summary>Instantiates CarPrefab with its procedural shell removed (driver figure kept).</summary>
        public static GameObject Clone(string name)
        {
            var root = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(SourcePath), Vector3.zero, Quaternion.identity);
            root.name = name;
            var visuals = root.transform.Find("Visuals");
            for (var i = visuals.childCount - 1; i >= 0; i--)
                if (!visuals.GetChild(i).name.StartsWith("Driver_")) Object.DestroyImmediate(visuals.GetChild(i).gameObject);
            Object.DestroyImmediate(root.transform.Find("TrunkLidPivot/Visuals").gameObject);
            Object.DestroyImmediate(root.transform.Find("TrunkHandleZone/Visuals").gameObject);
            return root;
        }

        /// <summary>Assigns clean URP materials by key and wires every "Paint" renderer for per-spawn body colour.</summary>
        public static void Skin(Transform model, CarController car, System.Func<Renderer, string> key, string newFolder)
        {
            var paint = new List<Object>();
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                var k = key(r);
                r.sharedMaterial = Mat(k, newFolder);
                if (k == "Paint") paint.Add(r);
            }
            Set(car, "bodyRenderer", paint[0]);
            SetArr(car, "bodyPanels", paint.GetRange(1, paint.Count - 1).ToArray());
            SetArr(car, "extraBodyRenderers", new Object[0]);
        }

        public static Material Mat(string key, string newFolder)
        {
            var shared = AssetDatabase.LoadAssetAtPath<Material>(SharedMats + "/M_VAZ_" + key + ".mat");
            if (shared != null) return shared; // reused untouched, so CarPrefab_VAZ keeps its look
            EnsureFolder(newFolder);
            var path = newFolder + "/M_" + key + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, path); }
            if (key == "RackMetal") { mat.SetColor("_BaseColor", new Color(0.16f, 0.16f, 0.17f)); mat.SetFloat("_Metallic", 0.6f); mat.SetFloat("_Smoothness", 0.3f); }
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        public static void Window(Transform root, CarController car, Transform glass, float dropRaw)
        {
            var window = new GameObject("DriverWindow").transform;
            window.SetParent(root.Find("Visuals"), false);
            window.localPosition = glass.GetComponentInChildren<Renderer>().bounds.center;
            glass.SetParent(window, true);
            Set(car, "driverWindow", window);
            SetV3(car, "windowClosedLocalPos", window.localPosition);
            SetV3(car, "windowOpenLocalPos", window.localPosition + Vector3.down * dropRaw * Scale);
        }

        public static Transform Lid(Transform root, Transform lid, Vector3 hingeRaw, Vector3 openEuler, Vector3 handleRaw)
        {
            var pivot = root.Find("TrunkLidPivot");
            pivot.localPosition = P(hingeRaw.x, hingeRaw.y, hingeRaw.z);
            pivot.localRotation = Quaternion.identity;
            lid.SetParent(pivot, true);
            root.Find("TrunkHandleZone").localPosition = P(handleRaw.x, handleRaw.y, handleRaw.z);
            SetV3(root.GetComponentInChildren<TrunkInteractable>(true), "openEuler", openEuler);
            return pivot;
        }

        /// <summary>Collider-free cube; rawSize in fbx metres. Default material is the charcoal trunk liner.</summary>
        public static void Panel(Transform parent, string name, Vector3 localPos, Vector3 rawSize, float pitch = 0f, string mat = "Liner")
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localEulerAngles = new Vector3(pitch, 0f, 0f);
            go.transform.localScale = rawSize * Scale;
            go.GetComponent<Renderer>().sharedMaterial = Mat(mat, SharedMats);
        }

        public static void Box(Transform root, string path, Vector3 center, Vector3 rawSize)
        {
            var box = root.Find(path).GetComponent<BoxCollider>();
            box.center = center;
            box.size = rawSize * Scale;
        }

        public static void Body(Transform root, Vector3 min, Vector3 max)
        {
            var body = root.GetComponent<BoxCollider>();
            body.center = (min + max) * 0.5f;
            body.size = max - min;
            body.isTrigger = false;
            root.gameObject.layer = 0;
        }

        public static void Plate(CarController car, string field, Vector3 pos, Vector3 euler, Vector2 rawSize)
        {
            var text = (TMP_Text)new SerializedObject(car).FindProperty(field).objectReferenceValue;
            text.transform.localPosition = pos;
            text.transform.localEulerAngles = euler;
            text.rectTransform.sizeDelta = rawSize * Scale;
            text.enableAutoSizing = true;
            text.fontSizeMin = 0.02f;
            text.fontSizeMax = 0.75f;
            text.textWrappingMode = TextWrappingModes.NoWrap;
        }

        public static void Driver(Transform root, Vector3 torso, Vector3 head, Vector3 breath, Vector3 cash, float bubbleY)
        {
            var t = root.Find("Visuals/Driver_Torso");
            if (t != null) { t.localPosition = torso; t.localScale = new Vector3(0.36f, 0.45f, 0.25f); }
            var h = root.Find("Visuals/Driver_Head");
            if (h != null) h.localPosition = head;
            root.Find("DriverBreathZone").localPosition = breath;
            root.Find("CashSpawn").localPosition = cash;
            var bubble = root.Find("DialogueCanvas");
            bubble.localPosition = new Vector3(bubble.localPosition.x, bubbleY, head.z);
        }

        public static GameObject Save(GameObject root, string path)
        {
            // Keep license-plate ui_plate_bg framing on rebuild.
            DPSArtCarPlates.ApplyPlateBacking(root);
            foreach (var r in root.GetComponentsInChildren<Renderer>(true)) { r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; }
            return PrefabUtility.SaveAsPrefabAsset(root, path);
        }

        /// <summary>ShiftManager spawns only the three fbx cars; the primitive CarPrefab stays a builder template.</summary>
        public static bool WireFleet()
        {
            var shift = Object.FindAnyObjectByType<ShiftManager>(FindObjectsInactive.Include);
            if (shift == null) return false;
            var list = new List<Object>();
            foreach (var p in Fleet) { var go = AssetDatabase.LoadAssetAtPath<GameObject>(p); if (go != null) list.Add(go); }
            if (list.Count == 0) return false;
            SetArr(shift, "carPrefabs", list.ToArray());
            Set(shift, "carPrefab", ((GameObject)list[0]).GetComponent<CarController>());
            EditorSceneManager.MarkSceneDirty(shift.gameObject.scene);
            return true;
        }

        public static void Set(Object target, string field, Object value) => Prop(target, field, p => p.objectReferenceValue = value);
        public static void SetV3(Object target, string field, Vector3 value) => Prop(target, field, p => p.vector3Value = value);
        public static void SetArr(Object target, string field, Object[] values) => Prop(target, field, p =>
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

        public static Transform Part(Transform model, string name)
        {
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            throw new System.Exception("[DPS Car] fbx part missing: " + name);
        }

        public static void EnsureFolder(string folder)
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
