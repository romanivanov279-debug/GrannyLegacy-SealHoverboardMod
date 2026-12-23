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
        public const string PluginVersion = "1.3.0";

        internal static new ManualLogSource Log;
        internal static string PluginDir;
        internal static SealHoverboardRig ActiveGrannyRig;
        internal static SealHoverboardRig MenuGrannyRig;
        internal static bool IsTeddySummoningGranny;

        public override void Load()
        {
            Log = base.Log;
            PluginDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? Paths.PluginPath;

            Log.LogInfo("=========================================================");
            Log.LogInfo($"  {PluginName} v{PluginVersion} LOADING!");
            Log.LogInfo($"  Plugin directory: {PluginDir}");
            Log.LogInfo("  Hotkeys: [F6] Plush Baby Seal Preview | [F7] Knockout Slap | [F8] Hoverboard Throw | [F9] Music Vol | [F11 / Alt+Enter] Fullscreen");
            Log.LogInfo("=========================================================");

            ClassInjector.RegisterTypeInIl2Cpp<SealHoverboardRig>();
            ClassInjector.RegisterTypeInIl2Cpp<PlushSealBehaviour>();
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
        private float _worldTeddyScanTimer = 1.0f;
        private bool _f6WasDown;
        private bool _f7WasDown;
        private bool _f11WasDown;
        private int _menuPlushPreviewStage; // 0 = hidden, 1 = cute normal, 2 = spooky-red summon mode!
        private GameObject _menuPlushObj;
        private PlushSealBehaviour _menuPlushBehav;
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

            // F6 toggles a close-up Plush Baby Seal preview right in Main Menu (Normal -> Spooky Red Summon -> Hide)!
            bool f6Now = (GetAsyncKeyState(0x75) & 0x8000) != 0;
            if (f6Now && !_f6WasDown)
            {
                try { ToggleMenuPlushPreview(); }
                catch (Exception ex) { Plugin.Log.LogWarning($"[PlushSeal] Preview toggle warning: {ex.Message}"); }
            }
            _f6WasDown = f6Now;

            // F7 previews the epic 4-phase Flipper Knockout Slap animation in Main Menu or In-Game!
            bool f7Now = (GetAsyncKeyState(0x76) & 0x8000) != 0;
            if (f7Now && !_f7WasDown)
            {
                try
                {
                    var targetRig = (Plugin.ActiveGrannyRig != null && Plugin.ActiveGrannyRig.gameObject != null && Plugin.ActiveGrannyRig.gameObject.activeInHierarchy)
                        ? Plugin.ActiveGrannyRig
                        : Plugin.MenuGrannyRig;
                    if (targetRig != null)
                    {
                        targetRig.TriggerKnockoutAttack(underBed: false, isDemo: true);
                        Plugin.Log.LogInfo("[SealMod] F7 pressed -> Flipper Knockout Slap Demo triggered!");
                    }
                }
                catch { }
            }
            _f7WasDown = f7Now;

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

                // 4. Replace EVERY Teddy Bear (TeddyHunt.TeddyH, PlayerStatus.TeddyHand, PickRay.H_TD, CribTrigger.TeddyObj, Inventory) with Plush Baby Seal!
                ScanAndReplaceTeddies(_menuPlushPreviewStage == 2);
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"[SealSceneWatcher] Scan warning: {ex.Message}");
            }

            _worldTeddyScanTimer -= 1.0f;
            if (_worldTeddyScanTimer <= 0f)
            {
                _worldTeddyScanTimer = 2.5f;
                try { ScanWorldTeddyPickups(); }
                catch { }
            }
        }

        private void ToggleMenuPlushPreview()
        {
            if (Plugin.MenuGrannyRig == null || Plugin.MenuGrannyRig.gameObject == null) return;
            _menuPlushPreviewStage = (_menuPlushPreviewStage + 1) % 3;
            if (_menuPlushPreviewStage == 0)
            {
                if (_menuPlushObj != null) _menuPlushObj.SetActive(false);
                Plugin.IsTeddySummoningGranny = false;
                Plugin.Log.LogInfo("[PlushSeal] F6 -> Menu Plush Baby Seal preview hidden");
                return;
            }
            if (_menuPlushObj == null)
            {
                _menuPlushObj = new GameObject("SealMod_MenuPlushPreviewHost");
                _menuPlushObj.transform.SetParent(Plugin.MenuGrannyRig.transform, false);
                // Place adorably on top of the floor right next to Mama Seal's hoverboard in Main Menu!
                _menuPlushObj.transform.localPosition = new Vector3(1.55f, -0.14f, 1.35f);
                _menuPlushObj.transform.localRotation = Quaternion.Euler(0f, -24f, 0f);
                _menuPlushObj.transform.localScale = Vector3.one * 2.35f;
                _menuPlushBehav = _menuPlushObj.AddComponent<PlushSealBehaviour>();
                PlushSealRegistry.Register(_menuPlushObj, _menuPlushBehav);
                _menuPlushBehav.Initialize(isHeldInHand: false, isCrib: false, isMenuPreview: true);
            }
            _menuPlushObj.SetActive(true);
            bool redMode = (_menuPlushPreviewStage == 2);
            Plugin.IsTeddySummoningGranny = redMode;
            if (_menuPlushBehav != null)
            {
                _menuPlushBehav.SetForceRedEyesDemo(redMode);
                _menuPlushBehav.PlaySqueak();
            }
            Plugin.Log.LogInfo($"[PlushSeal] F6 -> Menu Plush Baby Seal preview active (redSummonEyes={redMode})");
        }

        internal static void AttachPlushSeal(GameObject teddyObj, bool isHeldInHand, bool isCrib, CribTrigger crib = null)
        {
            if (teddyObj == null) return;
            if (teddyObj.name != null && teddyObj.name.StartsWith("SealMod_")) return;
            if (PlushSealRegistry.TryGet(teddyObj, out _)) return;
            if (PlushSealRegistry.IsInsideAnyRegisteredPlush(teddyObj.transform)) return;

            var plush = teddyObj.AddComponent<PlushSealBehaviour>();
            PlushSealRegistry.Register(teddyObj, plush);
            plush.Initialize(isHeldInHand: isHeldInHand, isCrib: isCrib, isMenuPreview: false, cribTrigger: crib);
        }

        private static void ScanAndReplaceTeddies(bool menuPreviewRed = false)
        {
            bool anySummoning = menuPreviewRed;

            var hunts = UnityEngine.Object.FindObjectsOfType<TeddyHunt>(true);
            if (hunts != null)
            {
                for (int i = 0; i < hunts.Length; i++)
                {
                    var th = hunts[i];
                    if (th == null) continue;
                    if (th.TeddyH != null)
                    {
                        AttachPlushSeal(th.TeddyH, isHeldInHand: true, isCrib: false);
                        if (th.TeddyH.activeInHierarchy) anySummoning = true;
                    }
                    if (th.AlwaysAngry1 || th.AlreadyHunted) anySummoning = true;
                }
            }

            var players = UnityEngine.Object.FindObjectsOfType<PlayerStatus>(true);
            if (players != null)
            {
                for (int i = 0; i < players.Length; i++)
                {
                    var ps = players[i];
                    if (ps == null) continue;
                    if (ps.TeddyHand != null)
                    {
                        AttachPlushSeal(ps.TeddyHand, isHeldInHand: true, isCrib: false);
                        if (ps.TeddyHand.activeInHierarchy) anySummoning = true;
                    }
                    if (ps.HasTeddy) anySummoning = true;
                }
            }

            var picks = UnityEngine.Object.FindObjectsOfType<PickRay>(true);
            if (picks != null)
            {
                for (int i = 0; i < picks.Length; i++)
                {
                    var pr = picks[i];
                    // Note: H_TE is Teddy in hand (H_TD is Tranquilizer Dart!) — verify name contains "teddy" just to be 100% safe!
                    if (pr != null && pr.H_TE != null && (pr.H_TE.name ?? "").IndexOf("teddy", StringComparison.OrdinalIgnoreCase) >= 0)
                        AttachPlushSeal(pr.H_TE, isHeldInHand: true, isCrib: false);
                }
            }

            var cribs = UnityEngine.Object.FindObjectsOfType<CribTrigger>(true);
            if (cribs != null)
            {
                for (int i = 0; i < cribs.Length; i++)
                {
                    var ct = cribs[i];
                    if (ct != null && ct.TeddyObj != null)
                        AttachPlushSeal(ct.TeddyObj, isHeldInHand: false, isCrib: true, crib: ct);
                }
            }

            var invs = UnityEngine.Object.FindObjectsOfType<Inventory>(true);
            if (invs != null)
            {
                for (int i = 0; i < invs.Length; i++)
                {
                    var inv = invs[i];
                    if (inv == null || inv.ItemDefs == null) continue;
                    for (int k = 0; k < inv.ItemDefs.Count; k++)
                    {
                        var def = inv.ItemDefs[k];
                        if (def == null || def.handObject == null) continue;
                        string n1 = def.itemName ?? "";
                        string n2 = def.textHighlighted ?? "";
                        if (n1.IndexOf("teddy", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            n2.IndexOf("teddy", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            AttachPlushSeal(def.handObject, isHeldInHand: true, isCrib: false);
                        }
                    }
                }
            }

            Plugin.IsTeddySummoningGranny = anySummoning;
        }

        private static bool IsExcludedTeddyName(string name)
        {
            if (string.IsNullOrEmpty(name)) return true;
            string l = name.ToLowerInvariant();
            return l.StartsWith("sealmod_") || l.Contains("room") || l.Contains("door") || l.Contains("button") ||
                   l.Contains("trigger") || l.Contains("spawn") || l.Contains("point") || l.Contains("pos") ||
                   l.Contains("sound") || l.Contains("audio") || l.Contains("text") || l.Contains("canvas") ||
                   l.Contains("panel") || l.Contains("ui") || l.Contains("hunt") || l.Contains("pipe") ||
                   l.Contains("crib") || l.Contains("wall") || l.Contains("floor");
        }

        private static GameObject ResolveTeddyItemRoot(Transform t)
        {
            Transform best = t;
            Transform cur = t.parent;
            while (cur != null)
            {
                string cn = cur.name ?? "";
                if (cn.IndexOf("teddy", StringComparison.OrdinalIgnoreCase) >= 0 && !IsExcludedTeddyName(cn))
                {
                    best = cur;
                    cur = cur.parent;
                }
                else if (cur.GetComponent<Rigidbody>() != null && best.GetComponent<Rigidbody>() == null &&
                         cn.IndexOf("teddy", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    best = cur;
                    break;
                }
                else
                {
                    break;
                }
            }
            return best.gameObject;
        }

        private static void ScanWorldTeddyPickups()
        {
            var mrs = UnityEngine.Object.FindObjectsOfType<MeshRenderer>(true);
            if (mrs != null)
            {
                for (int i = 0; i < mrs.Length; i++)
                {
                    var mr = mrs[i];
                    if (mr == null) continue;
                    string n = mr.gameObject.name ?? "";
                    if (n.IndexOf("teddy", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    if (IsExcludedTeddyName(n)) continue;
                    if (PlushSealRegistry.IsInsideAnyRegisteredPlush(mr.transform)) continue;

                    var rootGo = ResolveTeddyItemRoot(mr.transform);
                    if (PlushSealRegistry.IsInsideAnyRegisteredPlush(rootGo.transform)) continue;
                    AttachPlushSeal(rootGo, isHeldInHand: false, isCrib: false);
                }
            }

            var smrs = UnityEngine.Object.FindObjectsOfType<SkinnedMeshRenderer>(true);
            if (smrs != null)
            {
                for (int i = 0; i < smrs.Length; i++)
                {
                    var smr = smrs[i];
                    if (smr == null) continue;
                    string n = smr.gameObject.name ?? "";
                    if (n.IndexOf("teddy", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    if (IsExcludedTeddyName(n)) continue;
                    if (PlushSealRegistry.IsInsideAnyRegisteredPlush(smr.transform)) continue;

                    var rootGo = ResolveTeddyItemRoot(smr.transform);
                    if (PlushSealRegistry.IsInsideAnyRegisteredPlush(rootGo.transform)) continue;
                    AttachPlushSeal(rootGo, isHeldInHand: false, isCrib: false);
                }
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
            if (SealRigRegistry.TryGet(target, out var existing))
            {
                if (!ragdollStyle) Plugin.MenuGrannyRig = existing;
                return;
            }
            var rig = target.AddComponent<SealHoverboardRig>();
            SealRigRegistry.Register(target, rig);
            rig.Initialize(null, decorativeOnly: true, ragdollStyle: ragdollStyle);
            if (!ragdollStyle) Plugin.MenuGrannyRig = rig;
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

        [HarmonyPatch(typeof(AI_Granny), nameof(AI_Granny.SmackTimer))]
        [HarmonyPrefix]
        public static void AI_Granny_SmackTimer_Prefix(AI_Granny __instance)
        {
            try
            {
                if (__instance != null && SealRigRegistry.TryGet(__instance.gameObject, out var rig))
                    rig.TriggerKnockoutAttack(underBed: false, isDemo: false);
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError($"[SealMod] AI_Granny.SmackTimer patch error: {ex}");
            }
        }

        [HarmonyPatch(typeof(PlayerStatus), nameof(PlayerStatus.GrannyCaughtYou))]
        [HarmonyPrefix]
        public static void PlayerStatus_GrannyCaughtYou_Prefix()
        {
            try
            {
                if (Plugin.ActiveGrannyRig != null)
                    Plugin.ActiveGrannyRig.TriggerKnockoutAttack(underBed: false, isDemo: false);
            }
            catch { }
        }

        [HarmonyPatch(typeof(PlayerStatus), nameof(PlayerStatus.GrannyCaughtYouBed))]
        [HarmonyPrefix]
        public static void PlayerStatus_GrannyCaughtYouBed_Prefix()
        {
            try
            {
                if (Plugin.ActiveGrannyRig != null)
                    Plugin.ActiveGrannyRig.TriggerKnockoutAttack(underBed: true, isDemo: false);
            }
            catch { }
        }

        [HarmonyPatch(typeof(PlayerStatus), nameof(PlayerStatus.KnockDeath))]
        [HarmonyPrefix]
        public static void PlayerStatus_KnockDeath_Prefix()
        {
            try
            {
                if (Plugin.ActiveGrannyRig != null)
                    Plugin.ActiveGrannyRig.OnKnockoutImpactConfirmed();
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

        [HarmonyPatch(typeof(TeddyHunt), nameof(TeddyHunt.Start))]
        [HarmonyPostfix]
        public static void TeddyHunt_Start_Postfix(TeddyHunt __instance)
        {
            try
            {
                if (__instance != null && __instance.TeddyH != null)
                    SealSceneWatcher.AttachPlushSeal(__instance.TeddyH, isHeldInHand: true, isCrib: false);
            }
            catch { }
        }

        [HarmonyPatch(typeof(CribTrigger), nameof(CribTrigger.Start))]
        [HarmonyPostfix]
        public static void CribTrigger_Start_Postfix(CribTrigger __instance)
        {
            try
            {
                if (__instance != null && __instance.TeddyObj != null)
                    SealSceneWatcher.AttachPlushSeal(__instance.TeddyObj, isHeldInHand: false, isCrib: true, crib: __instance);
            }
            catch { }
        }
    }
}
