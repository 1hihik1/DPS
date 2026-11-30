using UnityEditor;
using UnityEngine;
using static DPS.EditorTools.DPSCarKit;

namespace DPS.EditorTools
{
    /// <summary>
    /// Builds Assets/Prefabs/CarPrefab_Niva.prefab from CarPrefab + niva.fbx (Lada Niva 3-door).
    /// Raw niva.fbx: +Z forward, driver on -X, 3.39 m long, scaled to 3.74 m. Every part used the package Lit.mat
    /// or a white embedded material, so all are replaced. Hard-coded points are raw fbx metres (backface raycasts).
    /// </summary>
    public static class DPSNivaCarBuilder
    {
        const string TargetPath = "Assets/Prefabs/CarPrefab_Niva.prefab";
        const string ModelPath = "Assets/Models/Cars/niva.fbx";
        const string MeshAsset = "Assets/Models/Cars/Generated/Niva_Split.asset";
        const string MatFolder = "Assets/Materials/DPS_Niva";

        [MenuItem("DPS/Build Niva Car Prefab")]
        public static void Build()
        {
            OpenScene();
            var prefab = BuildPrefab();
            var wired = WireFleet();
            AssetDatabase.SaveAssets();
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            Debug.Log("[DPS Niva] built: " + (prefab != null) + ", ShiftManager wired: " + wired);
        }

