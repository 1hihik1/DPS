using UnityEditor;
using UnityEngine;

namespace DPS.EditorTools
{
    /// <summary>Quest-friendly TextureImporter settings for the 2D art pack + sprite/texture loading.</summary>
    public static class DPSArtImport
    {
        public const string UiFolder = "Assets/Art/UI";
        public const string DecalsFolder = "Assets/Art/Decals";
        public const string FxFolder = "Assets/Art/fx";
        public const string TextFolder = "Assets/Art/Text";

        public const string PlateBg = DecalsFolder + "/ui_plate_bg.png";
        public const string GlowSoft = FxFolder + "/fx_glow_soft.png";
        public const string PassportSpread1 = DecalsFolder + "/tex_passport_spread_1.png";
        public const string PassportSpread2 = DecalsFolder + "/tex_passport_spread_2.png";

        public static readonly string[] UiSprites =
        {
            UiFolder + "/ui_start_bg.png", UiFolder + "/ui_summary_bg.png",
            UiFolder + "/ui_button_bg_1.png", UiFolder + "/ui_button_bg_2.png",
        };

        public static readonly string[] WantedPosters =
        {
            DecalsFolder + "/ui_wanted_bg_1.png", DecalsFolder + "/ui_wanted_bg_2.png",
            DecalsFolder + "/ui_wanted_bg_3.png", DecalsFolder + "/ui_wanted_bg_4.png",
        };

        public static readonly string[] Posters =
        {
            DecalsFolder + "/poster_01.png", DecalsFolder + "/poster_02.png",
            DecalsFolder + "/poster_03.png", DecalsFolder + "/poster_04.png",
        };

        public const string SignStop = DecalsFolder + "/sign_stop.png";
        public const string SignDps50m = DecalsFolder + "/sign_dps_50m.png";

        /// <summary>Step 2: apply Quest-friendly import settings. Idempotent; safe to re-run.</summary>
        public static void Configure()
        {
            // UI sprites + plate backing + wanted posters: Sprite, no mips, alpha transparency, 1024 max.
            foreach (var p in UiSprites) SetSprite(p, 1024, Clamp(p));
            foreach (var p in WantedPosters) SetSprite(p, 1024, true);
            SetSprite(PlateBg, 1024, true);

            // World-space signs / posters / passports: keep type, alpha transparency, 1024 max, clamp.
            foreach (var p in Posters) SetWorld(p, 1024, true);
            SetWorld(SignStop, 1024, true);
            SetWorld(SignDps50m, 1024, true);
            SetWorld(PassportSpread1, 1024, true);
            SetWorld(PassportSpread2, 1024, true);
            SetWorld(GlowSoft, 512, true); // fx glow: 512 max

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        static bool Clamp(string _) => true; // UI + world art never tiles in our usage

        public static void SetSprite(string path, int maxSize, bool clamp)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) { Debug.LogWarning("[DPSArt] missing texture " + path); return; }
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.mipmapEnabled = false;
            imp.alphaIsTransparency = true;
            imp.alphaSource = TextureImporterAlphaSource.FromInput;
            imp.maxTextureSize = maxSize;
            imp.wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            imp.sRGBTexture = true;
            imp.isReadable = false;
            imp.SaveAndReimport();
        }

        public static void SetWorld(string path, int maxSize, bool clamp)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) { Debug.LogWarning("[DPSArt] missing texture " + path); return; }
            imp.mipmapEnabled = false;
            imp.alphaIsTransparency = true;
            imp.alphaSource = TextureImporterAlphaSource.FromInput;
            imp.maxTextureSize = maxSize;
            imp.wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            imp.sRGBTexture = true;
            imp.SaveAndReimport();
        }

        public static Sprite Sprite(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(path);
        public static Texture2D Tex(string path) => AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
}
