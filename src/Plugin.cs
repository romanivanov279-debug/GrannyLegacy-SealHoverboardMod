using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;

namespace GrannyLegacySealMod
{
    public static class SealRigRegistry
    {
        private static readonly Dictionary<int, SealHoverboardRig> _byHostId = new Dictionary<int, SealHoverboardRig>();

        public static bool TryGet(GameObject host, out SealHoverboardRig rig)
        {
            rig = null;
            if (host == null) return false;
            int id = host.GetInstanceID();
            if (_byHostId.TryGetValue(id, out var existing))
            {
                if (existing != null)
                {
                    rig = existing;
                    return true;
                }
                _byHostId.Remove(id);
            }
            return false;
        }

        public static void Register(GameObject host, SealHoverboardRig rig)
        {
            if (host == null || rig == null) return;
            _byHostId[host.GetInstanceID()] = rig;
        }

        public static void Unregister(GameObject host)
        {
            if (host == null) return;
            _byHostId.Remove(host.GetInstanceID());
        }

        public static bool IsTransformUnderAnyLiveGranny(Transform t)
        {
            if (t == null) return false;
            if (Plugin.ActiveGrannyRig != null && Plugin.ActiveGrannyRig.transform != null)
            {
                if (t == Plugin.ActiveGrannyRig.transform || t.IsChildOf(Plugin.ActiveGrannyRig.transform))
                    return true;
            }
            return false;
        }
    }

    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class Plugin : BasePlugin
    {
        public const string PluginGuid = "com.antigravity.grannylegacy.sealmod";
        public const string PluginName = "Granny Legacy Seal Hoverboard Mod";
        public const string PluginVersion = "1.1.0";

        internal static new ManualLogSource Log;
        internal static string PluginDir;
        internal static SealHoverboardRig ActiveGrannyRig;

        public override void Load()
        {
            Log = base.Log;
            PluginDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? Paths.PluginPath;

            Log.LogInfo("=========================================================");
            Log.LogInfo($"  {PluginName} v{PluginVersion} LOADING!");
            Log.LogInfo($"  Plugin directory: {PluginDir}");
            Log.LogInfo("  Hotkeys: [F8] Demo Hoverboard Throw | [F9] Music Volume | [F11 / Alt+Enter] Fullscreen");
            Log.LogInfo("=========================================================");

            ClassInjector.RegisterTypeInIl2Cpp<SealHoverboardRig>();
            ClassInjector.RegisterTypeInIl2Cpp<SealSceneWatcher>();

            var watcherGo = new GameObject("GrannySealMod_SceneWatcher");
            UnityEngine.Object.DontDestroyOnLoad(watcherGo);
            watcherGo.hideFlags = HideFlags.HideAndDontSave;
            watcherGo.AddComponent<SealSceneWatcher>();

            var harmony = new Harmony(PluginGuid);
            harmony.PatchAll(typeof(GrannyPatches));
            Log.LogInfo("[SealMod] Harmony patches applied successfully!");
        }
    }

    public class SealSceneWatcher : MonoBehaviour
    {
        public SealSceneWatcher(IntPtr ptr) : base(ptr) { }

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        private float _scanTimer = 0.5f;
        private bool _f11WasDown;
        private bool _altEnterWasDown;
        private bool _userChoseWindowed;
        private float _enforceFullscreenTimer = 2.5f;

        private static void EnterNativeFullscreen()
        {
            int w = 0, h = 0;
            try
            {
                if (Display.main != null && Display.main.systemWidth > 0 && Display.main.systemHeight > 0)
                {
                    w = Display.main.systemWidth;
                    h = Display.main.systemHeight;
                }
            }
            catch { }
            if (w <= 0 || h <= 0)
            {
                var res = Screen.currentResolution;
                w = res.width > 0 ? res.width : 1920;
                h = res.height > 0 ? res.height : 1080;
            }
            Screen.SetResolution(w, h, FullScreenMode.FullScreenWindow);
            Screen.fullScreen = true;
            Plugin.Log.LogInfo($"[SealMod] Entered native fullscreen ({w}x{h})!");
        }

