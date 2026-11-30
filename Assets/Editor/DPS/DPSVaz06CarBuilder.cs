using UnityEditor;
using UnityEngine;
using static DPS.EditorTools.DPSCarKit;

namespace DPS.EditorTools
{
    /// <summary>
    /// Builds Assets/Prefabs/CarPrefab_VAZ06.prefab from CarPrefab + Vaz.fbx (VAZ-2106 with a decorative roof rack).
    /// Raw Vaz.fbx: +Z forward, driver on -X, 4.30 m. Embedded materials are discarded. Idempotent.
    /// Hard-coded points are raw fbx metres measured with backface raycasts.
    /// </summary>
    public static class DPSVaz06CarBuilder
    {
        const string TargetPath = "Assets/Prefabs/CarPrefab_VAZ06.prefab";
        const string ModelPath = "Assets/Models/Cars/Vaz.fbx";
        const string MeshAsset = "Assets/Models/Cars/Generated/Vaz06_Split.asset";
        const string MatFolder = "Assets/Materials/DPS_VAZ06";

        [MenuItem("DPS/Build VAZ-06 Car Prefab")]
        public static void Build()
        {
            OpenScene();
            var prefab = BuildPrefab();
            var wired = WireFleet();
            AssetDatabase.SaveAssets();
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            Debug.Log("[DPS VAZ06] built: " + (prefab != null) + ", ShiftManager wired: " + wired);
        }

        public static GameObject BuildPrefab()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath) == null) { Debug.LogWarning("[DPS VAZ06] Vaz.fbx missing"); return null; }
            var root = Clone("CarPrefab_VAZ06");
            try { Assemble(root.transform); return Save(root, TargetPath); }
            finally { Object.DestroyImmediate(root); }
        }

        // Regions carved out of the artist's catch-all materials (bumpers, lights and the rack share them with other parts).
        static string Region(string part, Vector3 c)
        {
            if (part == "MainBody|M_Vaz_Interrior")
            {
                if (c.y > 1.49f) return "Rack";
                if ((c.z > 1.95f || c.z < -1.85f) && c.y < 0.75f) return "Bumper";
            }
            if (part == "MainBody|T_Vaz_Exterior")
            {
                if (c.z < -1.85f && c.y > 0.5f && Mathf.Abs(c.x) > 0.3f) return "Tail";
                if (c.z > 1.95f && c.y > 0.55f && Mathf.Abs(c.x) > 0.38f) return "Head";
            }
            return null;
        }

        static string Key(Renderer r)
        {
            var n = r.name;
            if (n.EndsWith("|Rack")) return "RackMetal";
            if (n.EndsWith("|Bumper") || n.EndsWith("|M_CarMirror")) return "Chrome";
            if (n.EndsWith("|Tail")) return "Taillight";
            if (n.EndsWith("|Head")) return "Headlight";
            if (n.EndsWith("|M_Vaz_Body") || n == "Hood" || n == "Hood_back") return "Paint";
            if (n.EndsWith("|M_CarGlass") || n == "Door_FR_001" || n == "DoorGlass_L") return "Glass";
            if (n.EndsWith("|M_Vaz_Interrior") || n == "Storage" || n == "Wheel") return "Interior";
            if (n == "lPlateBcg" || n == "lPlateBcg_1") return "Plate";
            return "Dark";
        }

        static void Assemble(Transform root)
        {
            var car = root.GetComponent<CarController>();
            var vaz = Mount(root, ModelPath, "VAZ_2106", 4.22f, MeshAsset, Region);
            Skin(vaz, car, Key, MatFolder);

            // The rack is decoration only: no colliders anywhere on the model, so it can't block hands or cargo.
            Window(root, car, Part(vaz, "DoorGlass_L"), 0.42f);

            // Trunk lid (Hood_back) hinges at its front edge and swings up; the dark liner hides its single-sided underside.
            var pivot = Lid(root, Part(vaz, "Hood_back"), new Vector3(0f, 0.95f, -1.26f), new Vector3(75f, 0f, 0f), new Vector3(0f, 0.76f, -1.99f));
            Panel(pivot, "TrunkInnerLiner", P(0f, 0.86f, -1.6f) - pivot.localPosition, new Vector3(1.3f, 0.008f, 0.62f), -12f);

            // Cavity: floor y 0.60, walls x +/-0.70, rear wall z -1.92, rear-seat bulkhead z -1.28.
            Box(root, "TrunkInterior/Floor", P(0f, 0.55f, -1.6f), new Vector3(1.4f, 0.1f, 0.66f));
            Box(root, "TrunkInterior/Wall_L", P(-0.72f, 0.78f, -1.6f), new Vector3(0.05f, 0.36f, 0.66f));
            Box(root, "TrunkInterior/Wall_R", P(0.72f, 0.78f, -1.6f), new Vector3(0.05f, 0.36f, 0.66f));
            Box(root, "TrunkInterior/Wall_Rear", P(0f, 0.78f, -1.94f), new Vector3(1.4f, 0.36f, 0.05f));
            root.Find("TrunkInterior/CargoPoint_0").localPosition = P(-0.42f, 0.8f, -1.75f);
            root.Find("TrunkInterior/CargoPoint_1").localPosition = P(0f, 0.8f, -1.75f);
            root.Find("TrunkInterior/CargoPoint_2").localPosition = P(0.42f, 0.8f, -1.75f);
            root.Find("TrunkInterior/ContrabandPoint").localPosition = P(0f, 0.82f, -1.44f);

            var liner = new GameObject("TrunkLiner").transform;
            liner.SetParent(root.Find("Visuals"), false);
            Panel(liner, "Floor", P(0f, 0.607f, -1.6f), new Vector3(1.36f, 0.01f, 0.62f));
            Panel(liner, "Bulkhead", P(0f, 0.77f, -1.29f), new Vector3(1.32f, 0.32f, 0.02f));
            Panel(liner, "Side_L", P(-0.66f, 0.75f, -1.6f), new Vector3(0.02f, 0.28f, 0.6f));
            Panel(liner, "Side_R", P(0.66f, 0.75f, -1.6f), new Vector3(0.02f, 0.28f, 0.6f));

            // Cabin + bonnet; the rack (y > 1.49) and the trunk volume are left out on purpose.
            Body(root, P(-0.89f, 0f, -1.28f), P(0.89f, 1.48f, RawB.max.z));

            Plate(car, "frontPlate", P(0f, 0.43f, 2.226f), new Vector3(0f, 180f, 0f), new Vector2(0.48f, 0.1f));
            Plate(car, "rearPlate", P(0f, 0.65f, -1.98f), Vector3.zero, new Vector2(0.48f, 0.1f));

            Driver(root, P(-0.42f, 0.72f, 0.25f), P(-0.42f, 1.07f, 0.3f), P(-0.97f, 1.08f, 0.3f), P(-0.97f, 1.0f, 0.45f), 2.0f);
            DPSCarExtras.Apply(root, new Vector3(-0.41f, 0.51f, -0.17f));
            Debug.Log("[DPS VAZ06] scale " + Scale.ToString("F4") + ", tris " + Triangles(vaz));
        }
    }
}