        public static GameObject BuildPrefab()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath) == null) { Debug.LogWarning("[DPS Niva] niva.fbx missing"); return null; }
            var root = Clone("CarPrefab_Niva");
            try { Assemble(root.transform); return Save(root, TargetPath); }
            finally { Object.DestroyImmediate(root); }
        }

        // Hidden from every gameplay angle (cabin trinkets / drivetrain), so they are dropped to save triangles.
        static readonly string[] Strip =
        {
            "airfreshener_low", "dashboard_switches_low", "guages_needle_001_low", "guages_needle_002_low", "radio_dials_low",
            "driveshaft_front_001_low", "driveshaft_front_002_low", "driveshaft_rear_001_low", "driveshaft_rear_002_low",
            "transfercase_001_low", "transfercase_002_low", "transmission_low", "lowrange_low", "knucle_low", "lowerarm_low",
            "upperarm_low", "frontaxel_001_low", "frontaxel_002_low", "frontaxel_spring_low", "rearaxel_brace_low",
            "rearaxel_shock_low", "rearaxel_spring_low", "seatbelt_low", "seatbelt_low.001", "seatbelt_buckle_low", "axel_low",
        };

        static string Key(Renderer r)
        {
            var n = r.name;
            if (n == "bodyshell_low" || n == "door_skin_low.001" || n.EndsWith("|niva_bodyshell")) return "Paint";
            if (n.StartsWith("door_glass") || n.StartsWith("windows") || n.EndsWith("|niva_glass") || n == "guages_glass_low") return "Glass";
            if (n.StartsWith("headlight_lens") || n == "headlight_low" || n.StartsWith("indicator_low")) return "Headlight";
            if (n.StartsWith("taillight") || n.StartsWith("side_repeater")) return "Taillight";
            if (n.EndsWith("|niva_mirror") || n.StartsWith("mirror_glass") || n.StartsWith("rearview_mirror_mirror") || n.StartsWith("badge")
                || n.StartsWith("front_bumper") || n.StartsWith("rear_bumper") || n.StartsWith("headlight_gasket") || n.StartsWith("door_handle")) return "Chrome";
            if (n.EndsWith("|niva_interior_shell") || n.StartsWith("bodyshell_interior") || n.StartsWith("door_interior") || n.StartsWith("bench")
                || n.StartsWith("front_seat") || n.StartsWith("dashboard") || n.StartsWith("visor")) return "Interior";
            if (n == "number_plate_low") return "Plate";
            return "Dark";
        }

        static void Assemble(Transform root)
        {
            var car = root.GetComponent<CarController>();
            var niva = Mount(root, ModelPath, "Lada_Niva", 3.74f, MeshAsset, null, Strip);
            Skin(niva, car, Key, MatFolder);

            Window(root, car, Part(niva, "door_glass_low"), 0.34f);

            // Tailgate hinges at the roofline (tailgate_hinge_low y 1.34, z -1.36); +X rotation swings its lower edge back and up.
            var pivot = Lid(root, Part(niva, "trunk_low"), new Vector3(0f, 1.345f, -1.355f), new Vector3(88f, 0f, 0f), new Vector3(0f, 0.8f, -1.76f));
            // Dark backing on the lower (solid) half of the tailgate, 2.5 cm inside the skin; the glass stays see-through.
            Panel(pivot, "TrunkInnerLiner", P(0f, 0.9f, -1.62f) - pivot.localPosition, new Vector3(1.08f, 0.008f, 0.3f), -59f);

            // Cargo bay: floor y 0.592, walls x +/-0.60, rear lip z -1.66 (up to y 0.74), bench back z -1.25.
            Box(root, "TrunkInterior/Floor", P(0f, 0.54f, -1.45f), new Vector3(1.2f, 0.1f, 0.44f));
            Box(root, "TrunkInterior/Wall_L", P(-0.625f, 0.8f, -1.45f), new Vector3(0.05f, 0.42f, 0.44f));
            Box(root, "TrunkInterior/Wall_R", P(0.625f, 0.8f, -1.45f), new Vector3(0.05f, 0.42f, 0.44f));
            Box(root, "TrunkInterior/Wall_Rear", P(0f, 0.67f, -1.69f), new Vector3(1.2f, 0.16f, 0.05f));
            root.Find("TrunkInterior/CargoPoint_0").localPosition = P(-0.39f, 0.76f, -1.46f);
            root.Find("TrunkInterior/CargoPoint_1").localPosition = P(0f, 0.76f, -1.46f);
            root.Find("TrunkInterior/CargoPoint_2").localPosition = P(0.39f, 0.76f, -1.46f);
            root.Find("TrunkInterior/ContrabandPoint").localPosition = P(0f, 1.0f, -1.42f); // the bay is shallow: it rests on the crates

            var liner = new GameObject("TrunkLiner").transform;
            liner.SetParent(root.Find("Visuals"), false);
            Panel(liner, "Floor", P(0f, 0.598f, -1.45f), new Vector3(1.18f, 0.01f, 0.4f));
            Panel(liner, "Bulkhead", P(0f, 0.78f, -1.265f), new Vector3(1.16f, 0.36f, 0.02f));
            Panel(liner, "Side_L", P(-0.59f, 0.8f, -1.45f), new Vector3(0.02f, 0.4f, 0.4f));
            Panel(liner, "Side_R", P(0.59f, 0.8f, -1.45f), new Vector3(0.02f, 0.4f, 0.4f));

            // Taller SUV cabin; the cargo bay volume is closed by the TrunkInterior colliders.
            Body(root, P(-0.77f, 0f, -1.25f), P(0.77f, 1.45f, RawB.max.z));

            // No front plate mesh on the model: the text sits flush on the bumper face. The rear plate is on the body
            // panel under the tailgate (number_plate_low), so it stays fixed when the tailgate opens.
            Plate(car, "frontPlate", P(0f, 0.465f, 1.622f), new Vector3(0f, 180f, 0f), new Vector2(0.42f, 0.09f));
            Plate(car, "rearPlate", P(0f, 0.64f, -1.687f), Vector3.zero, new Vector2(0.4f, 0.09f));

            Driver(root, P(-0.36f, 0.86f, -0.12f), P(-0.36f, 1.17f, -0.08f), P(-0.86f, 1.12f, -0.05f), P(-0.86f, 1.02f, 0.1f), 2.2f);
            DPSCarExtras.Apply(root, new Vector3(-0.40f, 0.58f, -0.18f));
            Debug.Log("[DPS Niva] scale " + Scale.ToString("F4") + ", tris " + Triangles(niva));
        }
    }
}
