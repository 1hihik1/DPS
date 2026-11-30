using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DPS.EditorTools
{
    /// <summary>Renders 4 verification PNGs into Assets/Screenshots and cleans up temp camera/objects. No new lights.</summary>
    public static class DPSScreenshots
    {
        const string Folder = "Assets/Screenshots";
        const int W = 1280, H = 720;

        [MenuItem("DPS/Capture Art Verification")]
        public static void CaptureAll()
        {
            DPSCarKit.EnsureFolder(Folder);
            var temps = new List<GameObject>();

            // 1. art_ui_start_wanted: inside booth, Start + button + Wanted poster + wall posters.
            Capture("art_ui_start_wanted", CamFor("DPS_Gameplay/BoothUI/StartBoard/StartPanel", 0.9f), temps);

            // 2. art_ui_summary: Summary populated with sample numbers.
            PopulateSummarySample();
            Capture("art_ui_summary", CamFor("DPS_Gameplay/BoothUI/StartBoard/SummaryPanel", 0.55f), temps);
            RestoreSummary();

            // 3. art_signs_and_niva_plate: Niva at barrier + front plate + headlight glow + STOP sign.
            var niva = SpawnNiva(temps);
            var target = niva != null ? niva.transform.position + Vector3.up * 0.5f : new Vector3(0.6f, 0.5f, 0f);
            Capture("art_signs_and_niva_plate", CamAt(target + new Vector3(1.2f, 0.6f, 3.2f), target), temps);
            if (niva != null) { Object.DestroyImmediate(niva); }

            // 4. art_booth_posters_desk: wider angle inside booth, 4 wall posters + passport on desk.
            Capture("art_booth_posters_desk", CamAt(new Vector3(-2.6f, 1.5f, 0.9f), new Vector3(-3.3f, 1.4f, -0.3f)), temps);
            // widen: also pull back

            // cleanup
            foreach (var t in temps) if (t != null) Object.DestroyImmediate(t);
            AssetDatabase.Refresh();
            Debug.Log("[DPSArt] screenshots written to " + Folder);
        }

        static void PopulateSummarySample()
        {
            var sum = Find("DPS_Gameplay/BoothUI/StartBoard/SummaryPanel");
            if (sum == null) return;
            sum.SetActive(true);
            SetTMP(sum.transform, "SummaryDetainedValue", "3");
            SetTMP(sum.transform, "SummaryErrorsValue", "1");
            SetTMP(sum.transform, "SummaryBribesValue", "2");
            SetTMP(sum.transform, "SummaryVerdictValue", "СТАРШИЙ ИНСПЕКТОР");
            Canvas.ForceUpdateCanvases();
        }

        static void RestoreSummary()
        {
            var sum = Find("DPS_Gameplay/BoothUI/StartBoard/SummaryPanel");
            if (sum == null) return;
            SetTMP(sum.transform, "SummaryDetainedValue", "0");
            SetTMP(sum.transform, "SummaryErrorsValue", "0");
            SetTMP(sum.transform, "SummaryBribesValue", "0");
            SetTMP(sum.transform, "SummaryVerdictValue", "-");
            sum.SetActive(false);
        }

        static void SetTMP(Transform root, string name, string text)
        {
            foreach (var t in root.GetComponentsInChildren<TMPro.TMP_Text>(true))
                if (t.name == name) { t.text = text; return; }
        }

        static GameObject SpawnNiva(List<GameObject> temps)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/CarPrefab_Niva.prefab");
            if (prefab == null) return null;
            var go = Object.Instantiate(prefab, new Vector3(0.6f, 0f, 0f), Quaternion.identity);
            go.name = "__DPS_Screenshot_Niva";
            temps.Add(go);
            return go;
        }

        static GameObject Find(string path)
        {
            var parts = path.Split('/'); var name = parts[parts.Length - 1];
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (t.name == name) return t.gameObject;
            return null;
        }

        static (Vector3 pos, Vector3 target) CamFor(string path, float dist)
        {
            var go = Find(path);
            if (go == null) return CamAt(new Vector3(-2.6f, 1.5f, 0.9f), new Vector3(-3.3f, 1.4f, -0.3f));
            var center = go.transform.position;
            var fwd = go.transform.forward;
            // render against the back side of a world-space canvas
            var pos = center - fwd * dist + Vector3.up * 0.02f;
            return CamAt(pos, center);
        }

        static (Vector3 pos, Vector3 target) CamAt(Vector3 pos, Vector3 target) => (pos, target);

        static void Capture(string name, (Vector3 pos, Vector3 target) cam, List<GameObject> temps)
        {
            var go = new GameObject("__DPS_ShotCam"); temps.Add(go);
            var c = go.AddComponent<Camera>();
            c.transform.position = cam.pos;
            c.transform.rotation = Quaternion.LookRotation((cam.target - cam.pos).normalized, Vector3.up);
            c.fieldOfView = 55f; c.nearClipPlane = 0.03f; c.farClipPlane = 500f; c.clearFlags = CameraClearFlags.Skybox;
            // NOTE: no stereoTargetEye on temp cameras; no extra lights.
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32); rt.antiAliasing = 1;
            var prev = RenderTexture.active;
            c.targetTexture = rt; c.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
            RenderTexture.active = prev; c.targetTexture = null; rt.Release();
            var png = tex.EncodeToPNG(); Object.DestroyImmediate(tex); Object.DestroyImmediate(rt);
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(Folder, name + ".png"), png);
            // remove temp camera now
            temps.Remove(go); Object.DestroyImmediate(go);
        }
    }
}

