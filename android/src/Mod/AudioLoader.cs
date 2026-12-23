using System;
using System.IO;
using System.Reflection;
using System.Text;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MelonLoader;
using MelonLoader.Utils;
using UnityEngine;

namespace GrannyLegacySealMod.Android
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

        private static bool _loaded;

        public static void EnsureLoaded()
        {
            if (_loaded && ChaseMusic != null) return;
            _loaded = true;

            MelonLogger.Msg("[SealAudioBank] Loading embedded Android WAV assets...");

            // Optional custom chase music override on Android: /Android/data/<pkg>/files/Mods/custom_chase.wav
            try
            {
                string customPath = Path.Combine(MelonEnvironment.ModsDirectory, "custom_chase.wav");
                if (File.Exists(customPath))
                {
                    ChaseMusic = LoadWavBytes(File.ReadAllBytes(customPath), "SealChaseMusicCustom");
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"[SealAudioBank] Custom chase check skipped: {ex.Message}");
            }

            if (ChaseMusic == null)
                ChaseMusic = LoadEmbeddedWav("Audio.chase_music.wav", "SealChaseMusic");

            HoverboardHum = LoadEmbeddedWav("Audio.hoverboard_hum.wav", "HoverboardHum");
            HoverboardThrow = LoadEmbeddedWav("Audio.hoverboard_throw.wav", "HoverboardThrow");
            HoverboardLand = LoadEmbeddedWav("Audio.hoverboard_land.wav", "HoverboardLand");
            HoverboardMount = LoadEmbeddedWav("Audio.hoverboard_mount.wav", "HoverboardMount");
            SealCrawlSlap = LoadEmbeddedWav("Audio.seal_crawl_slap.wav", "SealCrawlSlap");
            SealBark = LoadEmbeddedWav("Audio.seal_bark.wav", "SealBark");
        }

        private static AudioClip LoadEmbeddedWav(string resourceName, string clipName)
        {
            try
            {
                var asm = Assembly.GetExecutingAssembly();
                using Stream s = asm.GetManifestResourceStream(resourceName);
                if (s == null)
                {
                    MelonLogger.Warning($"[SealAudioBank] Embedded resource missing: {resourceName}");
                    return null;
                }
                using var ms = new MemoryStream();
                s.CopyTo(ms);
                return LoadWavBytes(ms.ToArray(), clipName);
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"[SealAudioBank] Failed loading embedded {resourceName}: {ex}");
                return null;
            }
        }

        private static AudioClip LoadWavBytes(byte[] bytes, string clipName)
        {
            try
            {
                if (bytes == null || bytes.Length < 44 || Encoding.ASCII.GetString(bytes, 0, 4) != "RIFF")
                {
                    MelonLogger.Error($"[SealAudioBank] Invalid WAV header for {clipName}");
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
                    MelonLogger.Error($"[SealAudioBank] Unsupported WAV format (bits={bitsPerSample}, ch={channels}) for {clipName}");
                    return null;
                }

                int totalFloats = dataSize / 2;
                int sampleFrames = totalFloats / channels;
                float[] samples = new float[totalFloats];
                const float inv32768 = 1f / 32768f;

                for (int i = 0; i < totalFloats; i++)
                {
                    short val = BitConverter.ToInt16(bytes, dataOffset + i * 2);
                    samples[i] = val * inv32768;
                }

                AudioClip clip = AudioClip.Create(clipName, sampleFrames, channels, sampleRate, false);
                clip.hideFlags = HideFlags.DontUnloadUnusedAsset;
                clip.SetData(new Il2CppStructArray<float>(samples), 0);
                MelonLogger.Msg($"[SealAudioBank] Loaded {clipName}: {sampleFrames / (float)sampleRate:F2}s ({channels}ch @ {sampleRate}Hz)");
                return clip;
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"[SealAudioBank] WAV parse error for {clipName}: {ex}");
                return null;
            }
        }
    }
}
