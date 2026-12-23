using System;
using System.IO;
using MelonLoader.Modules;
using MelonLoader.Utils;

namespace GrannyLegacySealMod.AutoDeployer
{
    /// <summary>
    /// Built-in LemonLoader CompatibilityLayer module automatically loaded by MelonLoader
    /// for "Omega Mega Gigal Intel" (Granny: Legacy).
    /// Deploys the bundled GrannyLegacySealMod.Android.dll from MelonLoader/SealMod/ into Mods/
    /// right before MelonLoader loads mods, enabling a 100% self-contained single-APK experience!
    /// </summary>
    public class SealModAutoDeployer : MelonModule
    {
        public override void OnInitialize()
        {
            try
            {
                string bundledDir = Path.Combine(MelonEnvironment.MelonLoaderDirectory, "SealMod");
                string bundledDll = Path.Combine(bundledDir, "GrannyLegacySealMod.Android.dll");
                string modsDir = MelonEnvironment.ModsDirectory;
                string destDll = Path.Combine(modsDir, "GrannyLegacySealMod.Android.dll");

                if (!File.Exists(bundledDll))
                {
                    LoggerInstance.Warning($"[SealModAutoDeployer] Bundled mod DLL not found at: {bundledDll}");
                    return;
                }

                if (!Directory.Exists(modsDir))
                    Directory.CreateDirectory(modsDir);

                bool shouldCopy = !File.Exists(destDll);
                if (!shouldCopy)
                {
                    var srcInfo = new FileInfo(bundledDll);
                    var dstInfo = new FileInfo(destDll);
                    if (srcInfo.Length != dstInfo.Length || srcInfo.LastWriteTimeUtc > dstInfo.LastWriteTimeUtc)
                        shouldCopy = true;
                }

                if (shouldCopy)
                {
                    File.Copy(bundledDll, destDll, true);
                    LoggerInstance.Msg($"[SealModAutoDeployer] Deployed GrannyLegacySealMod.Android.dll -> {destDll}");
                }
                else
                {
                    LoggerInstance.Msg("[SealModAutoDeployer] GrannyLegacySealMod.Android.dll is already up-to-date in Mods/.");
                }
            }
            catch (Exception ex)
            {
                LoggerInstance.Error($"[SealModAutoDeployer] Failed to auto-deploy seal mod: {ex}");
            }
        }
    }
}
