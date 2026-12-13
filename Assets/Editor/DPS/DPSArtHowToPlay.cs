using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace DPS.EditorTools
{
    /// <summary>
    /// Diegetic «ПАМЯТКА ИНСПЕКТОРА» board on the booth back wall, between the two corner posters.
    /// Text mirrors ShiftManager.VerdictTitle / Judge / OnBribeCollected. No collider, no lights.
    /// </summary>
    public static class DPSArtHowToPlay
    {
        const string BoardName = "HowToPlayBoard";
        // Booth-local: back wall inner face x=-1.15, posters at z=±0.86 (0.55 wide) -> free span |z|<0.585.
        static readonly Vector3 LocalPos = new Vector3(-1.15f + 0.009f, 1.47f, 0f);
        const float W = 1000f, H = 820f, PxToM = 0.001f;

        static readonly Color Navy = Hex("#0B1320");
        static readonly Color Header = Hex("#14233A");
        static readonly Color Gold = Hex("#D9B45A");
        static readonly Color Rule = Hex("#2E4A6E");

        public static void Build()
        {
            var booth = GameObject.Find("DPS_World/Booth");
            if (booth == null) { Debug.LogWarning("[DPSArt] Booth not found"); return; }
            var art = booth.transform.Find("DPS_Art");
            if (art == null) { art = new GameObject("DPS_Art").transform; art.SetParent(booth.transform, false); }

            var old = art.Find(BoardName);
            if (old != null) Object.DestroyImmediate(old.gameObject);

            var go = new GameObject(BoardName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(art, false);
            go.transform.localPosition = LocalPos;
            // Canvas is read looking along its +Z, so +Z must point into the wall (-X).
            go.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
            go.transform.localScale = Vector3.one * PxToM;
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            go.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 4f;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(W, H);

            var font = DPSArtUI.Font();

            Panel(go.transform, "Frame", Gold, 0, 0, W, H);
            Panel(go.transform, "Inner", Rule, 6, 6, W - 6, H - 6);
            Panel(go.transform, "Bg", Navy, 9, 9, W - 9, H - 9);
            Panel(go.transform, "HeaderBar", Header, 9, H - 96, W - 9, H - 9);
            Panel(go.transform, "HeaderLine", Gold, 9, H - 100, W - 9, H - 96);
            Panel(go.transform, "ColDivider", Rule, 529, 92, 532, H - 124);
            Panel(go.transform, "FooterLine", Rule, 36, 86, W - 36, 89);

            Text(go.transform, "HeaderText", font, 20, H - 92, W - 20, H - 12, 42f, TextAlignmentOptions.Center,
                "<b><color=#FFD36A>ПАМЯТКА ИНСПЕКТОРА</color> <color=#7FA8D8>—</color> КАК ИГРАТЬ</b>");

            // 24 px is the largest size at which the left column (25 lines) still fits the 600 px
            // box: at 25 the last line falls through the footer rule.
            Text(go.transform, "Left", font, 40, 100, 510, H - 120, 24f, TextAlignmentOptions.TopLeft,
                Section("1. ХОД ПРОВЕРКИ") +
                Item("Жезл", "взмахни перед подъезжающей машиной — она остановится.") +
                Item("Осмотр", "номер с доской «В РОЗЫСКЕ», алкотестер к окну, багажник (оружие).") +
                Item("Паспорт", "книжка у окна: просрочка, подделка, чужое ФИО.") +
                Item("Решение", "<color=#4CD964><b>ПРОПУСТИТЬ</b></color> (зелёная) или <color=#FF5A4A><b>ЗАДЕРЖАТЬ</b></color> (красная).") +
                "\n" + Section("2. ОШИБКИ И ВЗЯТКИ") +
                Item("Ошибка", "задержал невиновного или пропустил нарушителя: пьяный, розыск, оружие, паспорт.") +
                Item("Взятка", "купюры — в «ЯЩИК ДЛЯ ВЗЯТОК». Не ошибка, но звание сразу коррупционное."));

            Text(go.transform, "Right", font, 552, 100, W - 40, H - 120, 25f, TextAlignmentOptions.TopLeft,
                Section("3. ВЕРДИКТ") +
                "<color=#C9D3E0>Проигрыша нет. Итог смены (5 машин или 4:00) — твоё звание:</color>\n" +
                "<size=12> </size>\n" +
                Group("ЧЕСТНО (0 взяток), точность:", "#4CD964") +
                Rank("ГРОЗА ТРАССЫ", "100%") +
                Rank("СТАРШИЙ ИНСПЕКТОР", "80%+") +
                Rank("ИНСПЕКТОР", "50%+") +
                Rank("СТАЖЁР", "до 50%") +
                Group("КОРРУПЦИЯ (вместо точности):", "#FF9F43") +
                Rank("НА ЗАМЕТКЕ", "1 взятка") +
                Rank("ПОД СЛЕДСТВИЕМ", "2+") +
                Group("ПРОВАЛ:", "#FF5A4A") +
                Rank("СОНЯ", "ни одной машины"));

            Text(go.transform, "Footer", font, 36, 20, W - 36, 82, 23f, TextAlignmentOptions.Center,
                "<color=#9FB4CC>Не успел махнуть жезлом — машина уедет, придёт другая. Это не ошибка.</color>");

            foreach (var g in go.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
            EditorUtility.SetDirty(go);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(go.scene);
        }

        static string Section(string t) => "<b><color=#FFD36A><size=31>" + t + "</size></color></b>\n<size=10> </size>\n";
        static string Item(string k, string v) => "<b><color=#FFFFFF>" + k + ":</color></b> <color=#D8DCE4>" + v + "</color>\n<size=10> </size>\n";
        static string Group(string t, string hex) => "<size=10> </size>\n<nobr><b><color=" + hex + ">" + t + "</color></b></nobr>\n";
        static string Rank(string r, string cond) => "<nobr>  <b><color=#FFFFFF>" + r + "</color></b> <color=#9FB4CC>— " + cond + "</color></nobr>\n";

        static void Panel(Transform parent, string name, Color c, float x0, float y0, float x1, float y1)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Place((RectTransform)go.transform, x0, y0, x1, y1);
            go.GetComponent<Image>().color = c;
        }

        static void Text(Transform parent, string name, TMP_FontAsset font, float x0, float y0, float x1, float y1,
            float size, TextAlignmentOptions align, string text)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            Place((RectTransform)go.transform, x0, y0, x1, y1);
            var t = go.GetComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.fontSize = size;
            t.enableAutoSizing = true;
            t.fontSizeMin = size * 0.8f;
            t.fontSizeMax = size;
            t.alignment = align;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Truncate;
            t.lineSpacing = 4f;
            t.richText = true;
            t.color = Color.white;
            t.text = text;
        }

        // Rect in canvas pixels measured from the bottom-left corner.
        static void Place(RectTransform rt, float x0, float y0, float x1, float y1)
        {
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero;
            rt.anchoredPosition = new Vector2(x0, y0);
            rt.sizeDelta = new Vector2(x1 - x0, y1 - y0);
        }

        static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }

        /// <summary>Renders the board from the player's desk eye position plus a wide overlap check.</summary>
        public static void Capture()
        {
            var booth = GameObject.Find("DPS_World/Booth").transform;
            Shot(booth, "Assets/Screenshots/art_howtoplay_board.png", new Vector3(-0.05f, 1.5f, 0f), 62f);
            Shot(booth, "Assets/Screenshots/art_howtoplay_board_wide.png", new Vector3(0.75f, 1.5f, 0f), 95f);
        }

        static void Shot(Transform booth, string path, Vector3 local, float fov)
        {
            var camGo = new GameObject("TempHowToCam");
            var cam = camGo.AddComponent<Camera>();
            camGo.transform.position = booth.TransformPoint(local);
            camGo.transform.rotation = booth.rotation * Quaternion.LookRotation(Vector3.left);
            cam.fieldOfView = fov;
            cam.nearClipPlane = 0.02f;
            var rtex = new RenderTexture(1600, 1200, 24);
            cam.targetTexture = rtex;
            cam.Render();
            RenderTexture.active = rtex;
            var tex = new Texture2D(1600, 1200, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1600, 1200), 0, 0);
            tex.Apply();
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rtex);
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(camGo);
        }
    }
}
