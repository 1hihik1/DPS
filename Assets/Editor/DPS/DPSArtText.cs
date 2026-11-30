using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace DPS.EditorTools
{
    /// <summary>Integrates Assets/Art/Text/*.txt dialogue into gameplay + guarantees Cyrillic font coverage.</summary>
    public static class DPSArtText
    {
        public const string FontAssetPath = "Assets/Fonts/Arial_Cyrillic SDF.asset";
        public const string DriverLinesPath = DPSArtImport.TextFolder + "/driver_lines.txt";

        /// <summary>Parse driver_lines.txt: strip a leading header and numeric prefixes like "1.\t".</summary>
        public static List<string> ReadPackLines()
        {
            var result = new List<string>();
            var path = Application.dataPath + "/Art/Text/driver_lines.txt";
            if (!System.IO.File.Exists(path)) { Debug.LogWarning("[DPSArt] " + path + " missing"); return result; }
            var raw = System.IO.File.ReadAllText(path, System.Text.Encoding.UTF8);
            foreach (var line in raw.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
            {
                var s = line.Trim();
                if (s.Length == 0) continue;
                if (s == "Фразы" || s.Equals("Phrases", System.StringComparison.OrdinalIgnoreCase)) continue;
                // strip leading "N." or "N.\t" numbering
                int dot = s.IndexOf('.');
                if (dot > 0 && dot <= 3)
                {
                    var head = s.Substring(0, dot);
                    int num;
                    if (int.TryParse(head.Trim(), out num)) s = s.Substring(dot + 1).Trim();
                }
                if (s.Length > 0) result.Add(s);
            }
            return result;
        }

        /// <summary>Item 7: integrate pack text assets. Rebuilds Cyrillic font + verifies pack glyphs. Idempotent.</summary>
        public static void IntegrateDriverLines()
        {
            var pack = ReadPackLines();
            Debug.Log("[DPSArt] driver_lines.txt parsed lines=" + pack.Count);

            // Font must contain every Cyrillic glyph used by pack + CarData + labels.
            var font = DPSPhase3Builder.BuildFontAsset();
            if (font != null)
            {
                var all = new System.Text.StringBuilder();
                foreach (var l in pack) all.Append(l).Append('\n');
                all.Append("АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюя");
                all.Append("ИТОГИ СМЕНЫЗадержаноОшибокВзятокВердиктНОВАЯ СМЕНАТИПИЧНЫЙ ДПС VRСТАРТСТАРШИЙ ИНСПЕКТОР");
                all.Append("В РОЗЫСКЕ₽‰«»—–…№°");
                // Pull integrated CarData pack strings too.
                var t = System.Type.GetType("DPS.CarData, Assembly-CSharp");
                if (t != null)
                {
                    var f = t.GetField("DriverLinesPack", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                    var arr = f != null ? f.GetValue(null) as string[] : null;
                    if (arr != null) foreach (var l in arr) all.Append(l).Append(' ');
                }
                var check = new System.Text.StringBuilder();
                foreach (var ch in all.ToString()) if (!char.IsWhiteSpace(ch)) check.Append(ch);
                string addMissing;
                font.TryAddCharacters(check.ToString(), out addMissing);
                uint[] missing;
                bool ok = font.HasCharacters(check.ToString(), out missing, true, false);
                if (!ok)
                    Debug.LogWarning("[DPSArt] glyphs missing from Arial_Cyrillic SDF count=" + (missing != null ? missing.Length : -1));
                else
                    Debug.Log("[DPSArt] Arial_Cyrillic SDF covers all integrated Cyrillic (glyphCount=" + font.glyphTable.Count + ").");
                EditorUtility.SetDirty(font);
            }
            AssetDatabase.SaveAssets();
        }

        public static TMP_FontAsset Font() => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
    }
}
