using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace DPS.EditorTools
{
    /// <summary>Re-skin Start / Summary / Wanted boards with pack art. Hides duplicate baked text. Idempotent.</summary>
    public static class DPSArtUI
    {
        const string FontPath = DPSArtText.FontAssetPath;

        // ---------------- Start screen ----------------
        public static void BuildStart()
        {
            var start = Find("StartPanel"); if (start == null) return;
            var bg = EnsureImage(start, "StartBg", DPSArtImport.UiFolder + "/ui_start_bg.png", fullStretch: true, asFirst: true);
            bg.preserveAspect = true;

            Hide(start, "Title"); Hide(start, "Header");
            // Old blue header bar lives on the parent StartBoard canvas, above StartPanel.
            if (start.transform.parent != null)
            {
                var tb = start.transform.parent.Find("TitleBar"); if (tb != null) tb.gameObject.SetActive(false);
                var tt = start.transform.parent.Find("Title"); if (tt != null) tt.gameObject.SetActive(false);
            }
            HideTMP(start, "ТИПИЧНЫЙ ДПС"); HideTMP(start, "НАЧАТЬ СМЕНУ"); HideTMP(start, "СТАРТ");

            var intro = FindDeep(start, "Intro");
            if (intro != null)
            {
                var t = intro.GetComponent<TMP_Text>();
                if (t != null)
                {
                    t.font = Font(); t.color = new Color(0.92f, 0.94f, 1f, 1f); t.alignment = TextAlignmentOptions.Center;
                    t.text = "Останови 5 машин и проверь водителей.\nВзятки не брать! (Наверное.)";
                    t.textWrappingMode = TextWrappingModes.NoWrap;
                    t.enableAutoSizing = true; t.fontSizeMin = 18f; t.fontSizeMax = 40f;
                }
                // logo ends ~0.5 of panel height; instruction sits between logo and button.
                var rt = intro.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.12f, 0.29f); rt.anchorMax = new Vector2(0.88f, 0.46f);
                rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero; rt.anchoredPosition = Vector2.zero;
            }

            // Start button: ui_button_bg_1 has «СТАРТ» baked; hide duplicate TMP label.
            var btn = FindDeep(start, "StartButton");
            if (btn != null)
            {
                var img = btn.GetComponent<Image>();
                if (img != null) { img.sprite = DPSArtImport.Sprite(DPSArtImport.UiFolder + "/ui_button_bg_1.png"); img.type = Image.Type.Simple; img.color = Color.white; }
                if (img != null) img.preserveAspect = true;
                Anchor(btn.GetComponent<RectTransform>(), 0.30f, 0.06f, 0.70f, 0.25f);
                var b = btn.GetComponent<Button>(); if (b != null && img != null) b.targetGraphic = img;
                var label = FindDeep(btn, "Label"); if (label != null) label.gameObject.SetActive(false);
                HideTMP(btn, "СТАРТ"); HideTMP(btn, "НАЧАТЬ СМЕНУ");
            }
            Mark(start);
        }

        // ---------------- Summary screen ----------------
        public static void BuildSummary()
        {
            var sum = Find("SummaryPanel"); if (sum == null) return;
            var bg = EnsureImage(sum, "SummaryBg", DPSArtImport.UiFolder + "/ui_summary_bg.png", fullStretch: false, asFirst: true);
            bg.preserveAspect = true;
            // Fixed 4:3 rect pinned to the top and pushed 110 units up into the empty band of StartBoard
            // (old title bar area), so the free dark strip under the art holds the comment + button.
            var bgRt = bg.rectTransform;
            bgRt.anchorMin = bgRt.anchorMax = new Vector2(0.5f, 1f); bgRt.pivot = new Vector2(0.5f, 1f);
            bgRt.sizeDelta = new Vector2(933f, 700f); bgRt.anchoredPosition = new Vector2(0f, 110f); bgRt.localScale = Vector3.one;

            // hide duplicate static title + baked row labels (our values sit inside the drawn boxes).
            var summaryText = FindDeep(sum, "SummaryText"); if (summaryText != null) summaryText.gameObject.SetActive(false);
            Hide(sum, "Title"); Hide(sum, "Header");
            HideTMP(sum, "ИТОГИ СМЕНЫ"); HideTMP(sum, "Задержано:"); HideTMP(sum, "Ошибок:"); HideTMP(sum, "Взяток:"); HideTMP(sum, "Вердикт:");

            // 4 boxed values are children of SummaryBg; anchors = box pixel rects of the 1024x768 artwork.
            var v1 = MakeValue(BgChild(sum, bg, "SummaryDetainedValue"), "SummaryDetainedValue", new Vector2(0.452f, 0.611f), new Vector2(0.726f, 0.705f), TextAlignmentOptions.Center);
            var v2 = MakeValue(BgChild(sum, bg, "SummaryErrorsValue"), "SummaryErrorsValue", new Vector2(0.452f, 0.490f), new Vector2(0.726f, 0.584f), TextAlignmentOptions.Center);
            var v3 = MakeValue(BgChild(sum, bg, "SummaryBribesValue"), "SummaryBribesValue", new Vector2(0.452f, 0.370f), new Vector2(0.726f, 0.464f), TextAlignmentOptions.Center);
            v3.fontSizeMin = 14f; v3.margin = new Vector4(12f, 6f, 12f, 6f);
            var v4 = MakeValue(BgChild(sum, bg, "SummaryVerdictValue"), "SummaryVerdictValue", new Vector2(0.452f, 0.235f), new Vector2(0.943f, 0.330f), TextAlignmentOptions.Center);
            v4.margin = new Vector4(18f, 8f, 18f, 8f); v4.fontSizeMin = 14f; v4.fontSizeMax = 40f;
            v1.text = "0"; v2.text = "0"; v3.text = "0"; v4.text = "-";

            // Humorous remark + breakdown: dark band between art frame (panel y≈0.32) and the button (≤0.145).
            var comment = MakeValue(sum, "SummaryCommentText", new Vector2(0.06f, 0.165f), new Vector2(0.94f, 0.315f), TextAlignmentOptions.Center);
            comment.fontStyle = FontStyles.Normal; comment.color = Color.white; comment.richText = true;
            comment.fontSizeMin = 14f; comment.fontSizeMax = 34f; comment.textWrappingMode = TextWrappingModes.Normal;
            comment.margin = new Vector4(8f, 4f, 8f, 4f); comment.lineSpacing = 6f;
            comment.text = "";

            // Restart / Next Shift button: blank ui_button_bg_2 + clean dark bold TMP «НОВАЯ СМЕНА».
            var btn = FindDeep(sum, "NewShiftButton");
            if (btn != null)
            {
                var img = btn.GetComponent<Image>();
                if (img != null) { img.sprite = DPSArtImport.Sprite(DPSArtImport.UiFolder + "/ui_button_bg_2.png"); img.type = Image.Type.Simple; img.color = Color.white; }
                if (img != null) img.preserveAspect = true;
                // bottom strip of the panel (below the drawn frame, which ends ~0.17 of height).
                Anchor(btn.GetComponent<RectTransform>(), 0.32f, 0.012f, 0.68f, 0.145f);
                var b = btn.GetComponent<Button>(); if (b != null && img != null) b.targetGraphic = img;
                var label = FindDeep(btn, "Label");
                TMP_Text t;
                if (label != null) { label.gameObject.SetActive(true); t = label.GetComponent<TMP_Text>(); }
                else t = MakeValue(btn.gameObject, "Label", new Vector2(0.14f, 0.2f), new Vector2(0.86f, 0.8f), TextAlignmentOptions.Center);
                if (t != null)
                {
                    Anchor(t.rectTransform, 0.14f, 0.2f, 0.86f, 0.8f);
                    t.font = Font(); t.text = "НОВАЯ СМЕНА"; t.color = new Color(0.08f, 0.08f, 0.1f, 1f); t.fontStyle = FontStyles.Bold; t.alignment = TextAlignmentOptions.Center;
                    t.enableAutoSizing = true; t.fontSizeMin = 18f; t.fontSizeMax = 44f; t.textWrappingMode = TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Overflow; t.margin = Vector4.zero;
                }
            }

            // wire ShiftManager
            var shift = Object.FindAnyObjectByType<DPS.ShiftManager>(FindObjectsInactive.Include);
            if (shift != null)
            {
                var so = new SerializedObject(shift);
                SetRef(so, "summaryDetainedText", v1); SetRef(so, "summaryErrorsText", v2);
                SetRef(so, "summaryBribesText", v3); SetRef(so, "summaryVerdictText", v4);
                SetRef(so, "summaryCommentText", comment);
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            Mark(sum);
        }

        // ---------------- Wanted board ----------------
        public static void BuildWanted()
        {
            var wb = Find("WantedBoard"); if (wb == null) return;

            var bg = FindDeep(wb, "Background");
            if (bg == null) bg = EnsureImage(wb, "Background", null, fullStretch: false, asFirst: true).gameObject.transform;
            var bgImg = bg.GetComponent<Image>();
            if (bgImg != null) { bgImg.sprite = DPSArtImport.Sprite(DPSArtImport.WantedPosters[0]); bgImg.preserveAspect = true; bgImg.color = Color.white; }
            // poster occupies top, never under text; footer strip beneath.
            var bgRt = bg.GetComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0f, 0.42f); bgRt.anchorMax = new Vector2(1f, 1f);
            bgRt.offsetMin = Vector2.zero; bgRt.offsetMax = Vector2.zero;

            Hide(wb, "Title"); Hide(wb, "Header"); Hide(wb, "PlateBg"); HideTMP(wb, "В РОЗЫСКЕ");

            var footer = Child(wb, "WantedFooter");
            var frt = footer.GetComponent<RectTransform>();
            // footer strip sits between poster and the existing StatusBar (bottom 0..0.22).
            frt.anchorMin = new Vector2(0.05f, 0.23f); frt.anchorMax = new Vector2(0.95f, 0.41f); frt.offsetMin = Vector2.zero; frt.offsetMax = Vector2.zero;
            var fImg = footer.GetComponent<Image>(); if (fImg == null) fImg = footer.AddComponent<Image>();
            fImg.color = new Color(0.04f, 0.04f, 0.05f, 0.95f);
            footer.transform.SetAsLastSibling();

            var plate = FindDeep(wb, "WantedPlateText");
            var crime = FindDeep(wb, "WantedCrimeText");
            if (plate != null) { Reparent(plate, footer); Anchor(plate.GetComponent<RectTransform>(), 0.04f, 0.5f, 0.96f, 0.92f); var pt = plate.GetComponent<TMP_Text>(); pt.font = Font(); pt.color = Color.white; pt.alignment = TextAlignmentOptions.Center; pt.enableAutoSizing = true; }
            if (crime != null) { Reparent(crime, footer); Anchor(crime.GetComponent<RectTransform>(), 0.04f, 0.08f, 0.96f, 0.48f); var ct = crime.GetComponent<TMP_Text>(); ct.font = Font(); ct.color = new Color(1f, 0.85f, 0.3f, 1f); ct.alignment = TextAlignmentOptions.Center; ct.enableAutoSizing = true; }
            if (plate != null) plate.transform.SetAsLastSibling(); if (crime != null) crime.transform.SetAsLastSibling();

            // shift status stays; keep it on top of footer area but it's separate bar -> keep original placement if present.
            var shift = Object.FindAnyObjectByType<DPS.ShiftManager>(FindObjectsInactive.Include);
            if (shift != null)
            {
                var so = new SerializedObject(shift);
                SetRef(so, "wantedBoardImage", bgImg);
                // 4 wanted posters, random per shift.
                var arr = new System.Collections.Generic.List<Object>();
                foreach (var p in DPSArtImport.WantedPosters) { var s = DPSArtImport.Sprite(p); if (s != null) arr.Add(s); }
                var prop = so.FindProperty("wantedPosters");
                if (prop != null) { prop.arraySize = arr.Count; for (int i = 0; i < arr.Count; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = arr[i]; }
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            Mark(wb);
        }

        // ---------------- helpers ----------------
        public static TMP_FontAsset Font() => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);

        static TMP_Text MakeValue(GameObject parent, string name, Vector2 aMin, Vector2 aMax, TextAlignmentOptions align)
        {
            var child = Child(parent, name);
            var t = child.GetComponent<TMP_Text>(); if (t == null) t = child.AddComponent<TextMeshProUGUI>();
            if (child.GetComponent<RectTransform>() == null) child.AddComponent<RectTransform>();
            var rt = child.GetComponent<RectTransform>();
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            t.font = Font(); t.color = new Color(1f, 0.95f, 0.75f, 1f); t.alignment = align;
            t.enableAutoSizing = true; t.fontSizeMin = 8f; t.fontSizeMax = 64f; t.fontStyle = FontStyles.Bold;
            t.textWrappingMode = TextWrappingModes.NoWrap; t.raycastTarget = false;
            t.margin = new Vector4(6f, 4f, 6f, 4f);
            child.transform.SetAsLastSibling();
            return t;
        }

        /// <summary>Returns SummaryBg as parent, moving a value created by older passes from the panel root.</summary>
        static GameObject BgChild(GameObject panel, Image bg, string name)
        {
            var old = panel.transform.Find(name);
            if (old != null) old.SetParent(bg.transform, false);
            return bg.gameObject;
        }

        static void Anchor(RectTransform rt, float x0, float y0, float x1, float y1)
        { rt.anchorMin = new Vector2(x0, y0); rt.anchorMax = new Vector2(x1, y1); rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero; }

        static void Reparent(Transform t, GameObject parent) { t.SetParent(parent.transform, false); }

        static Image EnsureImage(GameObject parent, string name, string spritePath, bool fullStretch, bool asFirst)
        {
            var child = Child(parent, name);
            var img = child.GetComponent<Image>(); if (img == null) img = child.AddComponent<Image>();
            if (!string.IsNullOrEmpty(spritePath)) img.sprite = DPSArtImport.Sprite(spritePath);
            img.raycastTarget = false; img.color = Color.white;
            var rt = child.GetComponent<RectTransform>();
            if (fullStretch) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero; rt.anchoredPosition = Vector2.zero; rt.localScale = Vector3.one; }
            if (asFirst) child.transform.SetAsFirstSibling();
            return img;
        }

        static GameObject Child(GameObject parent, string name)
        {
            var t = parent.transform.Find(name);
            if (t != null) return t.gameObject;
            var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent.transform, false); return go;
        }

        static void Hide(UnityEngine.Object root, string name) { var t = FindDeep(root, name); if (t != null) t.gameObject.SetActive(false); }

        static void HideTMP(UnityEngine.Object root, string contains)
        {
            foreach (var t in Tr(root).GetComponentsInChildren<TMP_Text>(true))
                if (t.text != null && t.text.IndexOf(contains, System.StringComparison.OrdinalIgnoreCase) >= 0 && !t.name.StartsWith("Summary") && !t.name.StartsWith("Wanted"))
                    t.gameObject.SetActive(false);
        }

        static void SetRef(SerializedObject so, string field, UnityEngine.Object val) { var p = so.FindProperty(field); if (p != null) p.objectReferenceValue = val; }

        static GameObject Find(string name)
        {
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t.name == name) return t.gameObject;
            return null;
        }

        static Transform FindDeep(UnityEngine.Object root, string name)
        {
            if (root == null) return null;
            foreach (var t in Tr(root).GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        static Transform Tr(UnityEngine.Object o){ return o is GameObject ? ((GameObject)o).transform : ((UnityEngine.Component)o).transform; }

        static void Mark(GameObject go) { EditorUtility.SetDirty(go); UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(go.scene); }
    }
}


