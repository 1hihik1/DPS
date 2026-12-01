using System.Collections.Generic;
using UnityEngine;

namespace DPS
{
    /// <summary>
    /// Drop-in names for real recordings. Put a file named exactly like the string value
    /// (e.g. <c>whistle.ogg</c>) into <c>Assets/Resources/Audio/</c> and it plays automatically.
    /// </summary>
    public static class SfxNames
    {
        public const string Whistle = "whistle";
        public const string BeepClean = "beep_clean";
        public const string BeepDrunk = "beep_drunk";
        public const string ButtonClick = "button_click";
        public const string FlashlightClick = "flashlight_click";
        public const string TrunkOpen = "trunk_open";
        public const string CashPickup = "cash_pickup";
        public const string CashCollect = "cash_collect";
        public const string Bribe = "bribe";
        public const string Allow = "allow";
        public const string Detain = "detain";
        public const string Honk = "honk";
        public const string Engine = "engine";
    }

    /// <summary>
    /// Audio playback helper. Looks up <c>Resources/Audio/&lt;name&gt;</c> first, then an
    /// Inspector-assigned clip; if neither exists it stays silent. No procedural synthesis.
    /// </summary>
    public static class SimpleAudioSynth
    {
        public const string ResourcesFolder = "Audio/";

        static readonly Dictionary<string, AudioClip> Cache = new Dictionary<string, AudioClip>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache()
        {
            Cache.Clear();
        }

        /// <summary>Returns the clip at Resources/Audio/<paramref name="name"/>, or null.</summary>
        public static AudioClip Get(string name)
        {
            if (string.IsNullOrEmpty(name))
                return null;

            if (Cache.TryGetValue(name, out var cached))
                return cached;

            var clip = Resources.Load<AudioClip>(ResourcesFolder + name);
            Cache[name] = clip;
            return clip;
        }

        /// <summary>Resolves the clip to play: Resources override first, then the Inspector clip.</summary>
        public static AudioClip Resolve(string name, AudioClip custom)
        {
            var clip = Get(name);
            return clip != null ? clip : custom;
        }

        public static void Play(AudioSource source, AudioClip custom, string name,
                                float volume = 1f, float pitch = 1f)
        {
            if (source == null)
                return;

            var clip = Resolve(name, custom);
            if (clip == null)
                return;

            source.pitch = pitch;
            source.PlayOneShot(clip, Mathf.Clamp01(volume));
        }
    }
}
