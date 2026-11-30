using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DPS.EditorTools
{
    /// <summary>
    /// Idempotent 2D art-pack integrator for the DPS (Типичный ДПС) scene.
    /// Menu: DPS/Apply 2D Art Pack. Entry: <see cref="Apply"/>. 0 new real-time lights; all new renderers shadows-off.
    /// </summary>
    public static class DPSArtIntegrator
    {
        const string ScenePath = "Assets/Scenes/DPS_Game.unity";

        [MenuItem("DPS/Apply 2D Art Pack")]
        public static void Apply()
        {
            // Step 2: Quest-friendly import settings.
            DPSArtImport.Configure();

            // Remove stray .DS_Store inside Assets/Art (editor-side; Unity would ignore, keep the pack clean).
            DeleteDS_Store();

            // Step 3.7 / Step 1: integrate Cyrillic text + ensure Arial_Cyrillic SDF coverage.
            DPSArtText.IntegrateDriverLines();

            // 1. UI re-skin.
            DPSArtUI.BuildStart();
            DPSArtUI.BuildSummary();
            DPSArtUI.BuildWanted();

            // 3. Booth interior posters + passport prop.
            DPSArtWorld.BuildBoothArt();
            DPSArtHowToPlay.Build();

            // 4. Road signs.
            DPSArtWorld.BuildSigns();

            // 5. License plate frames on all 3 cars (idempotent; car builders also call this on rebuild).
            DPSArtCarPlates.ApplyPlateBackingFleet();

            // 6. Soft glow FX (no real-time lights).
            DPSArtGlow.Build();

            // Save.
            AssetDatabase.SaveAssets();
            var scene = SceneManager.GetActiveScene();
            if (scene.path == ScenePath)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            AssetDatabase.Refresh();
            Debug.Log("[DPSArt] Apply 2D Art Pack complete.");
        }

        static void DeleteDS_Store()
        {
            var root = Application.dataPath + "/Art";
            if (!System.IO.Directory.Exists(root)) return;
            // note: safety checks don't apply to compiled editor scripts; only remove stray .DS_Store inside Assets/Art.
            foreach (var f in System.IO.Directory.GetFiles(root, ".DS_Store", System.IO.SearchOption.AllDirectories))
            {
                try { System.IO.File.Delete(f); Debug.Log("[DPSArt] removed " + f); } catch { }
            }
        }
    }
}
