using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace GrannyLegacySealMod
{
    public class SealVisualParts
    {
        public GameObject SealRoot;           // Parented to Granny root (moves with Granny)
        public Transform BodyPivot;           // Lower body / hips (tilts for riding vs lying flat on belly)
        public Transform TorsoTransform;      // Main sculpted body root (squashes & stretches)
        public Transform UpperBodyPivot;      // Articulated upper chest / spine (breathes, twists into turns, bends!)
        public Transform BellyJigglePivot;    // Soft chubby belly bulge with spring-damper jiggle physics!
        public Transform NeckPivot;           // Flexible neck for curious head tilts & music head-bobs
        public Transform HeadPivot;           // Tracks player, nods, sniffs
        public Transform NosePivot;           // Twitches when sniffing!
        public Transform WhiskersLeftPivot;   // Twitches & flutters in wind!
        public Transform WhiskersRightPivot;
        public Transform MuzzleLeft;          // Squishes slightly when sniffing/barking
        public Transform MuzzleRight;
        public Transform EyeLeftPivot;        // Eye saccades / looking around!
        public Transform EyeRightPivot;
        public Transform EyelidLeftPivot;     // Realistic blinking & angry squinting!
        public Transform EyelidRightPivot;
        public Transform JawPivot;            // Opens when barking / jumpscaring / panting
        public Transform TonguePivot;         // Sticks out & wags happily during crazy chase!
        public Transform BrowLeft;            // Expressive eyebrows
        public Transform BrowRight;
        public Transform LeftFlipperPivot;    // Front left shoulder
        public Transform LeftFlipperTip;      // Articulated outer flipper bend!
        public Transform RightFlipperPivot;   // Front right shoulder
        public Transform RightFlipperTip;
        public Transform LeftHindPivot;       // Rear left flipper (stands on hoverboard!)
        public Transform RightHindPivot;      // Rear right flipper (stands on hoverboard!)
        public Transform TailPivot;

        // Hoverboard is an independent world-space GameObject so it can be THROWN ahead of stairs!
        public GameObject HoverboardRoot;
        public Transform HoverboardVisual;
        public Transform DeckLeftPivot;       // Tilts slightly independently on turns like real dual-gyro hoverboard!
        public Transform DeckRightPivot;
        public Transform WheelLeft;
        public Transform WheelRight;
        public Light HoverLight;
        public Material HeadlightMat;
        public Material UnderGlowMat;
        public Material BatteryLedMat;
        public Material EyeMat;
        public Material IrisRimMat;

        // Cinematic 3D Comic Impact Burst for the Flipper Knockout Attack!
        public Transform ImpactBurstRoot;
        public Transform ImpactCore;
        public Transform ImpactRing;
        public Transform ImpactStarsPivot;
        public Light ImpactFlashLight;

        public List<Renderer> AllSealRenderers = new List<Renderer>();
        public List<Renderer> AllBoardRenderers = new List<Renderer>();
    }

    public class PlushSealParts
    {
        public GameObject Root;
        public Transform BodyPivot;
        public Transform HeadPivot;
        public Transform LeftFlipperPivot;
        public Transform RightFlipperPivot;
        public Transform TailPivot;
        public Material EyeMat;
        public Material PlushBodyMat;
        public List<Renderer> AllRenderers = new List<Renderer>();
    }

    public static class SealModelBuilder
    {
        private static Texture2D _sealFurTex;
        private static Texture2D _sealFurNormTex;
        private static Texture2D _bellyCreamTex;
        private static Texture2D _plushSealTex;
        private static Texture2D _tireTex;
        private static Texture2D _gripTex;
        private static bool _loggedShaderName;
        private static Mesh _torsoMesh;
        private static Mesh _bellyPatchMesh;
        private static Mesh _headMesh;
        private static Mesh _eyelidMesh;
        private static Mesh _frontFlipperMeshL;
        private static Mesh _frontFlipperMeshR;
        private static Mesh _hindFlipperMeshL;
        private static Mesh _hindFlipperMeshR;
        private static Mesh _muzzleMesh;
        private static Mesh _noseMesh;
        private static Mesh _sphereHiMesh;
        private static Mesh _cylinderMesh;
        private static Mesh _deckHalfMesh;
        private static Mesh _impactStarMesh;
        private static Mesh _impactRingMesh;
        private static Shader _cachedLitShader;
        private static Shader _cachedUnlitShader;
        // Cached shared Plush Baby Seal materials so spawning a dropped Plush Seal takes <0.2ms with ZERO lag!
        private static Material _sharedPlushBodyMat;
        private static Material _sharedPlushMuzzleMat;
        private static Material _sharedPlushFlipperMat;
        private static Material _sharedPlushGlintMat;
        private static Material _sharedPlushNoseMat;
        private static Material _sharedPlushStitchMat;
        private static Material _sharedPlushBlushMat;
        private static Material _sharedPlushRibbonMat;
        private static Material _sharedPlushWhiskerMat;

        public static Mesh GetSharedSphereMesh()
        {
            EnsureSharedAssets();
            return _sphereHiMesh;
        }

        public static Mesh GetSharedStarMesh()
        {
            EnsureSharedAssets();
            return _impactStarMesh;
        }

        // Hilarious shiny 3D Silver Herring Fish ("Селёдка") sitting as bait on Granny's Bear Traps!
        public static GameObject BuildFishBaitProp(GameObject trapHost)
        {
            EnsureSharedAssets();
            Shader lit = FindLitShader(trapHost);
            Shader unlit = FindUnlitShader(lit);

            var root = new GameObject("SealMod_FishBait");
            root.transform.SetParent(trapHost.transform, false);

            // Compensate trap scale so fish looks natural (~0.45m long herring resting right on the trap plate!)
            Vector3 ls = trapHost.transform.lossyScale;
            Vector3 inv = new Vector3(
                Mathf.Abs(ls.x) > 0.01f ? 1f / Mathf.Abs(ls.x) : 1f,
                Mathf.Abs(ls.y) > 0.01f ? 1f / Mathf.Abs(ls.y) : 1f,
                Mathf.Abs(ls.z) > 0.01f ? 1f / Mathf.Abs(ls.z) : 1f
            );
            root.transform.localPosition = new Vector3(0f, 0.14f * inv.y, 0f);
            root.transform.localRotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 8f);
            root.transform.localScale = inv * 0.65f;

            Material bodyMat = MakeLitMat(lit, new Color(0.72f, 0.84f, 0.94f), null, 0.82f, 0.55f);
            ApplyFurBumpAndAmbient(bodyMat, null, 0f, 0.24f);
            Material finMat = MakeLitMat(lit, new Color(0.42f, 0.56f, 0.72f), null, 0.55f, 0.25f);
            ApplyFurBumpAndAmbient(finMat, null, 0f, 0.18f);
            Material eyeWhiteMat = MakeGlowMat(unlit, lit, Color.white);
            Material pupilMat = MakeLitMat(lit, Color.black, null, 0.95f, 0.05f);

            var dummyList = new List<Renderer>();
            // Streamlined fish body
            var body = AddMeshPart("FishBody", root.transform, _sphereHiMesh, bodyMat, dummyList);
            body.transform.localScale = new Vector3(0.18f, 0.30f, 0.78f);

            // Forked tail fin
            var tailTop = AddMeshPart("FishTailTop", root.transform, _sphereHiMesh, finMat, dummyList);
            tailTop.transform.localPosition = new Vector3(0f, 0.07f, -0.44f);
            tailTop.transform.localRotation = Quaternion.Euler(28f, 0f, 0f);
            tailTop.transform.localScale = new Vector3(0.05f, 0.24f, 0.26f);

            var tailBot = AddMeshPart("FishTailBot", root.transform, _sphereHiMesh, finMat, dummyList);
            tailBot.transform.localPosition = new Vector3(0f, -0.07f, -0.44f);
            tailBot.transform.localRotation = Quaternion.Euler(-28f, 0f, 0f);
            tailBot.transform.localScale = new Vector3(0.05f, 0.24f, 0.26f);

            // Dorsal fin
            var dorsal = AddMeshPart("FishDorsal", root.transform, _sphereHiMesh, finMat, dummyList);
            dorsal.transform.localPosition = new Vector3(0f, 0.16f, -0.04f);
            dorsal.transform.localRotation = Quaternion.Euler(-22f, 0f, 0f);
            dorsal.transform.localScale = new Vector3(0.04f, 0.16f, 0.28f);

            // Cute googly fish eyes on both sides!
            for (int side = -1; side <= 1; side += 2)
            {
                var ew = AddMeshPart($"FishEyeW_{side}", root.transform, _sphereHiMesh, eyeWhiteMat, dummyList);
                ew.transform.localPosition = new Vector3(side * 0.078f, 0.045f, 0.24f);
                ew.transform.localScale = new Vector3(0.045f, 0.062f, 0.062f);

                var ep = AddMeshPart($"FishPupil_{side}", ew.transform, _sphereHiMesh, pupilMat, dummyList);
                ep.transform.localPosition = new Vector3(side * 0.35f, 0f, 0.15f);
                ep.transform.localScale = new Vector3(0.55f, 0.55f, 0.55f);
            }

            return root;
        }

        public static Shader FindLitShader(GameObject referenceHost)
        {
            if (_cachedLitShader != null) return _cachedLitShader;

            // Prefer real PBR / Bumped Diffuse shaders (NEVER Self-Illumin, which makes the seal flat-glowing!)
            string[] preferred =
            {
                "Standard",
                "Legacy Shaders/Bumped Diffuse",
                "Legacy Shaders/Diffuse",
                "Mobile/Bumped Diffuse",
                "Mobile/Diffuse",
                "Universal Render Pipeline/Lit"
            };
            foreach (var c in preferred)
            {
                var s = Shader.Find(c);
                if (s != null) { _cachedLitShader = s; return s; }
            }

            if (referenceHost != null)
            {
                var rends = referenceHost.GetComponentsInChildren<Renderer>(true);
                if (rends != null)
                {
                    for (int i = 0; i < rends.Length; i++)
                    {
                        var r = rends[i];
                        if (r != null && r.sharedMaterial != null && r.sharedMaterial.shader != null)
                        {
                            string sName = r.sharedMaterial.shader.name ?? "";
                            if (!sName.Contains("Self-Illumin") && !sName.Contains("Unlit") &&
                                (sName.Contains("Standard") || sName.Contains("Diffuse") || sName.Contains("Lit")))
                            {
                                _cachedLitShader = r.sharedMaterial.shader;
                                return _cachedLitShader;
                            }
                        }
                    }
                }
            }

            _cachedLitShader = Shader.Find("Sprites/Default");
            return _cachedLitShader;
        }

        public static Shader FindUnlitShader(Shader fallbackLit)
        {
            if (_cachedUnlitShader != null) return _cachedUnlitShader;
            string[] candidates = { "Unlit/Color", "Sprites/Default", "Legacy Shaders/Self-Illumin/Diffuse", "Standard" };
            foreach (var c in candidates)
            {
                var s = Shader.Find(c);
                if (s != null) { _cachedUnlitShader = s; return s; }
            }
            _cachedUnlitShader = fallbackLit;
            return _cachedUnlitShader;
        }

        private static Material MakeLitMat(Shader litShader, Color col, Texture2D tex = null, float gloss = 0.40f, float metallic = 0.02f)
        {
            var m = new Material(litShader);
            m.color = col;
            if (tex != null) m.mainTexture = tex;
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", gloss);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", gloss);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            return m;
        }

        private static Material MakeGlowMat(Shader unlitShader, Shader litShader, Color col)
        {
            var m = new Material(litShader != null ? litShader : unlitShader);
            m.color = col;
            if (m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", col * 2.5f);
            }
            return m;
        }

        private static void EnsureSharedAssets()
        {
            if (_sealFurTex == null) _sealFurTex = BuildSealFurTexture();
            if (_sealFurNormTex == null) _sealFurNormTex = BuildSealFurNormalMap();
            if (_bellyCreamTex == null) _bellyCreamTex = BuildBellyCreamTexture();
            if (_plushSealTex == null) _plushSealTex = BuildPlushSealTexture();
            if (_tireTex == null) _tireTex = BuildTireTexture();
            if (_gripTex == null) _gripTex = BuildGripPadTexture();

            if (_torsoMesh == null) _torsoMesh = BuildSealTorsoMesh();
            if (_bellyPatchMesh == null) _bellyPatchMesh = BuildEllipsoidMesh(24, 18, 0.235f, 0.265f, 0.115f);
            if (_headMesh == null) _headMesh = BuildSealHeadMesh();
            if (_eyelidMesh == null) _eyelidMesh = BuildUpperEyelidMesh();
            if (_frontFlipperMeshL == null) _frontFlipperMeshL = BuildFlipperMesh(false, false);
            if (_frontFlipperMeshR == null) _frontFlipperMeshR = BuildFlipperMesh(true, false);
            if (_hindFlipperMeshL == null) _hindFlipperMeshL = BuildFlipperMesh(false, true);
            if (_hindFlipperMeshR == null) _hindFlipperMeshR = BuildFlipperMesh(true, true);
            if (_muzzleMesh == null) _muzzleMesh = BuildEllipsoidMesh(16, 16, 0.095f, 0.068f, 0.076f);
            if (_noseMesh == null) _noseMesh = BuildNoseMesh();
            if (_sphereHiMesh == null) _sphereHiMesh = BuildEllipsoidMesh(18, 14, 0.5f, 0.5f, 0.5f);
            if (_cylinderMesh == null) _cylinderMesh = BuildCylinderMesh(24, 0.5f, 1.0f);
            if (_deckHalfMesh == null) _deckHalfMesh = BuildHoverboardDeckMesh();
            if (_impactStarMesh == null) _impactStarMesh = BuildComicStarMesh(5, 0.50f, 0.21f, 0.14f);
            if (_impactRingMesh == null) _impactRingMesh = BuildShockwaveRingMesh(28, 0.45f, 0.065f);
        }

        private static void ApplyFurBumpAndAmbient(Material m, Texture2D mainTex, float bumpScale, float ambientFill)
        {
            if (m == null) return;
            if (_sealFurNormTex != null && m.HasProperty("_BumpMap"))
            {
                m.EnableKeyword("_NORMALMAP");
                m.SetTexture("_BumpMap", _sealFurNormTex);
                if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", bumpScale);
            }
            if (ambientFill > 0f && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                if (mainTex != null && m.HasProperty("_EmissionMap"))
                    m.SetTexture("_EmissionMap", mainTex);
                // Soft textured ambient fill keeps 70% real 3D PBR shading while ensuring clear visibility in Granny's dark house!
                m.SetColor("_EmissionColor", new Color(ambientFill, ambientFill * 0.97f, ambientFill * 0.93f));
            }
        }

        public static SealVisualParts BuildSealAndHoverboard(GameObject grannyHost, string tagSuffix)
        {
            EnsureSharedAssets();

            Shader lit = FindLitShader(grannyHost);
            Shader unlit = FindUnlitShader(lit);
            if (!_loggedShaderName)
            {
                _loggedShaderName = true;
                Plugin.Log.LogInfo($"[SealModelBuilder] Using lit shader: '{(lit != null ? lit.name : "null")}'");
            }

            var parts = new SealVisualParts();

            // Natural velvety matte harbor-seal fur with real Standard PBR 3D shading + 32% textured ambient visibility!
            Material furMat = MakeLitMat(lit, Color.white, _sealFurTex, 0.14f, 0.0f);
            ApplyFurBumpAndAmbient(furMat, _sealFurTex, 0.28f, 0.34f);

            Material bellySoftMat = MakeLitMat(lit, new Color(0.98f, 0.95f, 0.90f), _bellyCreamTex, 0.12f, 0.0f);
            ApplyFurBumpAndAmbient(bellySoftMat, _bellyCreamTex, 0.22f, 0.34f);

            Material eyelidMat = MakeLitMat(lit, new Color(0.82f, 0.78f, 0.73f), _bellyCreamTex, 0.14f, 0.0f);
            ApplyFurBumpAndAmbient(eyelidMat, _bellyCreamTex, 0.20f, 0.32f);

            Material muzzleMat = MakeLitMat(lit, new Color(0.96f, 0.92f, 0.86f), _bellyCreamTex, 0.14f, 0.0f);
            ApplyFurBumpAndAmbient(muzzleMat, _bellyCreamTex, 0.18f, 0.34f);

            Material follicleMat = MakeLitMat(lit, new Color(0.16f, 0.14f, 0.13f), null, 0.15f, 0.0f);
            Material blushMat = MakeLitMat(lit, new Color(0.86f, 0.52f, 0.50f), null, 0.12f, 0.0f);
            ApplyFurBumpAndAmbient(blushMat, null, 0f, 0.22f);

            // Flippers use matte charcoal-taupe spotted fur so they blend seamlessly and stay clearly legible!
            Material flipperMat = MakeLitMat(lit, new Color(0.56f, 0.53f, 0.50f), _sealFurTex, 0.18f, 0.0f);
            ApplyFurBumpAndAmbient(flipperMat, _sealFurTex, 0.24f, 0.22f);

            Material darkClawMat = MakeLitMat(lit, new Color(0.08f, 0.07f, 0.07f), null, 0.65f, 0.05f);
            // Wet glossy contrast on eyes and heart-shaped nose makes the face come alive!
            Material eyeMat = MakeLitMat(lit, new Color(0.015f, 0.015f, 0.020f), null, 0.98f, 0.08f);
            Material irisRimMat = MakeLitMat(lit, new Color(0.28f, 0.18f, 0.10f), null, 0.85f, 0.04f);
            ApplyFurBumpAndAmbient(irisRimMat, null, 0f, 0.10f);
            Material glintMat = MakeGlowMat(unlit, lit, Color.white);
            Material noseMat = MakeLitMat(lit, new Color(0.045f, 0.040f, 0.045f), null, 0.95f, 0.06f);
            Material nostrilMat = MakeLitMat(lit, new Color(0.01f, 0.01f, 0.01f), null, 0.15f, 0f);
            Material mouthInsideMat = MakeLitMat(lit, new Color(0.32f, 0.07f, 0.09f), null, 0.40f, 0f);
            Material tongueMat = MakeLitMat(lit, new Color(0.95f, 0.42f, 0.50f), null, 0.70f, 0f);
            ApplyFurBumpAndAmbient(tongueMat, null, 0f, 0.28f);
            Material whiskerMat = MakeLitMat(lit, new Color(0.96f, 0.94f, 0.88f), null, 0.25f, 0f);
            ApplyFurBumpAndAmbient(whiskerMat, null, 0f, 0.42f);
            Material browMat = MakeLitMat(lit, new Color(0.20f, 0.18f, 0.17f), null, 0.14f, 0f);
            ApplyFurBumpAndAmbient(browMat, null, 0f, 0.10f);

            // Sleek obsidian-carbon hoverboard with metallic crimson sport fenders & crisp neon LEDs!
            Material deckMat = MakeLitMat(lit, new Color(0.14f, 0.15f, 0.18f), null, 0.62f, 0.30f);
            ApplyFurBumpAndAmbient(deckMat, null, 0f, 0.05f);
            Material fenderMat = MakeLitMat(lit, new Color(0.72f, 0.09f, 0.12f), null, 0.55f, 0.20f);
            ApplyFurBumpAndAmbient(fenderMat, null, 0f, 0.18f);
            Material trimMat = MakeLitMat(lit, new Color(0.16f, 0.17f, 0.20f), null, 0.65f, 0.45f);
            Material gripMat = MakeLitMat(lit, new Color(0.12f, 0.12f, 0.13f), _gripTex, 0.15f, 0.02f);
            Material tireMat = MakeLitMat(lit, new Color(0.11f, 0.11f, 0.12f), _tireTex, 0.20f, 0.02f);
            Material rimMat = MakeLitMat(lit, new Color(0.76f, 0.78f, 0.82f), null, 0.85f, 0.70f);
            Material headLightMat = MakeGlowMat(unlit, lit, new Color(0.15f, 0.88f, 1.0f));
            Material tailLightMat = MakeGlowMat(unlit, lit, new Color(1.0f, 0.12f, 0.15f));
            Material underGlowMat = MakeGlowMat(unlit, lit, new Color(0.10f, 0.82f, 1.0f));
            Material batteryLedMat = MakeGlowMat(unlit, lit, new Color(0.15f, 1.0f, 0.30f));

            parts.HeadlightMat = headLightMat;
            parts.UnderGlowMat = underGlowMat;
            parts.BatteryLedMat = batteryLedMat;
            parts.EyeMat = eyeMat;
            parts.IrisRimMat = irisRimMat;

            // ===================== 1. ARTICULATED LIVE SEAL HIERARCHY =====================
            var sealRoot = new GameObject("SealMod_SealRoot_" + tagSuffix);
            sealRoot.transform.SetParent(grannyHost.transform, false);
            sealRoot.transform.localPosition = Vector3.zero;
            sealRoot.transform.localRotation = Quaternion.identity;
            sealRoot.transform.localScale = Vector3.one;
            parts.SealRoot = sealRoot;

            var bodyPivot = new GameObject("BodyPivot").transform;
            bodyPivot.SetParent(sealRoot.transform, false);
            bodyPivot.localPosition = new Vector3(0f, 0.25f, 0f);
            parts.BodyPivot = bodyPivot;

            // Main sculpted chubby torso
            var torsoObj = AddMeshPart("SealTorso", bodyPivot, _torsoMesh, furMat, parts.AllSealRenderers);
            torsoObj.transform.localPosition = new Vector3(0f, 0.56f, 0f);
            parts.TorsoTransform = torsoObj.transform;

            // Soft chubby belly bulge nestled smoothly into lower torso with spring-damper jiggle!
            var bellyPivot = new GameObject("BellyJigglePivot").transform;
            bellyPivot.SetParent(torsoObj.transform, false);
            bellyPivot.localPosition = new Vector3(0f, -0.09f, 0.225f);
            AddMeshPart("ChubbyBelly", bellyPivot, _bellyPatchMesh, bellySoftMat, parts.AllSealRenderers);
            parts.BellyJigglePivot = bellyPivot;

            // Articulated Upper Body / Spine (chest, shoulders & head flex independently!)
            var upperBody = new GameObject("UpperBodyPivot").transform;
            upperBody.SetParent(torsoObj.transform, false);
            upperBody.localPosition = new Vector3(0f, 0.12f, 0f);
            parts.UpperBodyPivot = upperBody;

            // Cute soft neck fat roll (gives authentic chubby Baikal seal silhouette!)
            var neckRoll = AddMeshPart("NeckRoll", upperBody, _sphereHiMesh, furMat, parts.AllSealRenderers);
            neckRoll.transform.localPosition = new Vector3(0f, 0.31f, 0.04f);
            neckRoll.transform.localScale = new Vector3(0.42f, 0.16f, 0.40f);

            // Flexible NeckPivot -> HeadPivot
            var neckPivot = new GameObject("NeckPivot").transform;
            neckPivot.SetParent(upperBody, false);
            neckPivot.localPosition = new Vector3(0f, 0.36f, 0.04f);
            parts.NeckPivot = neckPivot;

            var headPivot = new GameObject("HeadPivot").transform;
            headPivot.SetParent(neckPivot, false);
            headPivot.localPosition = Vector3.zero;
            parts.HeadPivot = headPivot;

            var headObj = AddMeshPart("SealHead", headPivot, _headMesh, furMat, parts.AllSealRenderers);
            headObj.transform.localPosition = new Vector3(0f, 0.10f, 0.03f);

            // Tiny cute ear dimple spots on the sides of head
            var earL = AddMeshPart("EarDimpleL", headPivot, _sphereHiMesh, flipperMat, parts.AllSealRenderers);
            earL.transform.localPosition = new Vector3(-0.235f, 0.13f, -0.02f);
            earL.transform.localScale = new Vector3(0.028f, 0.042f, 0.035f);
            var earR = AddMeshPart("EarDimpleR", headPivot, _sphereHiMesh, flipperMat, parts.AllSealRenderers);
            earR.transform.localPosition = new Vector3(0.235f, 0.13f, -0.02f);
            earR.transform.localScale = new Vector3(0.028f, 0.042f, 0.035f);

            // Soft pink cheek blushes for adorable charm!
            var blushL = AddMeshPart("BlushL", headPivot, _sphereHiMesh, blushMat, parts.AllSealRenderers);
            blushL.transform.localPosition = new Vector3(-0.175f, 0.088f, 0.182f);
            blushL.transform.localScale = new Vector3(0.072f, 0.042f, 0.032f);
            var blushR = AddMeshPart("BlushR", headPivot, _sphereHiMesh, blushMat, parts.AllSealRenderers);
            blushR.transform.localPosition = new Vector3(0.175f, 0.088f, 0.182f);
            blushR.transform.localScale = new Vector3(0.072f, 0.042f, 0.032f);

            // Organic warm cream whisker pads with authentic dark whisker-follicle dots & cute :3 philtrum!
            var muzzleL = AddMeshPart("MuzzleL", headPivot, _muzzleMesh, muzzleMat, parts.AllSealRenderers);
            muzzleL.transform.localPosition = new Vector3(-0.072f, 0.058f, 0.236f);
            muzzleL.transform.localRotation = Quaternion.Euler(8f, -20f, 10f);
            AddWhiskerFollicleDots(muzzleL.transform, -1f, follicleMat, parts.AllSealRenderers);
            parts.MuzzleLeft = muzzleL.transform;

            var muzzleR = AddMeshPart("MuzzleR", headPivot, _muzzleMesh, muzzleMat, parts.AllSealRenderers);
            muzzleR.transform.localPosition = new Vector3(0.072f, 0.058f, 0.236f);
            muzzleR.transform.localRotation = Quaternion.Euler(8f, 20f, -10f);
            AddWhiskerFollicleDots(muzzleR.transform, 1f, follicleMat, parts.AllSealRenderers);
            parts.MuzzleRight = muzzleR.transform;

            // Cute dark philtrum cleft & subtle :3 smile crease between muzzle pads
            var philtrum = AddMeshPart("Philtrum", headPivot, _sphereHiMesh, follicleMat, parts.AllSealRenderers);
            philtrum.transform.localPosition = new Vector3(0f, 0.068f, 0.302f);
            philtrum.transform.localScale = new Vector3(0.012f, 0.052f, 0.014f);

            var smileL = AddMeshPart("SmileL", headPivot, _sphereHiMesh, follicleMat, parts.AllSealRenderers);
            smileL.transform.localPosition = new Vector3(-0.036f, 0.036f, 0.296f);
            smileL.transform.localRotation = Quaternion.Euler(0f, -18f, 16f);
            smileL.transform.localScale = new Vector3(0.064f, 0.010f, 0.012f);

            var smileR = AddMeshPart("SmileR", headPivot, _sphereHiMesh, follicleMat, parts.AllSealRenderers);
            smileR.transform.localPosition = new Vector3(0.036f, 0.036f, 0.296f);
            smileR.transform.localRotation = Quaternion.Euler(0f, 18f, -16f);
            smileR.transform.localScale = new Vector3(0.064f, 0.010f, 0.012f);

            // Twitching shiny black heart-shaped nose with two cute nostrils!
            var nosePivot = new GameObject("NosePivot").transform;
            nosePivot.SetParent(headPivot, false);
            nosePivot.localPosition = new Vector3(0f, 0.104f, 0.308f);
            parts.NosePivot = nosePivot;

            var nose = AddMeshPart("Nose", nosePivot, _noseMesh, noseMat, parts.AllSealRenderers);
            nose.transform.localScale = new Vector3(1.22f, 1.20f, 1.20f);
            var nostL = AddMeshPart("NostrilL", nosePivot, _sphereHiMesh, nostrilMat, parts.AllSealRenderers);
            nostL.transform.localPosition = new Vector3(-0.022f, -0.002f, 0.035f);
            nostL.transform.localScale = new Vector3(0.016f, 0.022f, 0.014f);
            var nostR = AddMeshPart("NostrilR", nosePivot, _sphereHiMesh, nostrilMat, parts.AllSealRenderers);
            nostR.transform.localPosition = new Vector3(0.022f, -0.002f, 0.035f);
            nostR.transform.localScale = new Vector3(0.016f, 0.022f, 0.014f);

            // Jaw + playful pink tongue (cleanly tucked inside mouth when calm; sticks out & wags during chase/bark!)
            var jawPivot = new GameObject("JawPivot").transform;
            jawPivot.SetParent(headPivot, false);
            jawPivot.localPosition = new Vector3(0f, 0.014f, 0.175f);
            parts.JawPivot = jawPivot;

            var lowerChin = AddMeshPart("LowerChin", jawPivot, _sphereHiMesh, muzzleMat, parts.AllSealRenderers);
            lowerChin.transform.localPosition = new Vector3(0f, -0.020f, 0.056f);
            lowerChin.transform.localScale = new Vector3(0.135f, 0.066f, 0.125f);

            var mouthCav = AddMeshPart("MouthCavity", jawPivot, _sphereHiMesh, mouthInsideMat, parts.AllSealRenderers);
            mouthCav.transform.localPosition = new Vector3(0f, 0.002f, 0.055f);
            mouthCav.transform.localScale = new Vector3(0.105f, 0.042f, 0.085f);

            var tonguePivot = new GameObject("TonguePivot").transform;
            tonguePivot.SetParent(jawPivot, false);
            tonguePivot.localPosition = new Vector3(0f, -0.006f, 0.065f);
            tonguePivot.localScale = new Vector3(0.01f, 0.01f, 0.01f); // Tucked cleanly inside mouth when calm!
            parts.TonguePivot = tonguePivot;

            var tongue = AddMeshPart("Tongue", tonguePivot, _sphereHiMesh, tongueMat, parts.AllSealRenderers);
            tongue.transform.localPosition = new Vector3(0f, 0f, 0.036f);
            tongue.transform.localScale = new Vector3(0.072f, 0.024f, 0.110f);

            // Expressive glossy eyes with moving eyeballs, lower eyelid rims & REAL blinking upper eyelids!
            BuildLiveEye("EyeL", headPivot, new Vector3(-0.114f, 0.156f, 0.238f), -1f, eyeMat, irisRimMat, glintMat, eyelidMat, parts.AllSealRenderers, out parts.EyeLeftPivot, out parts.EyelidLeftPivot);
            BuildLiveEye("EyeR", headPivot, new Vector3(0.114f, 0.156f, 0.238f), 1f, eyeMat, irisRimMat, glintMat, eyelidMat, parts.AllSealRenderers, out parts.EyeRightPivot, out parts.EyelidRightPivot);

            // Subtle natural fur brow tufts nestled cleanly inside the skull silhouette (pop into angry V during chase!)
            var browLPivot = new GameObject("BrowL").transform;
            browLPivot.SetParent(headPivot, false);
            browLPivot.localPosition = new Vector3(-0.106f, 0.208f, 0.234f);
            var browLMesh = AddMeshPart("BrowLMesh", browLPivot, _sphereHiMesh, browMat, parts.AllSealRenderers);
            browLMesh.transform.localScale = new Vector3(0.076f, 0.018f, 0.022f);
            parts.BrowLeft = browLPivot;

            var browRPivot = new GameObject("BrowR").transform;
            browRPivot.SetParent(headPivot, false);
            browRPivot.localPosition = new Vector3(0.106f, 0.208f, 0.234f);
            var browRMesh = AddMeshPart("BrowRMesh", browRPivot, _sphereHiMesh, browMat, parts.AllSealRenderers);
            browRMesh.transform.localScale = new Vector3(0.076f, 0.018f, 0.022f);
            parts.BrowRight = browRPivot;

            // Pivoted Whisker Bundles (6 per side) so they twitch & flutter alive!
            parts.WhiskersLeftPivot = BuildWhiskerBundle("WhiskersL", headPivot, -1f, whiskerMat, parts.AllSealRenderers);
            parts.WhiskersRightPivot = BuildWhiskerBundle("WhiskersR", headPivot, 1f, whiskerMat, parts.AllSealRenderers);

            // Organic furred shoulder blends so flippers flow smoothly out of the chubby torso!
            var shoulderL = AddMeshPart("ShoulderBlendL", upperBody, _sphereHiMesh, furMat, parts.AllSealRenderers);
            shoulderL.transform.localPosition = new Vector3(-0.245f, 0.055f, 0.055f);
            shoulderL.transform.localScale = new Vector3(0.16f, 0.19f, 0.18f);
            var shoulderR = AddMeshPart("ShoulderBlendR", upperBody, _sphereHiMesh, furMat, parts.AllSealRenderers);
            shoulderR.transform.localPosition = new Vector3(0.245f, 0.055f, 0.055f);
            shoulderR.transform.localScale = new Vector3(0.16f, 0.19f, 0.18f);

            // Front Flippers attached to UpperBodyPivot with natural downward drape & articulated wrist bend!
            var leftArmPivot = new GameObject("LeftFlipperPivot").transform;
            leftArmPivot.SetParent(upperBody, false);
            leftArmPivot.localPosition = new Vector3(-0.275f, 0.05f, 0.06f);
            var leftTip = new GameObject("LeftFlipperTip").transform;
            leftTip.SetParent(leftArmPivot, false);
            AddMeshPart("LeftFlipper", leftTip, _frontFlipperMeshL, flipperMat, parts.AllSealRenderers);
            AddFlipperClaws(leftTip, false, darkClawMat, parts.AllSealRenderers);
            parts.LeftFlipperPivot = leftArmPivot;
            parts.LeftFlipperTip = leftTip;

            var rightArmPivot = new GameObject("RightFlipperPivot").transform;
            rightArmPivot.SetParent(upperBody, false);
            rightArmPivot.localPosition = new Vector3(0.275f, 0.05f, 0.06f);
            var rightTip = new GameObject("RightFlipperTip").transform;
            rightTip.SetParent(rightArmPivot, false);
            AddMeshPart("RightFlipper", rightTip, _frontFlipperMeshR, flipperMat, parts.AllSealRenderers);
            AddFlipperClaws(rightTip, true, darkClawMat, parts.AllSealRenderers);
            parts.RightFlipperPivot = rightArmPivot;
            parts.RightFlipperTip = rightTip;

            // Rear Hind Flippers planted right onto the two hoverboard footpads!
            var leftHindPivot = new GameObject("LeftHindPivot").transform;
            leftHindPivot.SetParent(torsoObj.transform, false);
            leftHindPivot.localPosition = new Vector3(-0.19f, -0.52f, -0.02f);
            AddMeshPart("LeftHindFlipper", leftHindPivot, _hindFlipperMeshL, flipperMat, parts.AllSealRenderers);
            parts.LeftHindPivot = leftHindPivot;

            var rightHindPivot = new GameObject("RightHindPivot").transform;
            rightHindPivot.SetParent(torsoObj.transform, false);
            rightHindPivot.localPosition = new Vector3(0.19f, -0.52f, -0.02f);
            AddMeshPart("RightHindFlipper", rightHindPivot, _hindFlipperMeshR, flipperMat, parts.AllSealRenderers);
            parts.RightHindPivot = rightHindPivot;

            // Wiggling cute tail at the back
            var tailPivot = new GameObject("TailPivot").transform;
            tailPivot.SetParent(torsoObj.transform, false);
            tailPivot.localPosition = new Vector3(0f, -0.45f, -0.18f);
            var tailObj = AddMeshPart("TailStub", tailPivot, _sphereHiMesh, furMat, parts.AllSealRenderers);
            tailObj.transform.localScale = new Vector3(0.135f, 0.135f, 0.23f);
            tailObj.transform.localRotation = Quaternion.Euler(-22f, 0f, 0f);
            parts.TailPivot = tailPivot;

            // ===================== 2. ARTICULATED DUAL-GYRO HOVERBOARD (WORLD OBJECT!) =====================
            var hbRoot = new GameObject("SealMod_Hoverboard_" + tagSuffix);
            hbRoot.transform.position = grannyHost.transform.position;
            hbRoot.transform.rotation = grannyHost.transform.rotation;
            parts.HoverboardRoot = hbRoot;

            var hbVisual = new GameObject("HoverboardVisual").transform;
            hbVisual.SetParent(hbRoot.transform, false);
            hbVisual.localPosition = new Vector3(0f, 0.16f, 0f);
            hbVisual.localScale = new Vector3(1.22f, 1.18f, 1.22f);
            parts.HoverboardVisual = hbVisual;

            // Center hinge axle + battery LED
            var axle = AddMeshPart("CenterAxle", hbVisual, _cylinderMesh, trimMat, parts.AllBoardRenderers);
            axle.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            axle.transform.localScale = new Vector3(0.11f, 0.16f, 0.11f);

            var led = AddMeshPart("BatteryLED", hbVisual, _sphereHiMesh, batteryLedMat, parts.AllBoardRenderers);
            led.transform.localPosition = new Vector3(0f, 0.062f, 0.02f);
            led.transform.localScale = new Vector3(0.06f, 0.016f, 0.03f);

            var glowStrip = AddMeshPart("UnderGlow", hbVisual, _sphereHiMesh, underGlowMat, parts.AllBoardRenderers);
            glowStrip.transform.localPosition = new Vector3(0f, -0.045f, 0f);
            glowStrip.transform.localScale = new Vector3(0.46f, 0.018f, 0.14f);

            // Independent Left & Right gyro deck halves (tilt differentially when steering!)
            var deckLeftPivot = new GameObject("DeckLeftPivot").transform;
            deckLeftPivot.SetParent(hbVisual, false);
            parts.DeckLeftPivot = deckLeftPivot;

            var deckRightPivot = new GameObject("DeckRightPivot").transform;
            deckRightPivot.SetParent(hbVisual, false);
            parts.DeckRightPivot = deckRightPivot;

            var deckL = AddMeshPart("DeckLeft", deckLeftPivot, _deckHalfMesh, deckMat, parts.AllBoardRenderers);
            deckL.transform.localPosition = new Vector3(-0.18f, 0.01f, 0f);
            var padL = AddMeshPart("FootPadL", deckLeftPivot, _sphereHiMesh, gripMat, parts.AllBoardRenderers);
            padL.transform.localPosition = new Vector3(-0.18f, 0.056f, 0f);
            padL.transform.localScale = new Vector3(0.21f, 0.025f, 0.24f);
            var hlL = AddMeshPart("HeadlightL", deckLeftPivot, _sphereHiMesh, headLightMat, parts.AllBoardRenderers);
            hlL.transform.localPosition = new Vector3(-0.17f, 0.012f, 0.145f);
            hlL.transform.localScale = new Vector3(0.13f, 0.022f, 0.028f);
            var tlL = AddMeshPart("TaillightL", deckLeftPivot, _sphereHiMesh, tailLightMat, parts.AllBoardRenderers);
            tlL.transform.localPosition = new Vector3(-0.17f, 0.012f, -0.142f);
            tlL.transform.localScale = new Vector3(0.10f, 0.020f, 0.026f);
            var fendL = AddMeshPart("FenderL", deckLeftPivot, _sphereHiMesh, fenderMat, parts.AllBoardRenderers);
            fendL.transform.localPosition = new Vector3(-0.34f, 0.085f, 0f);
            fendL.transform.localScale = new Vector3(0.12f, 0.072f, 0.29f);
            parts.WheelLeft = BuildWheel("WheelL", deckLeftPivot, new Vector3(-0.37f, 0f, 0f), tireMat, rimMat, headLightMat, parts.AllBoardRenderers);

            var deckR = AddMeshPart("DeckRight", deckRightPivot, _deckHalfMesh, deckMat, parts.AllBoardRenderers);
            deckR.transform.localPosition = new Vector3(0.18f, 0.01f, 0f);
            deckR.transform.localScale = new Vector3(-1f, 1f, 1f);
            var padR = AddMeshPart("FootPadR", deckRightPivot, _sphereHiMesh, gripMat, parts.AllBoardRenderers);
            padR.transform.localPosition = new Vector3(0.18f, 0.056f, 0f);
            padR.transform.localScale = new Vector3(0.21f, 0.025f, 0.24f);
            var hlR = AddMeshPart("HeadlightR", deckRightPivot, _sphereHiMesh, headLightMat, parts.AllBoardRenderers);
            hlR.transform.localPosition = new Vector3(0.17f, 0.012f, 0.145f);
            hlR.transform.localScale = new Vector3(0.13f, 0.022f, 0.028f);
            var tlR = AddMeshPart("TaillightR", deckRightPivot, _sphereHiMesh, tailLightMat, parts.AllBoardRenderers);
            tlR.transform.localPosition = new Vector3(0.17f, 0.012f, -0.142f);
            tlR.transform.localScale = new Vector3(0.10f, 0.020f, 0.026f);
            var fendR = AddMeshPart("FenderR", deckRightPivot, _sphereHiMesh, fenderMat, parts.AllBoardRenderers);
            fendR.transform.localPosition = new Vector3(0.34f, 0.085f, 0f);
            fendR.transform.localScale = new Vector3(0.12f, 0.072f, 0.29f);
            parts.WheelRight = BuildWheel("WheelR", deckRightPivot, new Vector3(0.37f, 0f, 0f), tireMat, rimMat, headLightMat, parts.AllBoardRenderers);

            // Subtle floor LED glow placed low & forward so it never tints the seal blue!
            var lightObj = new GameObject("HoverboardLight");
            lightObj.transform.SetParent(hbVisual, false);
            lightObj.transform.localPosition = new Vector3(0f, -0.05f, 0.55f);
            var light = lightObj.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(0.18f, 0.85f, 1.0f);
            light.intensity = 0.35f;
            light.range = 4.5f;
            parts.HoverLight = light;

            // 3/4 front-top warm key light giving crisp sculptural 3D highlights on fur, muzzle & eyes!
            var faceFillObj = new GameObject("SealWarmKeyLight");
            faceFillObj.transform.SetParent(sealRoot.transform, false);
            faceFillObj.transform.localPosition = new Vector3(0.45f, 1.32f, 1.15f);
            var faceLight = faceFillObj.AddComponent<Light>();
            faceLight.type = LightType.Point;
            faceLight.color = new Color(1.0f, 0.93f, 0.84f);
            faceLight.intensity = 1.90f;
            faceLight.range = 10.5f;

            // ===================== 3. 3D COMIC IMPACT BURST (HIDDEN UNTIL KNOCKOUT SLAP!) =====================
            Material impactCoreMat = MakeGlowMat(unlit, lit, new Color(1.0f, 0.95f, 0.65f));
            Material impactRingMat = MakeGlowMat(unlit, lit, new Color(1.0f, 0.45f, 0.12f));
            Material impactStarMat = MakeGlowMat(unlit, lit, new Color(1.0f, 0.86f, 0.18f));

            var burstRoot = new GameObject("SealMod_ImpactBurst").transform;
            burstRoot.SetParent(sealRoot.transform, false);
            burstRoot.localPosition = new Vector3(0f, 1.08f, 0.52f);
            parts.ImpactBurstRoot = burstRoot;

            var coreObj = AddMeshPart("ImpactCore", burstRoot, _impactStarMesh, impactCoreMat, parts.AllSealRenderers);
            coreObj.transform.localScale = new Vector3(0.62f, 0.62f, 0.38f);
            parts.ImpactCore = coreObj.transform;

            var ringObj = AddMeshPart("ImpactRing", burstRoot, _impactRingMesh, impactRingMat, parts.AllSealRenderers);
            ringObj.transform.localScale = Vector3.one;
            parts.ImpactRing = ringObj.transform;

            var starsPivot = new GameObject("ImpactStars").transform;
            starsPivot.SetParent(burstRoot, false);
            parts.ImpactStarsPivot = starsPivot;
            for (int st = 0; st < 6; st++)
            {
                float ang = st * (Mathf.PI * 2f / 6f);
                var star = AddMeshPart($"KOStar_{st}", starsPivot, _impactStarMesh, impactStarMat, parts.AllSealRenderers);
                star.transform.localPosition = new Vector3(Mathf.Cos(ang) * 0.36f, Mathf.Sin(ang) * 0.36f, 0.04f);
                star.transform.localRotation = Quaternion.Euler(0f, 0f, ang * Mathf.Rad2Deg);
                star.transform.localScale = new Vector3(0.22f, 0.22f, 0.16f);
            }

            var flashObj = new GameObject("ImpactFlashLight");
            flashObj.transform.SetParent(burstRoot, false);
            var flashLight = flashObj.AddComponent<Light>();
            flashLight.type = LightType.Point;
            flashLight.color = new Color(1.0f, 0.82f, 0.35f);
            flashLight.intensity = 0f;
            flashLight.range = 10f;
            parts.ImpactFlashLight = flashLight;

            burstRoot.gameObject.SetActive(false);

            return parts;
        }

        // ===================== ADORABLE 3D PLUSH BABY SEAL (REPLACES TEDDY BEAR!) =====================
        // Canonical height ~ 0.56 units (from y = 0 bottom to y = 0.56 top of head), facing +Z!
        public static PlushSealParts BuildPlushBabySeal(GameObject host, string tagSuffix)
        {
            EnsureSharedAssets();

            Shader lit = FindLitShader(host);
            Shader unlit = FindUnlitShader(lit);

            var parts = new PlushSealParts();

            // Reuse cached shared plush materials (ZERO shader compiles or material allocations when throwing!)
            if (_sharedPlushBodyMat == null)
            {
                _sharedPlushBodyMat = MakeLitMat(lit, new Color(0.98f, 0.96f, 0.92f), _plushSealTex, 0.08f, 0.0f);
                ApplyFurBumpAndAmbient(_sharedPlushBodyMat, _plushSealTex, 0.30f, 0.40f);
                _sharedPlushBodyMat.hideFlags = HideFlags.DontUnloadUnusedAsset;

                _sharedPlushMuzzleMat = MakeLitMat(lit, new Color(1.0f, 0.98f, 0.95f), _bellyCreamTex, 0.08f, 0.0f);
                ApplyFurBumpAndAmbient(_sharedPlushMuzzleMat, _bellyCreamTex, 0.16f, 0.42f);
                _sharedPlushMuzzleMat.hideFlags = HideFlags.DontUnloadUnusedAsset;

                _sharedPlushFlipperMat = MakeLitMat(lit, new Color(0.88f, 0.86f, 0.83f), _plushSealTex, 0.10f, 0.0f);
                ApplyFurBumpAndAmbient(_sharedPlushFlipperMat, _plushSealTex, 0.24f, 0.34f);
                _sharedPlushFlipperMat.hideFlags = HideFlags.DontUnloadUnusedAsset;

                _sharedPlushGlintMat = MakeGlowMat(unlit, lit, Color.white);
                _sharedPlushGlintMat.hideFlags = HideFlags.DontUnloadUnusedAsset;

                _sharedPlushNoseMat = MakeLitMat(lit, new Color(0.05f, 0.04f, 0.05f), null, 0.92f, 0.05f);
                _sharedPlushNoseMat.hideFlags = HideFlags.DontUnloadUnusedAsset;

                _sharedPlushStitchMat = MakeLitMat(lit, new Color(0.18f, 0.15f, 0.15f), null, 0.12f, 0.0f);
                _sharedPlushStitchMat.hideFlags = HideFlags.DontUnloadUnusedAsset;

                _sharedPlushBlushMat = MakeLitMat(lit, new Color(0.98f, 0.54f, 0.58f), null, 0.10f, 0.0f);
                ApplyFurBumpAndAmbient(_sharedPlushBlushMat, null, 0f, 0.34f);
                _sharedPlushBlushMat.hideFlags = HideFlags.DontUnloadUnusedAsset;

                _sharedPlushRibbonMat = MakeLitMat(lit, new Color(0.86f, 0.12f, 0.16f), null, 0.25f, 0.0f);
                ApplyFurBumpAndAmbient(_sharedPlushRibbonMat, null, 0f, 0.30f);
                _sharedPlushRibbonMat.hideFlags = HideFlags.DontUnloadUnusedAsset;

                _sharedPlushWhiskerMat = MakeLitMat(lit, new Color(0.28f, 0.26f, 0.26f), null, 0.15f, 0.0f);
                ApplyFurBumpAndAmbient(_sharedPlushWhiskerMat, null, 0f, 0.15f);
                _sharedPlushWhiskerMat.hideFlags = HideFlags.DontUnloadUnusedAsset;
            }

            Material plushMat = _sharedPlushBodyMat;
            parts.PlushBodyMat = plushMat;
            Material muzzlePlushMat = _sharedPlushMuzzleMat;
            Material flipperPlushMat = _sharedPlushFlipperMat;

            // Per-instance button eye mat (only 1 lightweight mat so red-eye glow stays independent!)
            Material buttonEyeMat = MakeLitMat(lit, new Color(0.02f, 0.02f, 0.025f), null, 0.96f, 0.12f);
            parts.EyeMat = buttonEyeMat;

            Material glintMat = _sharedPlushGlintMat;
            Material noseMat = _sharedPlushNoseMat;
            Material stitchDarkMat = _sharedPlushStitchMat;
            Material blushMat = _sharedPlushBlushMat;
            Material ribbonMat = _sharedPlushRibbonMat;
            Material whiskerMat = _sharedPlushWhiskerMat;

            var root = new GameObject("SealMod_PlushSeal_" + tagSuffix);
            root.transform.SetParent(host.transform, false);
            root.transform.localPosition = Vector3.zero;
            root.transform.localRotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;
            parts.Root = root;

            var bodyPivot = new GameObject("PlushBodyPivot").transform;
            bodyPivot.SetParent(root.transform, false);
            bodyPivot.localPosition = new Vector3(0f, 0.19f, 0f);
            parts.BodyPivot = bodyPivot;

            // Plump chubby sitting plush body (round huggable bean!)
            var body = AddMeshPart("PlushTorso", bodyPivot, _sphereHiMesh, plushMat, parts.AllRenderers);
            body.transform.localScale = new Vector3(0.32f, 0.35f, 0.31f);

            // Cute stitched seam stripe down center of tummy
            var seam = AddMeshPart("PlushBellySeam", bodyPivot, _sphereHiMesh, stitchDarkMat, parts.AllRenderers);
            seam.transform.localPosition = new Vector3(0f, -0.01f, 0.152f);
            seam.transform.localScale = new Vector3(0.008f, 0.23f, 0.008f);

            // Little bright red ribbon bow tie at the neck!
            var bowRoot = new GameObject("PlushRibbonBow").transform;
            bowRoot.SetParent(bodyPivot, false);
            bowRoot.localPosition = new Vector3(0f, 0.135f, 0.115f);
            bowRoot.localRotation = Quaternion.Euler(14f, 0f, 0f);

            var bowKnot = AddMeshPart("BowKnot", bowRoot, _sphereHiMesh, ribbonMat, parts.AllRenderers);
            bowKnot.transform.localScale = new Vector3(0.044f, 0.036f, 0.034f);
            var bowL = AddMeshPart("BowLoopL", bowRoot, _sphereHiMesh, ribbonMat, parts.AllRenderers);
            bowL.transform.localPosition = new Vector3(-0.048f, 0.004f, -0.004f);
            bowL.transform.localRotation = Quaternion.Euler(0f, -15f, 16f);
            bowL.transform.localScale = new Vector3(0.072f, 0.048f, 0.026f);
            var bowR = AddMeshPart("BowLoopR", bowRoot, _sphereHiMesh, ribbonMat, parts.AllRenderers);
            bowR.transform.localPosition = new Vector3(0.048f, 0.004f, -0.004f);
            bowR.transform.localRotation = Quaternion.Euler(0f, 15f, -16f);
            bowR.transform.localScale = new Vector3(0.072f, 0.048f, 0.026f);

            // Big adorable chubby plush head!
            var headPivot = new GameObject("PlushHeadPivot").transform;
            headPivot.SetParent(bodyPivot, false);
            headPivot.localPosition = new Vector3(0f, 0.16f, 0.02f);
            parts.HeadPivot = headPivot;

            var head = AddMeshPart("PlushHead", headPivot, _sphereHiMesh, plushMat, parts.AllRenderers);
            head.transform.localPosition = new Vector3(0f, 0.095f, 0.01f);
            head.transform.localScale = new Vector3(0.31f, 0.275f, 0.295f);

            // Soft chubby muzzle cushions + cute :3 stitched smile!
            var muzL = AddMeshPart("PlushMuzL", headPivot, _sphereHiMesh, muzzlePlushMat, parts.AllRenderers);
            muzL.transform.localPosition = new Vector3(-0.044f, 0.068f, 0.138f);
            muzL.transform.localScale = new Vector3(0.088f, 0.066f, 0.066f);
            var muzR = AddMeshPart("PlushMuzR", headPivot, _sphereHiMesh, muzzlePlushMat, parts.AllRenderers);
            muzR.transform.localPosition = new Vector3(0.044f, 0.068f, 0.138f);
            muzR.transform.localScale = new Vector3(0.088f, 0.066f, 0.066f);

            var phil = AddMeshPart("PlushPhiltrum", headPivot, _sphereHiMesh, stitchDarkMat, parts.AllRenderers);
            phil.transform.localPosition = new Vector3(0f, 0.074f, 0.168f);
            phil.transform.localScale = new Vector3(0.009f, 0.036f, 0.009f);
            var smL = AddMeshPart("PlushSmileL", headPivot, _sphereHiMesh, stitchDarkMat, parts.AllRenderers);
            smL.transform.localPosition = new Vector3(-0.024f, 0.052f, 0.165f);
            smL.transform.localRotation = Quaternion.Euler(0f, -15f, 22f);
            smL.transform.localScale = new Vector3(0.044f, 0.008f, 0.008f);
            var smR = AddMeshPart("PlushSmileR", headPivot, _sphereHiMesh, stitchDarkMat, parts.AllRenderers);
            smR.transform.localPosition = new Vector3(0.024f, 0.052f, 0.165f);
            smR.transform.localRotation = Quaternion.Euler(0f, 15f, -22f);
            smR.transform.localScale = new Vector3(0.044f, 0.008f, 0.008f);

            // Cute shiny black button nose!
            var pNose = AddMeshPart("PlushNose", headPivot, _noseMesh, noseMat, parts.AllRenderers);
            pNose.transform.localPosition = new Vector3(0f, 0.098f, 0.170f);
            pNose.transform.localScale = new Vector3(0.68f, 0.65f, 0.65f);

            // Big kawaii glossy button eyes with cute white catchlights!
            for (int side = -1; side <= 1; side += 2)
            {
                string sName = side < 0 ? "L" : "R";
                var eye = AddMeshPart("PlushEye" + sName, headPivot, _sphereHiMesh, buttonEyeMat, parts.AllRenderers);
                eye.transform.localPosition = new Vector3(side * 0.070f, 0.128f, 0.132f);
                eye.transform.localScale = new Vector3(0.062f, 0.066f, 0.048f);

                var g1 = AddMeshPart("PlushGlint1" + sName, eye.transform, _sphereHiMesh, glintMat, parts.AllRenderers);
                g1.transform.localPosition = new Vector3(-side * 0.14f, 0.18f, 0.42f);
                g1.transform.localScale = new Vector3(0.32f, 0.32f, 0.22f);

                var g2 = AddMeshPart("PlushGlint2" + sName, eye.transform, _sphereHiMesh, glintMat, parts.AllRenderers);
                g2.transform.localPosition = new Vector3(side * 0.15f, -0.16f, 0.42f);
                g2.transform.localScale = new Vector3(0.15f, 0.15f, 0.14f);

                // Rosy pink plush cheeks!
                var bl = AddMeshPart("PlushBlush" + sName, headPivot, _sphereHiMesh, blushMat, parts.AllRenderers);
                bl.transform.localPosition = new Vector3(side * 0.108f, 0.082f, 0.106f);
                bl.transform.localScale = new Vector3(0.052f, 0.032f, 0.024f);

                // Cute short plush thread whiskers (3 per side)
                for (int w = 0; w < 3; w++)
                {
                    var wh = AddMeshPart($"PlushWhisk_{sName}_{w}", headPivot, _cylinderMesh, whiskerMat, parts.AllRenderers);
                    float yOff = 0.074f - w * 0.012f;
                    wh.transform.localPosition = new Vector3(side * 0.102f, yOff, 0.132f);
                    wh.transform.localRotation = Quaternion.Euler(0f, side * -18f, side * (80f + w * 10f));
                    wh.transform.localScale = new Vector3(0.005f, 0.072f, 0.005f);
                }
            }

            // Stubby chubby front plush flippers hugging slightly forward!
            var lFlip = new GameObject("PlushFlipperL").transform;
            lFlip.SetParent(bodyPivot, false);
            lFlip.localPosition = new Vector3(-0.145f, 0.02f, 0.035f);
            lFlip.localRotation = Quaternion.Euler(14f, 38f, 44f);
            var lFlipMesh = AddMeshPart("PlushFlipMeshL", lFlip, _frontFlipperMeshL, flipperPlushMat, parts.AllRenderers);
            lFlipMesh.transform.localScale = new Vector3(0.42f, 0.55f, 0.55f);
            parts.LeftFlipperPivot = lFlip;

            var rFlip = new GameObject("PlushFlipperR").transform;
            rFlip.SetParent(bodyPivot, false);
            rFlip.localPosition = new Vector3(0.145f, 0.02f, 0.035f);
            rFlip.localRotation = Quaternion.Euler(14f, -38f, -44f);
            var rFlipMesh = AddMeshPart("PlushFlipMeshR", rFlip, _frontFlipperMeshR, flipperPlushMat, parts.AllRenderers);
            rFlipMesh.transform.localScale = new Vector3(0.42f, 0.55f, 0.55f);
            parts.RightFlipperPivot = rFlip;

            // Cute sitting rear plush tail-flippers sticking forward at the bottom like a plushie!
            var tailPivot = new GameObject("PlushTailPivot").transform;
            tailPivot.SetParent(bodyPivot, false);
            tailPivot.localPosition = new Vector3(0f, -0.12f, -0.10f);
            parts.TailPivot = tailPivot;

            var tailL = AddMeshPart("PlushHindL", bodyPivot, _sphereHiMesh, flipperPlushMat, parts.AllRenderers);
            tailL.transform.localPosition = new Vector3(-0.085f, -0.132f, 0.095f);
            tailL.transform.localRotation = Quaternion.Euler(10f, -24f, 0f);
            tailL.transform.localScale = new Vector3(0.105f, 0.068f, 0.145f);

            var tailR = AddMeshPart("PlushHindR", bodyPivot, _sphereHiMesh, flipperPlushMat, parts.AllRenderers);
            tailR.transform.localPosition = new Vector3(0.085f, -0.132f, 0.095f);
            tailR.transform.localRotation = Quaternion.Euler(10f, 24f, 0f);
            tailR.transform.localScale = new Vector3(0.105f, 0.068f, 0.145f);

            var rearStub = AddMeshPart("PlushRearTail", tailPivot, _sphereHiMesh, plushMat, parts.AllRenderers);
            rearStub.transform.localScale = new Vector3(0.095f, 0.075f, 0.135f);

            return parts;
        }

        private static void BuildLiveEye(
            string name, Transform parent, Vector3 pos, float side,
            Material eyeMat, Material irisRimMat, Material glintMat, Material eyelidMat,
            List<Renderer> list, out Transform eyePivot, out Transform eyelidPivot)
        {
            var socket = new GameObject(name + "_Socket").transform;
            socket.SetParent(parent, false);
            socket.localPosition = pos;

            // Rotating eyeball for realistic eye saccades!
            eyePivot = new GameObject(name + "_BallPivot").transform;
            eyePivot.SetParent(socket, false);

            var irisRim = AddMeshPart(name + "_Rim", eyePivot, _sphereHiMesh, irisRimMat, list);
            irisRim.transform.localScale = new Vector3(0.108f, 0.114f, 0.082f);

            var eye = AddMeshPart(name, eyePivot, _sphereHiMesh, eyeMat, list);
            eye.transform.localPosition = new Vector3(0f, 0f, 0.008f);
            eye.transform.localScale = new Vector3(0.096f, 0.102f, 0.078f);

            var glint1 = AddMeshPart(name + "_Glint1", eye.transform, _sphereHiMesh, glintMat, list);
            glint1.transform.localPosition = new Vector3(-side * 0.14f, 0.19f, 0.43f);
            glint1.transform.localScale = new Vector3(0.28f, 0.28f, 0.20f);

            var glint2 = AddMeshPart(name + "_Glint2", eye.transform, _sphereHiMesh, glintMat, list);
            glint2.transform.localPosition = new Vector3(side * 0.16f, -0.15f, 0.44f);
            glint2.transform.localScale = new Vector3(0.13f, 0.13f, 0.12f);

            // Soft lower eyelid crescent so the eye nestles naturally in its socket!
            var lowerRim = AddMeshPart(name + "_LowerRim", socket, _sphereHiMesh, eyelidMat, list);
            lowerRim.transform.localPosition = new Vector3(0f, -0.044f, 0.014f);
            lowerRim.transform.localScale = new Vector3(0.106f, 0.032f, 0.068f);

            // Real curved upper eyelid shell that rotates down over the eyeball to blink & squint!
            eyelidPivot = new GameObject(name + "_EyelidPivot").transform;
            eyelidPivot.SetParent(socket, false);
            eyelidPivot.localRotation = Quaternion.Euler(-80f, 0f, 0f); // Open! (+58 = cleanly closed!)
            var lid = AddMeshPart(name + "_Eyelid", eyelidPivot, _eyelidMesh, eyelidMat, list);
            lid.transform.localScale = new Vector3(0.122f, 0.128f, 0.108f);
        }

        private static void AddWhiskerFollicleDots(Transform muzzlePad, float side, Material dotMat, List<Renderer> list)
        {
            // Authentic tiny dark whisker pores on the muzzle cheeks!
            Vector3[] offsets =
            {
                new Vector3(side * 0.025f, 0.018f, 0.066f),
                new Vector3(side * 0.052f, 0.012f, 0.054f),
                new Vector3(side * 0.022f, -0.008f, 0.068f),
                new Vector3(side * 0.050f, -0.014f, 0.055f)
            };
            for (int i = 0; i < offsets.Length; i++)
            {
                var dot = AddMeshPart($"Follicle_{i}", muzzlePad, _sphereHiMesh, dotMat, list);
                dot.transform.localPosition = offsets[i];
                dot.transform.localScale = new Vector3(0.013f, 0.013f, 0.008f);
            }
        }

        private static Transform BuildWhiskerBundle(string name, Transform parent, float side, Material whiskerMat, List<Renderer> list)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = new Vector3(side * 0.105f, 0.052f, 0.242f);

            for (int w = 0; w < 6; w++)
            {
                int row = w / 3;
                int col = w % 3;
                var whisk = AddMeshPart($"{name}_{w}", pivot, _cylinderMesh, whiskerMat, list);
                float yOff = (row - 0.5f) * 0.030f - col * 0.008f;
                float zOff = -col * 0.014f;
                float len = 0.175f + col * 0.024f;
                whisk.transform.localPosition = new Vector3(side * (len * 0.45f), yOff, zOff);
                whisk.transform.localRotation = Quaternion.Euler(10f - row * 12f, side * (-14f - col * 8f), side * (86f + col * 6f));
                whisk.transform.localScale = new Vector3(0.0065f, len, 0.0065f);
            }
            return pivot;
        }

        private static void AddFlipperClaws(Transform pivot, bool isRight, Material clawMat, List<Renderer> list)
        {
            float s = isRight ? 1f : -1f;
            for (int c = 0; c < 4; c++)
            {
                var claw = AddMeshPart($"Claw_{c}", pivot, _sphereHiMesh, clawMat, list);
                float zOff = -0.055f + c * 0.038f;
                claw.transform.localPosition = new Vector3(s * 0.35f, -0.025f, zOff + 0.04f);
                claw.transform.localScale = new Vector3(0.045f, 0.015f, 0.016f);
            }
        }

        private static Transform BuildWheel(string name, Transform parent, Vector3 pos, Material tireMat, Material rimMat, Material accentMat, List<Renderer> list)
        {
            var wheelPivot = new GameObject(name).transform;
            wheelPivot.SetParent(parent, false);
            wheelPivot.localPosition = pos;

            var tire = AddMeshPart(name + "_Tire", wheelPivot, _cylinderMesh, tireMat, list);
            tire.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            tire.transform.localScale = new Vector3(0.27f, 0.095f, 0.27f);

            var hub = AddMeshPart(name + "_Hub", wheelPivot, _cylinderMesh, rimMat, list);
            hub.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            hub.transform.localScale = new Vector3(0.175f, 0.102f, 0.175f);

            for (int s = 0; s < 5; s++)
            {
                float ang = s * (360f / 5f);
                var spoke = AddMeshPart($"{name}_Spoke{s}", wheelPivot, _sphereHiMesh, accentMat, list);
                spoke.transform.localRotation = Quaternion.Euler(ang, 0f, 0f);
                spoke.transform.localPosition = Quaternion.Euler(ang, 0f, 0f) * new Vector3(0f, 0.052f, 0f);
                spoke.transform.localScale = new Vector3(0.112f, 0.095f, 0.024f);
            }

            return wheelPivot;
        }

        private static GameObject AddMeshPart(string name, Transform parent, Mesh mesh, Material mat, List<Renderer> list)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            list.Add(mr);
            return go;
        }

        // ===================== PROCEDURAL ORGANIC 3D MESHES =====================

        // Curved spherical dome covering the upper half of the eyeball for smooth eyelids!
        private static Mesh BuildUpperEyelidMesh()
        {
            int rings = 8;
            int segs = 16;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            for (int i = 0; i <= rings; i++)
            {
                float v = (float)i / rings;
                // Covers from phi = 0 (equator) to phi = +PI/2 (top pole)
                float phi = v * Mathf.PI * 0.52f;
                float cp = Mathf.Cos(phi);
                float sp = Mathf.Sin(phi);
                for (int j = 0; j <= segs; j++)
                {
                    float u = (float)j / segs;
                    float th = (u - 0.5f) * Mathf.PI * 1.15f; // Front hemisphere facing +Z
                    verts.Add(new Vector3(Mathf.Sin(th) * cp * 0.5f, sp * 0.5f, Mathf.Cos(th) * cp * 0.5f));
                    uvs.Add(new Vector2(u, v));
                }
            }

            int stride = segs + 1;
            for (int i = 0; i < rings; i++)
            {
                for (int j = 0; j < segs; j++)
                {
                    int a = i * stride + j;
                    int b = (i + 1) * stride + j;
                    int c = (i + 1) * stride + j + 1;
                    int d = i * stride + j + 1;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(a); tris.Add(d); tris.Add(c);
                }
            }
            return FinishMesh("EyelidMesh", verts, uvs, tris);
        }

        private static Mesh BuildSealTorsoMesh()
        {
            int rings = 36;
            int segs = 36;
            var verts = new List<Vector3>((rings + 1) * (segs + 1));
            var uvs = new List<Vector2>((rings + 1) * (segs + 1));
            var tris = new List<int>(rings * segs * 6);

            for (int i = 0; i <= rings; i++)
            {
                float v = (float)i / rings;
                float y = (v - 0.5f) * 1.12f;

                float baseR;
                if (v < 0.08f)
                {
                    float t = v / 0.08f;
                    baseR = Mathf.Lerp(0.05f, 0.21f, Mathf.Sin(t * Mathf.PI * 0.5f));
                }
                else if (v < 0.55f)
                {
                    float t = (v - 0.08f) / 0.47f;
                    baseR = 0.21f + 0.145f * Mathf.Sin(t * Mathf.PI * 0.65f);
                }
                else
                {
                    float t = (v - 0.55f) / 0.45f;
                    float bellyPeak = 0.21f + 0.145f * Mathf.Sin(0.65f * Mathf.PI);
                    baseR = Mathf.Lerp(bellyPeak, 0.195f, t * t * (3f - 2f * t));
                    baseR += 0.018f * Mathf.Sin(t * Mathf.PI * 2f) * (1f - t);
                }
                if (v > 0.96f)
                {
                    float cap = (v - 0.96f) / 0.04f;
                    baseR *= Mathf.Cos(cap * Mathf.PI * 0.48f);
                }

                float zOffset = 0.055f * Mathf.Sin(v * Mathf.PI);
                float xScale = 1.06f;
                float zScale = 0.98f;

                for (int j = 0; j <= segs; j++)
                {
                    float u = (float)j / segs;
                    float theta = u * Mathf.PI * 2f;
                    float sinT = Mathf.Sin(theta);
                    float cosT = Mathf.Cos(theta);

                    float frontBulge = cosT > 0 ? (1f + 0.10f * cosT * Mathf.Sin(v * Mathf.PI)) : 1f;
                    float x = sinT * baseR * xScale;
                    float z = cosT * baseR * zScale * frontBulge + zOffset;

                    verts.Add(new Vector3(x, y, z));
                    uvs.Add(new Vector2(u, v));
                }
            }

            int stride = segs + 1;
            for (int i = 0; i < rings; i++)
            {
                for (int j = 0; j < segs; j++)
                {
                    int a = i * stride + j;
                    int b = (i + 1) * stride + j;
                    int c = (i + 1) * stride + j + 1;
                    int d = i * stride + j + 1;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(a); tris.Add(d); tris.Add(c);
                }
            }

            return FinishMesh("SealTorsoMesh", verts, uvs, tris);
        }

        private static Mesh BuildSealHeadMesh()
        {
            int rings = 24;
            int segs = 28;
            var verts = new List<Vector3>((rings + 1) * (segs + 1));
            var uvs = new List<Vector2>((rings + 1) * (segs + 1));
            var tris = new List<int>(rings * segs * 6);

            for (int i = 0; i <= rings; i++)
            {
                float v = (float)i / rings;
                float phi = (v - 0.5f) * Mathf.PI;
                float cosP = Mathf.Cos(phi);
                float sinP = Mathf.Sin(phi);

                for (int j = 0; j <= segs; j++)
                {
                    float u = (float)j / segs;
                    float theta = u * Mathf.PI * 2f;
                    float sinT = Mathf.Sin(theta);
                    float cosT = Mathf.Cos(theta);

                    float cheekFactor = 1f + 0.13f * Mathf.Clamp01(-sinP);
                    float snoutPush = (cosT > 0.2f && Mathf.Abs(sinP + 0.12f) < 0.6f)
                        ? 0.048f * Mathf.Pow(Mathf.Clamp01(cosT), 2f)
                        : 0f;

                    float x = sinT * cosP * 0.248f * cheekFactor;
                    float y = sinP * 0.218f;
                    float z = cosT * cosP * 0.248f + snoutPush;

                    verts.Add(new Vector3(x, y, z));
                    uvs.Add(new Vector2(u, v));
                }
            }

            int stride = segs + 1;
            for (int i = 0; i < rings; i++)
            {
                for (int j = 0; j < segs; j++)
                {
                    int a = i * stride + j;
                    int b = (i + 1) * stride + j;
                    int c = (i + 1) * stride + j + 1;
                    int d = i * stride + j + 1;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(a); tris.Add(d); tris.Add(c);
                }
            }

            return FinishMesh("SealHeadMesh", verts, uvs, tris);
        }

        private static Mesh BuildFlipperMesh(bool isRight, bool isHind)
        {
            int lenSegs = 14;
            int radSegs = 14;
            var verts = new List<Vector3>((lenSegs + 1) * (radSegs + 1));
            var uvs = new List<Vector2>((lenSegs + 1) * (radSegs + 1));
            var tris = new List<int>(lenSegs * radSegs * 6);

            float side = isRight ? 1f : -1f;
            float totalLen = isHind ? 0.34f : 0.40f;

            for (int i = 0; i <= lenSegs; i++)
            {
                float t = (float)i / lenSegs;
                float chord = isHind
                    ? (0.075f + 0.115f * Mathf.Sin(Mathf.Pow(t, 0.72f) * Mathf.PI * 0.88f))
                    : (0.072f + 0.088f * Mathf.Sin(Mathf.Pow(t, 0.68f) * Mathf.PI * 0.90f));
                float thick = (isHind ? 0.036f : 0.046f) * (1f - 0.65f * t) * Mathf.Sin(Mathf.Clamp01(t * 5f + 0.2f) * Mathf.PI * 0.5f);
                if (t > 0.92f)
                {
                    float tipCap = (1f - t) / 0.08f;
                    chord *= Mathf.Sqrt(Mathf.Max(0.01f, tipCap));
                    thick *= Mathf.Sqrt(Mathf.Max(0.01f, tipCap));
                }

                for (int j = 0; j <= radSegs; j++)
                {
                    float u = (float)j / radSegs;
                    float ang = u * Mathf.PI * 2f;
                    float ca = Mathf.Cos(ang);
                    float sa = Mathf.Sin(ang);

                    Vector3 p;
                    if (!isHind)
                    {
                        float x = side * (t * totalLen);
                        float y = sa * thick - 0.065f * t * t; // Natural curved droop!
                        float z = ca * chord + 0.065f * Mathf.Sin(t * Mathf.PI);
                        p = new Vector3(x, y, z);
                    }
                    else
                    {
                        float z = -0.09f + t * totalLen;
                        float x = side * (0.03f * t) + ca * chord * 0.82f;
                        float y = sa * thick + 0.018f;
                        p = new Vector3(x, y, z);
                    }

                    verts.Add(p);
                    uvs.Add(new Vector2(t, u));
                }
            }

            int stride = radSegs + 1;
            for (int i = 0; i < lenSegs; i++)
            {
                for (int j = 0; j < radSegs; j++)
                {
                    int a = i * stride + j;
                    int b = (i + 1) * stride + j;
                    int c = (i + 1) * stride + j + 1;
                    int d = i * stride + j + 1;
                    if (!isHind && isRight)
                    {
                        tris.Add(a); tris.Add(b); tris.Add(c);
                        tris.Add(a); tris.Add(c); tris.Add(d);
                    }
                    else
                    {
                        tris.Add(a); tris.Add(c); tris.Add(b);
                        tris.Add(a); tris.Add(d); tris.Add(c);
                    }
                }
            }

            return FinishMesh(isHind ? "HindFlipperMesh" : "FrontFlipperMesh", verts, uvs, tris);
        }

        private static Mesh BuildNoseMesh()
        {
            var m = BuildEllipsoidMesh(12, 12, 0.046f, 0.034f, 0.036f);
            var verts = m.vertices;
            var outV = new Vector3[verts.Length];
            for (int i = 0; i < verts.Length; i++)
            {
                var p = verts[i];
                if (p.y < 0) p.x *= (1f + p.y * 10f);
                outV[i] = p;
            }
            m.vertices = new Il2CppStructArray<Vector3>(outV);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static Mesh BuildHoverboardDeckMesh()
        {
            int rings = 14;
            int segs = 20;
            var verts = new List<Vector3>((rings + 1) * (segs + 1));
            var uvs = new List<Vector2>((rings + 1) * (segs + 1));
            var tris = new List<int>(rings * segs * 6);

            for (int i = 0; i <= rings; i++)
            {
                float v = (float)i / rings;
                float phi = (v - 0.5f) * Mathf.PI;
                float sinP = Mathf.Sin(phi);
                float cosP = Mathf.Cos(phi);
                float sy = Mathf.Sign(sinP) * Mathf.Pow(Mathf.Abs(sinP), 0.55f) * 0.056f;
                float rMul = Mathf.Pow(Mathf.Max(0.001f, cosP), 0.55f);

                for (int j = 0; j <= segs; j++)
                {
                    float u = (float)j / segs;
                    float theta = u * Mathf.PI * 2f;
                    float x = Mathf.Cos(theta) * rMul * 0.165f;
                    float flare = 1f + 0.16f * Mathf.Clamp01(-x / 0.165f);
                    float z = Mathf.Sin(theta) * rMul * 0.145f * flare;
                    verts.Add(new Vector3(x, sy, z));
                    uvs.Add(new Vector2(u, v));
                }
            }

            int stride = segs + 1;
            for (int i = 0; i < rings; i++)
            {
                for (int j = 0; j < segs; j++)
                {
                    int a = i * stride + j;
                    int b = (i + 1) * stride + j;
                    int c = (i + 1) * stride + j + 1;
                    int d = i * stride + j + 1;
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(a); tris.Add(c); tris.Add(d);
                }
            }

            return FinishMesh("HoverboardDeckMesh", verts, uvs, tris);
        }

        private static Mesh BuildEllipsoidMesh(int segs, int rings, float rx, float ry, float rz)
        {
            var verts = new List<Vector3>((rings + 1) * (segs + 1));
            var uvs = new List<Vector2>((rings + 1) * (segs + 1));
            var tris = new List<int>(rings * segs * 6);

            for (int i = 0; i <= rings; i++)
            {
                float v = (float)i / rings;
                float phi = (v - 0.5f) * Mathf.PI;
                float cp = Mathf.Cos(phi);
                float sp = Mathf.Sin(phi);
                for (int j = 0; j <= segs; j++)
                {
                    float u = (float)j / segs;
                    float th = u * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Sin(th) * cp * rx, sp * ry, Mathf.Cos(th) * cp * rz));
                    uvs.Add(new Vector2(u, v));
                }
            }

            int stride = segs + 1;
            for (int i = 0; i < rings; i++)
            {
                for (int j = 0; j < segs; j++)
                {
                    int a = i * stride + j;
                    int b = (i + 1) * stride + j;
                    int c = (i + 1) * stride + j + 1;
                    int d = i * stride + j + 1;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(a); tris.Add(d); tris.Add(c);
                }
            }

            return FinishMesh("EllipsoidMesh", verts, uvs, tris);
        }

        private static Mesh BuildCylinderMesh(int segs, float r, float h)
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            float halfH = h * 0.5f;

            for (int i = 0; i <= 1; i++)
            {
                float y = i == 0 ? -halfH : halfH;
                for (int j = 0; j <= segs; j++)
                {
                    float u = (float)j / segs;
                    float th = u * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(th) * r, y, Mathf.Sin(th) * r));
                    uvs.Add(new Vector2(u, i));
                }
            }
            int stride = segs + 1;
            for (int j = 0; j < segs; j++)
            {
                int a = j;
                int b = stride + j;
                int c = stride + j + 1;
                int d = j + 1;
                tris.Add(a); tris.Add(b); tris.Add(c);
                tris.Add(a); tris.Add(c); tris.Add(d);
            }

            for (int cap = 0; cap < 2; cap++)
            {
                float y = cap == 0 ? halfH : -halfH;
                int centerIdx = verts.Count;
                verts.Add(new Vector3(0f, y, 0f));
                uvs.Add(new Vector2(0.5f, 0.5f));
                int ringStart = verts.Count;
                for (int j = 0; j <= segs; j++)
                {
                    float u = (float)j / segs;
                    float th = u * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(th) * r, y, Mathf.Sin(th) * r));
                    uvs.Add(new Vector2(0.5f + 0.5f * Mathf.Cos(th), 0.5f + 0.5f * Mathf.Sin(th)));
                }
                for (int j = 0; j < segs; j++)
                {
                    if (cap == 0)
                    {
                        tris.Add(centerIdx); tris.Add(ringStart + j + 1); tris.Add(ringStart + j);
                    }
                    else
                    {
                        tris.Add(centerIdx); tris.Add(ringStart + j); tris.Add(ringStart + j + 1);
                    }
                }
            }

            return FinishMesh("CylinderMesh", verts, uvs, tris);
        }

        // 3D 5-pointed spiky comic impact star facing +/-Z!
        private static Mesh BuildComicStarMesh(int points, float outerR, float innerR, float depth)
        {
            int ringVerts = points * 2;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            int frontCenter = 0;
            verts.Add(new Vector3(0f, 0f, depth));
            uvs.Add(new Vector2(0.5f, 0.5f));

            int backCenter = 1;
            verts.Add(new Vector3(0f, 0f, -depth));
            uvs.Add(new Vector2(0.5f, 0.5f));

            int ringStart = 2;
            for (int i = 0; i < ringVerts; i++)
            {
                float ang = (i * Mathf.PI) / points;
                float r = (i % 2 == 0) ? outerR : innerR;
                float x = Mathf.Sin(ang) * r;
                float y = Mathf.Cos(ang) * r;
                verts.Add(new Vector3(x, y, 0f));
                uvs.Add(new Vector2(0.5f + x, 0.5f + y));
            }

            for (int i = 0; i < ringVerts; i++)
            {
                int a = ringStart + i;
                int b = ringStart + ((i + 1) % ringVerts);
                // Front face (+Z normal in Unity left-handed coords: clockwise viewed from +Z -> frontCenter, b, a)
                tris.Add(frontCenter); tris.Add(b); tris.Add(a);
                // Back face (-Z normal)
                tris.Add(backCenter); tris.Add(a); tris.Add(b);
            }

            return FinishMesh("ComicStarMesh", verts, uvs, tris);
        }

        // 3D Torus / Shockwave Ring in XY plane facing +Z!
        private static Mesh BuildShockwaveRingMesh(int segs, float majorR, float minorR)
        {
            int tubeSegs = 10;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            for (int i = 0; i <= segs; i++)
            {
                float u = (float)i / segs;
                float theta = u * Mathf.PI * 2f;
                float ct = Mathf.Cos(theta);
                float st = Mathf.Sin(theta);
                for (int j = 0; j <= tubeSegs; j++)
                {
                    float v = (float)j / tubeSegs;
                    float phi = v * Mathf.PI * 2f;
                    float cp = Mathf.Cos(phi);
                    float sp = Mathf.Sin(phi);
                    float r = majorR + minorR * cp;
                    verts.Add(new Vector3(ct * r, st * r, sp * minorR));
                    uvs.Add(new Vector2(u, v));
                }
            }

            int stride = tubeSegs + 1;
            for (int i = 0; i < segs; i++)
            {
                for (int j = 0; j < tubeSegs; j++)
                {
                    int a = i * stride + j;
                    int b = (i + 1) * stride + j;
                    int c = (i + 1) * stride + j + 1;
                    int d = i * stride + j + 1;
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(a); tris.Add(c); tris.Add(d);
                }
            }
            return FinishMesh("ShockwaveRingMesh", verts, uvs, tris);
        }

        private static Mesh FinishMesh(string name, List<Vector3> verts, List<Vector2> uvs, List<int> tris)
        {
            var m = new Mesh();
            m.name = name;
            m.hideFlags = HideFlags.DontUnloadUnusedAsset;
            m.vertices = new Il2CppStructArray<Vector3>(verts.ToArray());
            m.uv = new Il2CppStructArray<Vector2>(uvs.ToArray());
            m.triangles = new Il2CppStructArray<int>(tris.ToArray());
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        // ===================== PROCEDURAL ORGANIC FUR + BAKED AO TEXTURE =====================
        private static Texture2D BuildSealFurTexture()
        {
            const int W = 512, H = 512;
            var pixels = new Color32[W * H];
            var rng = new System.Random(2027);

            int spotCount = 170;
            float[] sx = new float[spotCount];
            float[] sy = new float[spotCount];
            float[] sr = new float[spotCount];
            bool[] isRing = new bool[spotCount];
            for (int k = 0; k < spotCount; k++)
            {
                sx[k] = (float)rng.NextDouble();
                sy[k] = (float)rng.NextDouble();
                sr[k] = 0.011f + (float)rng.NextDouble() * 0.028f;
                isRing[k] = rng.NextDouble() < 0.42;
            }

            // Rich, natural warm harbor-seal fur with sculptural contrast!
            Color backCol = new Color(0.36f, 0.34f, 0.33f);
            Color sideCol = new Color(0.60f, 0.57f, 0.53f);
            Color bellyCol = new Color(0.88f, 0.83f, 0.76f);
            Color spotDark = new Color(0.14f, 0.13f, 0.13f);
            Color ringLight = new Color(0.84f, 0.80f, 0.75f);

            for (int y = 0; y < H; y++)
            {
                float v = (float)y / H;
                for (int x = 0; x < W; x++)
                {
                    float u = (float)x / W;
                    float frontness = Mathf.Cos(u * Mathf.PI * 2f) * 0.5f + 0.5f;
                    Color c = frontness < 0.5f
                        ? Color.Lerp(backCol, sideCol, frontness * 2f)
                        : Color.Lerp(sideCol, bellyCol, Mathf.SmoothStep(0f, 1f, (frontness - 0.5f) * 2f));

                    // Baked soft ambient occlusion under belly bottom & neck crease for 3D depth!
                    float aoBottom = Mathf.Lerp(0.72f, 1.0f, Mathf.SmoothStep(0f, 0.25f, v));
                    float aoNeckCrease = 1f - 0.16f * Mathf.Exp(-Mathf.Pow((v - 0.82f) * 14f, 2f));
                    c *= aoBottom * aoNeckCrease;

                    // Fine directional fur strokes (short vertical hair texture!)
                    int hx = x / 1;
                    int hy = y / 3;
                    float hair = (float)((((hx * 374761393 + hy * 668265263) ^ (hx * hy * 13)) & 255) / 255.0 - 0.5) * 0.075f;
                    c.r += hair; c.g += hair * 0.96f; c.b += hair * 0.90f;

                    // Crisp harbor seal spots & rings (more on back/sides, subtle freckles on belly!)
                    float spotStrength = Mathf.Lerp(1.0f, 0.38f, Mathf.SmoothStep(0.45f, 0.90f, frontness));
                    for (int k = 0; k < spotCount; k++)
                    {
                        float dx = u - sx[k];
                        if (dx > 0.5f) dx -= 1f;
                        if (dx < -0.5f) dx += 1f;
                        float dy = v - sy[k];
                        float d2 = dx * dx + dy * dy;
                        float r = sr[k];
                        if (d2 < r * r * 1.45f)
                        {
                            float d = Mathf.Sqrt(d2) / r;
                            if (isRing[k])
                            {
                                float ring = Mathf.Exp(-Mathf.Pow((d - 0.76f) * 4.8f, 2f));
                                c = Color.Lerp(c, ringLight, ring * 0.42f * spotStrength);
                                if (d < 0.62f)
                                    c = Color.Lerp(c, spotDark, (1f - d / 0.62f) * 0.68f * spotStrength);
                            }
                            else if (d < 1f)
                            {
                                float alpha = (1f - d * d) * 0.72f * spotStrength;
                                c = Color.Lerp(c, spotDark, alpha);
                            }
                        }
                    }

                    c.r = Mathf.Clamp01(c.r);
                    c.g = Mathf.Clamp01(c.g);
                    c.b = Mathf.Clamp01(c.b);
                    pixels[y * W + x] = (Color32)c;
                }
            }

            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true);
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.SetPixels32(new Il2CppStructArray<Color32>(pixels));
            tex.Apply(true);
            return tex;
        }

        // Snowy-cream soft harp-seal pup ("белёк") plush fleece texture with subtle quilted fluff!
        private static Texture2D BuildPlushSealTexture()
        {
            const int W = 256, H = 256;
            var pixels = new Color32[W * H];
            for (int y = 0; y < H; y++)
            {
                float v = (float)y / H;
                float shade = Mathf.Lerp(0.88f, 1.0f, Mathf.SmoothStep(0f, 0.35f, v));
                for (int x = 0; x < W; x++)
                {
                    // Soft plush microfiber fuzz pattern
                    int fx = x / 2;
                    int fy = y / 2;
                    float fuzz = (float)((((fx * 374761393 + fy * 668265263) ^ (fx * fy * 31)) & 255) / 255.0 - 0.5) * 0.055f;
                    // Very subtle baby-seal grey-beige dorsal tint near back
                    float u = (float)x / W;
                    float frontness = Mathf.Cos(u * Mathf.PI * 2f) * 0.5f + 0.5f;
                    float backTint = Mathf.Lerp(0.92f, 1.0f, frontness);

                    float r = Mathf.Clamp01(0.96f * shade * backTint + fuzz);
                    float g = Mathf.Clamp01(0.94f * shade * backTint + fuzz * 0.96f);
                    float b = Mathf.Clamp01(0.90f * shade * backTint + fuzz * 0.92f);
                    pixels[y * W + x] = (Color32)new Color(r, g, b, 1f);
                }
            }
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true);
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.SetPixels32(new Il2CppStructArray<Color32>(pixels));
            tex.Apply(true);
            return tex;
        }

        // Dedicated soft warm cream fur texture for the jiggling belly bulge & muzzle cheeks (no harsh back-seam!)
        private static Texture2D BuildBellyCreamTexture()
        {
            const int W = 256, H = 256;
            var pixels = new Color32[W * H];
            for (int y = 0; y < H; y++)
            {
                float v = (float)y / H;
                float shade = Mathf.Lerp(0.80f, 1.0f, Mathf.SmoothStep(0f, 0.45f, v));
                for (int x = 0; x < W; x++)
                {
                    int hx = x;
                    int hy = y / 3;
                    float hair = (float)((((hx * 374761393 + hy * 668265263) ^ (hx * hy * 17)) & 255) / 255.0 - 0.5) * 0.07f;
                    float r = Mathf.Clamp01(0.80f * shade + hair);
                    float g = Mathf.Clamp01(0.74f * shade + hair * 0.95f);
                    float b = Mathf.Clamp01(0.66f * shade + hair * 0.90f);
                    pixels[y * W + x] = (Color32)new Color(r, g, b, 1f);
                }
            }
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true);
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.SetPixels32(new Il2CppStructArray<Color32>(pixels));
            tex.Apply(true);
            return tex;
        }

        // Procedural tangent-space fur normal map so directional lights reveal velvety seal hair!
        private static Texture2D BuildSealFurNormalMap()
        {
            const int W = 256, H = 256;
            var hMap = new float[W * H];
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    int hx = x;
                    int hy = y / 4; // Fine vertical fur tufts
                    float n1 = (float)((((hx * 374761393 + hy * 668265263) ^ (hx * hy * 13)) & 255) / 255.0);
                    float n2 = (float)(((((hx / 2) * 1274126177 + (hy / 2) * 265443576) ^ (x + y)) & 255) / 255.0);
                    hMap[y * W + x] = n1 * 0.65f + n2 * 0.35f;
                }
            }
            var pixels = new Color32[W * H];
            for (int y = 0; y < H; y++)
            {
                int ym = (y - 1 + H) % H;
                int yp = (y + 1) % H;
                for (int x = 0; x < W; x++)
                {
                    int xm = (x - 1 + W) % W;
                    int xp = (x + 1) % W;
                    float dx = (hMap[y * W + xp] - hMap[y * W + xm]) * 1.4f;
                    float dy = (hMap[yp * W + x] - hMap[ym * W + x]) * 0.7f;
                    Vector3 n = new Vector3(-dx, -dy, 1f).normalized;
                    byte nr = (byte)Mathf.Clamp((n.x * 0.5f + 0.5f) * 255f, 0f, 255f);
                    byte ng = (byte)Mathf.Clamp((n.y * 0.5f + 0.5f) * 255f, 0f, 255f);
                    byte nb = (byte)Mathf.Clamp((n.z * 0.5f + 0.5f) * 255f, 0f, 255f);
                    pixels[y * W + x] = new Color32(nr, ng, nb, 255);
                }
            }
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true, true);
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.SetPixels32(new Il2CppStructArray<Color32>(pixels));
            tex.Apply(true);
            return tex;
        }

        private static Texture2D BuildTireTexture()
        {
            const int W = 128, H = 128;
            var pixels = new Color32[W * H];
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    bool groove = ((x + (y / 8) * 6) % 16 < 4) || (y % 16 < 3);
                    byte v = (byte)(groove ? 28 : 58);
                    pixels[y * W + x] = new Color32(v, v, (byte)(v + 4), 255);
                }
            }
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true);
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            tex.SetPixels32(new Il2CppStructArray<Color32>(pixels));
            tex.Apply(true);
            return tex;
        }

        private static Texture2D BuildGripPadTexture()
        {
            const int W = 128, H = 128;
            var pixels = new Color32[W * H];
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    bool rib = (y % 8 < 4);
                    byte v = (byte)(rib ? 32 : 66);
                    pixels[y * W + x] = new Color32(v, v, (byte)(v + 5), 255);
                }
            }
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true);
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            tex.SetPixels32(new Il2CppStructArray<Color32>(pixels));
            tex.Apply(true);
            return tex;
        }
    }
}
