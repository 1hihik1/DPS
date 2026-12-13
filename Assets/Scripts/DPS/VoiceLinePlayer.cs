using System.Collections.Generic;
using UnityEngine;

namespace DPS
{
    /// <summary>
    /// Plays recorded driver phrases from Resources/Voice/&lt;category&gt;. Empty or missing folders are
    /// silently ignored, so lines can be dropped in later without touching code or the scene.
    ///
    /// Voice playback can be temporarily disabled via <see cref="VoiceEnabled"/>. When disabled, no
    /// audio is produced, but a clip is still picked and returned so callers keep showing text subtitles.
    /// </summary>
    public static class VoiceLinePlayer
    {
        /// <summary>
        /// TEMPORARILY DISABLED: set to false to silence spoken driver voice lines while keeping
        /// subtitles (clip labels) and all fallback text. Set back to true to restore audio.
        /// </summary>
        public static bool VoiceEnabled = false;
        public const string StopSober = "Stop_Sober";
        public const string StopDrunk = "Stop_Drunk";
        public const string BribeOffer = "Bribe_Offer";
        public const string BribeAccept = "Bribe_Accept";
        public const string TrunkContraband = "Trunk_Contraband";
        public const string Allow = "Allow";
        public const string Detain = "Detain";
        public const string Impatient = "Impatient";

        static readonly Dictionary<string, AudioClip[]> s_Clips = new Dictionary<string, AudioClip[]>();
        static readonly Dictionary<string, AudioClip> s_Last = new Dictionary<string, AudioClip>();
        static AudioSource s_Source;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Clips.Clear();
            s_Last.Clear();
            s_Source = null;
        }

        public static bool IsPlaying => VoiceEnabled && s_Source != null && s_Source.isPlaying;

        public static bool HasClips(string category)
        {
            return GetClips(category).Length > 0;
        }

        /// <summary>
        /// Picks one clip from the category. Returns the clip picked, or null when nothing was picked
        /// (empty folder, or interrupt=false while a voice is already playing). When voice playback is
        /// disabled (<see cref="VoiceEnabled"/> = false) no audio is produced, but the picked clip is
        /// still returned so subtitles keep working.
        /// </summary>
        public static AudioClip Play(string category, Vector3 worldPos, bool interrupt = true)
        {
            var clips = GetClips(category);
            if (clips.Length == 0)
                return null;

            // Voice disabled: no audio, but still pick a clip so text subtitles render.
            if (!VoiceEnabled)
            {
                if (s_Source != null && s_Source.isPlaying)
                    s_Source.Stop();
                return PickClip(category, clips);
            }

            var source = GetSource();
            if (source.isPlaying)
            {
                if (!interrupt)
                    return null;
                source.Stop();
            }

            var clip = PickClip(category, clips);
            source.transform.position = worldPos;
            source.clip = clip;
            source.Play();
            return clip;
        }

        /// <summary>Subtitle form of a clip name: strip audio extensions, '_' -> ' ', trim edges.</summary>
        public static string ClipLabel(AudioClip clip)
        {
            if (clip == null || string.IsNullOrEmpty(clip.name))
                return string.Empty;

            var label = clip.name;
            for (var i = 0; i < 2; i++)
            {
                if (label.EndsWith(".ogg", System.StringComparison.OrdinalIgnoreCase) ||
                    label.EndsWith(".m4a", System.StringComparison.OrdinalIgnoreCase) ||
                    label.EndsWith(".wav", System.StringComparison.OrdinalIgnoreCase))
                {
                    label = label.Substring(0, label.Length - 4);
                }
            }

            label = label.Replace('_', ' ').Trim().TrimEnd('.', ' ').Trim();
            while (label.Contains("  "))
                label = label.Replace("  ", " ");

            return label;
        }

        static AudioClip[] GetClips(string category)
        {
            if (string.IsNullOrEmpty(category))
                return System.Array.Empty<AudioClip>();

            if (!s_Clips.TryGetValue(category, out var clips))
            {
                clips = Resources.LoadAll<AudioClip>("Voice/" + category) ?? System.Array.Empty<AudioClip>();
                s_Clips[category] = clips;
            }

            return clips;
        }

        static AudioClip PickClip(string category, AudioClip[] clips)
        {
            s_Last.TryGetValue(category, out var last);
            var clip = clips[Random.Range(0, clips.Length)];

            if (clips.Length > 1 && clip == last)
            {
                // Shift to a neighbour instead of re-rolling, so the pick is always a different clip.
                var index = System.Array.IndexOf(clips, clip);
                clip = clips[(index + Random.Range(1, clips.Length)) % clips.Length];
            }

            s_Last[category] = clip;
            return clip;
        }

        static AudioSource GetSource()
        {
            if (s_Source != null)
                return s_Source;

            var host = new GameObject("DPS_VoiceLinePlayer");
            Object.DontDestroyOnLoad(host);
            s_Source = host.AddComponent<AudioSource>();
            s_Source.volume = 1f;
            s_Source.spatialBlend = 0.35f;
            s_Source.minDistance = 4f;
            s_Source.maxDistance = 20f;
            s_Source.rolloffMode = AudioRolloffMode.Linear;
            s_Source.loop = false;
            s_Source.playOnAwake = false;
            return s_Source;
        }
    }
}