        public void Update()
        {
            // Enforce native fullscreen during startup unless launched with -screen-fullscreen 0 or user toggled windowed
            if (_enforceFullscreenTimer > 0f && !_userChoseWindowed)
            {
                _enforceFullscreenTimer -= Time.unscaledDeltaTime;
                try
                {
                    string cmd = Environment.CommandLine ?? "";
                    if (!cmd.Contains("-screen-fullscreen 0") && !Screen.fullScreen)
                    {
                        EnterNativeFullscreen();
                    }
                }
                catch { }
            }

            // F11 or Alt+Enter toggles Fullscreen <-> Windowed anytime!
            bool f11Now = (GetAsyncKeyState(0x7A) & 0x8000) != 0;
            bool altNow = (GetAsyncKeyState(0x12) & 0x8000) != 0;
            bool enterNow = (GetAsyncKeyState(0x0D) & 0x8000) != 0;
            bool altEnterNow = altNow && enterNow;

            bool toggleFullscreen = (f11Now && !_f11WasDown) || (altEnterNow && !_altEnterWasDown);
            _f11WasDown = f11Now;
            _altEnterWasDown = altEnterNow;

            if (toggleFullscreen)
            {
                try
                {
                    if (Screen.fullScreen)
                    {
                        _userChoseWindowed = true;
                        Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
                        Screen.fullScreen = false;
                        Plugin.Log.LogInfo("[SealMod] Switched to windowed mode (1280x720)");
                    }
                    else
                    {
                        _userChoseWindowed = false;
                        EnterNativeFullscreen();
                    }
                }
                catch { }
            }

            _scanTimer -= Time.unscaledDeltaTime;
            if (_scanTimer > 0f) return;
            _scanTimer = 1.0f;

            try
            {
                // 1. Live AI_Granny
                var grannies = UnityEngine.Object.FindObjectsOfType<AI_Granny>(true);
                if (grannies != null)
                {
                    for (int i = 0; i < grannies.Length; i++)
                    {
                        var g = grannies[i];
                        if (g != null) AttachToLiveGranny(g);
                    }
                }

                // 2. Main menu Granny (MainMenu.GrannyP)
                var menus = UnityEngine.Object.FindObjectsOfType<MainMenu>(false);
                if (menus != null)
                {
                    for (int i = 0; i < menus.Length; i++)
                    {
                        var m = menus[i];
                        if (m != null && m.GrannyP != null)
                            AttachDecorative(m.GrannyP, false);
                    }
                }

                // 3. Car ending / cutscene Granny
                var carEnds = UnityEngine.Object.FindObjectsOfType<GrannyCarEnding>(false);
                if (carEnds != null)
                {
                    for (int i = 0; i < carEnds.Length; i++)
                    {
                        var ce = carEnds[i];
                        if (ce != null)
                            AttachDecorative(ce.gameObject, false);
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"[SealSceneWatcher] Scan warning: {ex.Message}");
            }
        }

        internal static void AttachToLiveGranny(AI_Granny ai)
        {
            if (ai == null || ai.gameObject == null) return;
            if (SealRigRegistry.TryGet(ai.gameObject, out var existing))
            {
                Plugin.ActiveGrannyRig = existing;
                return;
            }
            var rig = ai.gameObject.AddComponent<SealHoverboardRig>();
            SealRigRegistry.Register(ai.gameObject, rig);
            rig.Initialize(ai, decorativeOnly: false, ragdollStyle: false);
            Plugin.ActiveGrannyRig = rig;
        }

        internal static void AttachDecorative(GameObject target, bool ragdollStyle)
        {
            if (target == null) return;
            if (SealRigRegistry.TryGet(target, out _)) return;
            var rig = target.AddComponent<SealHoverboardRig>();
            SealRigRegistry.Register(target, rig);
            rig.Initialize(null, decorativeOnly: true, ragdollStyle: ragdollStyle);
        }
    }

    internal static class GrannyPatches
    {
        [HarmonyPatch(typeof(AI_Granny), nameof(AI_Granny.Start))]
        [HarmonyPostfix]
        public static void AI_Granny_Start_Postfix(AI_Granny __instance)
        {
            try
            {
                SealSceneWatcher.AttachToLiveGranny(__instance);
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError($"[SealMod] AI_Granny.Start patch error: {ex}");
            }
        }

        [HarmonyPatch(typeof(AI_Granny), nameof(AI_Granny.ChaseAction))]
        [HarmonyPostfix]
        public static void AI_Granny_ChaseAction_Postfix(AI_Granny __instance)
        {
            try
            {
                if (__instance != null && SealRigRegistry.TryGet(__instance.gameObject, out var rig))
                    rig.TriggerChaseSpotted();
            }
            catch { }
        }

        [HarmonyPatch(typeof(EnemyController), nameof(EnemyController.SpawnGranny))]
        [HarmonyPostfix]
        public static void EnemyController_SpawnGranny_Postfix(EnemyController __instance)
        {
            try
            {
                if (__instance != null && __instance.Granny != null && SealRigRegistry.TryGet(__instance.Granny, out var rig))
                    rig.OnGrannyRespawned();
            }
            catch { }
        }

        [HarmonyPatch(typeof(BGManager), nameof(BGManager.Update))]
        [HarmonyPostfix]
        public static void BGManager_Update_Postfix(BGManager __instance)
        {
            try
            {
                if (__instance == null || __instance.ChaseNormal == null) return;
                if (Plugin.ActiveGrannyRig != null && Plugin.ActiveGrannyRig.IsChasingActive)
                {
                    __instance.ChaseNormal.volume = 0f;
                }
            }
            catch { }
        }

        [HarmonyPatch(typeof(EnemyFootstep), nameof(EnemyFootstep.SoundEffectStep))]
        [HarmonyPrefix]
        public static bool EnemyFootstep_SoundEffectStep_Prefix(EnemyFootstep __instance)
        {
            try
            {
                if (__instance != null && SealRigRegistry.IsTransformUnderAnyLiveGranny(__instance.transform))
                    return false;
            }
            catch { }
            return true;
        }

        [HarmonyPatch(typeof(MainMenu), nameof(MainMenu.Start))]
        [HarmonyPostfix]
        public static void MainMenu_Start_Postfix(MainMenu __instance)
        {
            try
            {
                if (__instance != null && __instance.GrannyP != null)
                    SealSceneWatcher.AttachDecorative(__instance.GrannyP, ragdollStyle: false);
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError($"[SealMod] MainMenu.Start patch error: {ex}");
            }
        }

        [HarmonyPatch(typeof(R_Granny), nameof(R_Granny.Start))]
        [HarmonyPostfix]
        public static void R_Granny_Start_Postfix(R_Granny __instance)
        {
            try
            {
                if (__instance != null)
                    SealSceneWatcher.AttachDecorative(__instance.gameObject, ragdollStyle: true);
            }
            catch { }
        }

        [HarmonyPatch(typeof(Freeze_Granny), nameof(Freeze_Granny.Start))]
        [HarmonyPostfix]
        public static void Freeze_Granny_Start_Postfix(Freeze_Granny __instance)
        {
            try
            {
                if (__instance != null)
                    SealSceneWatcher.AttachDecorative(__instance.gameObject, ragdollStyle: true);
            }
            catch { }
        }
    }
}
