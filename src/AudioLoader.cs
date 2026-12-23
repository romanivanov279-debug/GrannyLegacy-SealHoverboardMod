using System;
using System.IO;
using System.Text;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace GrannyLegacySealMod
{
    public static class SealAudioBank
    {
        public static AudioClip ChaseMusic { get; private set; }
        public static AudioClip HoverboardHum { get; private set; }
        public static AudioClip HoverboardThrow { get; private set; }
        public static AudioClip HoverboardLand { get; private set; }
        public static AudioClip HoverboardMount { get; private set; }
        public static AudioClip SealCrawlSlap { get; private set; }
        public static AudioClip SealBark { get; private set; }
        public static AudioClip SealFlipperSlap { get; private set; }
        public static AudioClip SealKnockoutSlam { get; private set; }
        public static AudioClip SealPlushSqueak { get; private set; }
        public static AudioClip SealPlushBounce { get; private set; }
        public static AudioClip SealDriftWhoosh { get; private set; }

        private static bool _loaded;

        public static void EnsureLoaded(string pluginDir)
        {
            if (_loaded && ChaseMusic != null) return;
            _loaded = true;

            string audioDir = Path.Combine(pluginDir, "Audio");
            Plugin.Log.LogInfo($"[SealAudioBank] Loading WAV assets from: {audioDir}");

            // Allow user to drop a custom_chase.wav to override the built-in funny chase music!
            string customChase = Path.Combine(audioDir, "custom_chase.wav");
            string defaultChase = Path.Combine(audioDir, "chase_music.wav");
            ChaseMusic = File.Exists(customChase)
                ? LoadWav(customChase, "SealChaseMusicCustom")
                : LoadWav(defaultChase, "SealChaseMusic");

            HoverboardHum = LoadWav(Path.Combine(audioDir, "hoverboard_hum.wav"), "HoverboardHum");
            HoverboardThrow = LoadWav(Path.Combine(audioDir, "hoverboard_throw.wav"), "HoverboardThrow");
            HoverboardLand = LoadWav(Path.Combine(audioDir, "hoverboard_land.wav"), "HoverboardLand");
            HoverboardMount = LoadWav(Path.Combine(audioDir, "hoverboard_mount.wav"), "HoverboardMount");
            SealCrawlSlap = LoadWav(Path.Combine(audioDir, "seal_crawl_slap.wav"), "SealCrawlSlap");
            SealBark = LoadWav(Path.Combine(audioDir, "seal_bark.wav"), "SealBark");
            SealFlipperSlap = LoadWav(Path.Combine(audioDir, "seal_flipper_slap.wav"), "SealFlipperSlap");
            SealKnockoutSlam = LoadWav(Path.Combine(audioDir, "seal_knockout_slam.wav"), "SealKnockoutSlam");
            SealPlushSqueak = LoadWav(Path.Combine(audioDir, "seal_plush_squeak.wav"), "SealPlushSqueak");
            SealPlushBounce = LoadWav(Path.Combine(audioDir, "seal_plush_bounce.wav"), "SealPlushBounce");
            SealDriftWhoosh = LoadWav(Path.Combine(audioDir, "seal_drift_whoosh.wav"), "SealDriftWhoosh");
        }

        private static AudioClip LoadWav(string filePath, string clipName)
        {
            try
            {
                if (!File.Exists(filePath))
                {
                    Plugin.Log.LogWarning($"[SealAudioBank] Missing audio file: {filePath}");
                    return null;
                }

                byte[] bytes = File.ReadAllBytes(filePath);
                if (bytes.Length < 44 || Encoding.ASCII.GetString(bytes, 0, 4) != "RIFF")
                {
                    Plugin.Log.LogError($"[SealAudioBank] Invalid WAV header: {filePath}");
                    return null;
                }

                int channels = 1;
                int sampleRate = 44100;
                int bitsPerSample = 16;
                int dataOffset = -1;
                int dataSize = 0;

                int pos = 12;
                while (pos + 8 <= bytes.Length)
                {
                    string chunkId = Encoding.ASCII.GetString(bytes, pos, 4);
                    int chunkSize = BitConverter.ToInt32(bytes, pos + 4);
                    pos += 8;
                    if (chunkId == "fmt ")
                    {
                        channels = BitConverter.ToInt16(bytes, pos + 2);
                        sampleRate = BitConverter.ToInt32(bytes, pos + 4);
                        bitsPerSample = BitConverter.ToInt16(bytes, pos + 14);
                    }
                    else if (chunkId == "data")
                    {
                        dataOffset = pos;
                        dataSize = Math.Min(chunkSize, bytes.Length - pos);
                        break;
                    }
                    pos += chunkSize + (chunkSize & 1);
                }

                if (dataOffset < 0 || bitsPerSample != 16 || channels < 1 || channels > 2)
                {
                    Plugin.Log.LogError($"[SealAudioBank] Unsupported WAV format (bits={bitsPerSample}, ch={channels}): {filePath}");
                    return null;
                }

                int totalFloats = dataSize / 2;
                int sampleFrames = totalFloats / channels;
                float[] samples = new float[totalFloats];
                const float inv32768 = 1f / 32768f;

                for (int i = 0; i < totalFloats; i++)
                {
                    short s = BitConverter.ToInt16(bytes, dataOffset + i * 2);
                    samples[i] = s * inv32768;
                }

                AudioClip clip = AudioClip.Create(clipName, sampleFrames, channels, sampleRate, false);
                clip.hideFlags = HideFlags.DontUnloadUnusedAsset;
                clip.SetData(new Il2CppStructArray<float>(samples), 0);
                Plugin.Log.LogInfo($"[SealAudioBank] Loaded {clipName}: {sampleFrames / (float)sampleRate:F2}s ({channels}ch @ {sampleRate}Hz)");
                return clip;
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError($"[SealAudioBank] Failed to load {filePath}: {ex}");
                return null;
            }
        }
    }
}
