using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace GrannyLegacySealMod.Android
{
    public class SealVisualParts
    {
        public GameObject SealRoot;          // Parented to Granny root (moves with Granny)
        public Transform BodyPivot;          // Tilts for riding vs lying flat on belly for crawling
        public Transform TorsoTransform;     // Squashes & stretches during seal belly-hop crawl
        public Transform HeadPivot;          // Tracks player & nods
        public Transform JawPivot;           // Opens when barking / jumpscaring
        public Transform BrowLeft;           // Angry chase eyebrows!
        public Transform BrowRight;
        public Transform LeftFlipperPivot;   // Front left flipper
        public Transform RightFlipperPivot;  // Front right flipper
        public Transform LeftHindPivot;      // Rear left flipper (stands on hoverboard!)
        public Transform RightHindPivot;     // Rear right flipper (stands on hoverboard!)
        public Transform TailPivot;

        // Hoverboard is an independent world-space GameObject so it can be THROWN ahead of stairs!
        public GameObject HoverboardRoot;
        public Transform HoverboardVisual;   // Tilts/spins independently
        public Transform WheelLeft;
        public Transform WheelRight;
        public Light HoverLight;
        public Material HeadlightMat;
        public Material UnderGlowMat;
        public Material BatteryLedMat;

        public List<Renderer> AllSealRenderers = new List<Renderer>();
        public List<Renderer> AllBoardRenderers = new List<Renderer>();
    }

    public static class SealModelBuilder
    {
        private static Texture2D _sealFurTex;
        private static Texture2D _tireTex;
        private static Texture2D _gripTex;
        private static Mesh _torsoMesh;
        private static Mesh _headMesh;
        private static Mesh _frontFlipperMeshL;
        private static Mesh _frontFlipperMeshR;
        private static Mesh _hindFlipperMeshL;
        private static Mesh _hindFlipperMeshR;
        private static Mesh _muzzleMesh;
        private static Mesh _noseMesh;
        private static Mesh _sphereHiMesh;
        private static Mesh _cylinderMesh;
        private static Mesh _deckHalfMesh;

        public static Shader FindLitShader(GameObject referenceHost)
        {
            // First try the shader used by Granny herself so it's 100% guaranteed to exist & match lighting!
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
                            if (sName.Contains("Standard") || sName.Contains("Diffuse") || sName.Contains("Lit"))
                                return r.sharedMaterial.shader;
                        }
                    }
                }
            }

            string[] candidates = { "Standard", "Legacy Shaders/Diffuse", "Mobile/Diffuse", "Universal Render Pipeline/Lit", "Sprites/Default" };
            foreach (var c in candidates)
            {
                var s = Shader.Find(c);
                if (s != null) return s;
            }
            return Shader.Find("Hidden/InternalErrorShader");
        }

        public static Shader FindUnlitShader(Shader fallbackLit)
        {
            string[] candidates = { "Unlit/Color", "Sprites/Default", "Legacy Shaders/Self-Illumin/Diffuse", "Standard" };
            foreach (var c in candidates)
            {
                var s = Shader.Find(c);
                if (s != null) return s;
            }
            return fallbackLit;
        }

        private static Material MakeLitMat(Shader litShader, Color col, Texture2D tex = null, float gloss = 0.45f, float metallic = 0.05f)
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
            // Prefer Standard with emission if available so bloom & glow look awesome
            var m = new Material(litShader != null ? litShader : unlitShader);
            m.color = col;
            if (m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", col * 2.8f);
            }
            return m;
        }

        private static void EnsureSharedAssets()
        {
            if (_sealFurTex == null) _sealFurTex = BuildSealFurTexture();
            if (_tireTex == null) _tireTex = BuildTireTexture();
            if (_gripTex == null) _gripTex = BuildGripPadTexture();

            if (_torsoMesh == null) _torsoMesh = BuildSealTorsoMesh();
            if (_headMesh == null) _headMesh = BuildSealHeadMesh();
            if (_frontFlipperMeshL == null) _frontFlipperMeshL = BuildFlipperMesh(false, false);
            if (_frontFlipperMeshR == null) _frontFlipperMeshR = BuildFlipperMesh(true, false);
            if (_hindFlipperMeshL == null) _hindFlipperMeshL = BuildFlipperMesh(false, true);
            if (_hindFlipperMeshR == null) _hindFlipperMeshR = BuildFlipperMesh(true, true);
            if (_muzzleMesh == null) _muzzleMesh = BuildEllipsoidMesh(16, 16, 0.095f, 0.072f, 0.085f);
            if (_noseMesh == null) _noseMesh = BuildNoseMesh();
            if (_sphereHiMesh == null) _sphereHiMesh = BuildEllipsoidMesh(18, 14, 0.5f, 0.5f, 0.5f);
            if (_cylinderMesh == null) _cylinderMesh = BuildCylinderMesh(24, 0.5f, 1.0f);
            if (_deckHalfMesh == null) _deckHalfMesh = BuildHoverboardDeckMesh();
        }

        public static SealVisualParts BuildSealAndHoverboard(GameObject grannyHost, string tagSuffix)
        {
            EnsureSharedAssets();

            Shader lit = FindLitShader(grannyHost);
            Shader unlit = FindUnlitShader(lit);

            var parts = new SealVisualParts();

            // Materials (warm natural spotted harbor-seal tones so Granny's cyan ambient lighting doesn't wash out the seal!)
            Material furMat = MakeLitMat(lit, new Color(0.92f, 0.90f, 0.87f), _sealFurTex, 0.32f, 0.0f);
            if (furMat.HasProperty("_EmissionColor"))
            {
                furMat.EnableKeyword("_EMISSION");
                furMat.SetColor("_EmissionColor", new Color(0.035f, 0.032f, 0.030f));
            }
            Material muzzleMat = MakeLitMat(lit, new Color(0.98f, 0.95f, 0.89f), null, 0.28f, 0.0f);
            if (muzzleMat.HasProperty("_EmissionColor"))
            {
                muzzleMat.EnableKeyword("_EMISSION");
                muzzleMat.SetColor("_EmissionColor", new Color(0.045f, 0.042f, 0.038f));
            }
            Material flipperMat = MakeLitMat(lit, new Color(0.28f, 0.30f, 0.34f), null, 0.50f, 0.02f);
            Material darkClawMat = MakeLitMat(lit, new Color(0.08f, 0.08f, 0.09f), null, 0.70f, 0.1f);
            Material eyeMat = MakeLitMat(lit, new Color(0.02f, 0.02f, 0.025f), null, 0.96f, 0.1f);
            Material glintMat = MakeGlowMat(unlit, lit, Color.white);
            Material noseMat = MakeLitMat(lit, new Color(0.05f, 0.045f, 0.055f), null, 0.92f, 0.08f);
            Material mouthInsideMat = MakeLitMat(lit, new Color(0.28f, 0.05f, 0.07f), null, 0.45f, 0f);
            Material tongueMat = MakeLitMat(lit, new Color(0.95f, 0.40f, 0.48f), null, 0.65f, 0f);
            Material whiskerMat = MakeLitMat(lit, new Color(0.98f, 0.97f, 0.94f), null, 0.4f, 0f);
            Material browMat = MakeLitMat(lit, new Color(0.12f, 0.13f, 0.16f), null, 0.3f, 0f);

            // Hoverboard materials (sleek neon red/black cyber hoverboard!)
            Material deckMat = MakeLitMat(lit, new Color(0.86f, 0.10f, 0.16f), null, 0.88f, 0.45f);
            Material trimMat = MakeLitMat(lit, new Color(0.12f, 0.13f, 0.16f), null, 0.75f, 0.65f);
            Material gripMat = MakeLitMat(lit, new Color(0.16f, 0.16f, 0.18f), _gripTex, 0.25f, 0.05f);
            Material tireMat = MakeLitMat(lit, new Color(0.14f, 0.14f, 0.16f), _tireTex, 0.30f, 0.05f);
            Material rimMat = MakeLitMat(lit, new Color(0.82f, 0.85f, 0.90f), null, 0.92f, 0.85f);
            Material headLightMat = MakeGlowMat(unlit, lit, new Color(0.15f, 0.88f, 1.0f));
            Material tailLightMat = MakeGlowMat(unlit, lit, new Color(1.0f, 0.12f, 0.15f));
            Material underGlowMat = MakeGlowMat(unlit, lit, new Color(0.1f, 0.82f, 1.0f));
            Material batteryLedMat = MakeGlowMat(unlit, lit, new Color(0.15f, 1.0f, 0.30f));

            parts.HeadlightMat = headLightMat;
            parts.UnderGlowMat = underGlowMat;
            parts.BatteryLedMat = batteryLedMat;

            // ===================== 1. SEAL HIERARCHY =====================
            var sealRoot = new GameObject("SealMod_SealRoot_" + tagSuffix);
            sealRoot.transform.SetParent(grannyHost.transform, false);
            sealRoot.transform.localPosition = Vector3.zero;
            sealRoot.transform.localRotation = Quaternion.identity;
            sealRoot.transform.localScale = Vector3.one;
            parts.SealRoot = sealRoot;

            // BodyPivot sits at bottom of seal (stands cleanly on top of hoverboard deck at y=0.25!)
            var bodyPivot = new GameObject("BodyPivot").transform;
            bodyPivot.SetParent(sealRoot.transform, false);
            bodyPivot.localPosition = new Vector3(0f, 0.25f, 0f);
            parts.BodyPivot = bodyPivot;

            // Torso (chubby standing seal torso, height ~1.05m from y=0.05 to y=1.10)
            var torsoObj = AddMeshPart("SealTorso", bodyPivot, _torsoMesh, furMat, parts.AllSealRenderers);
            torsoObj.transform.localPosition = new Vector3(0f, 0.56f, 0f);
            parts.TorsoTransform = torsoObj.transform;

            // HeadPivot (top of torso!)
            var headPivot = new GameObject("HeadPivot").transform;
            headPivot.SetParent(torsoObj.transform, false);
            headPivot.localPosition = new Vector3(0f, 0.49f, 0.04f);
            parts.HeadPivot = headPivot;

            var headObj = AddMeshPart("SealHead", headPivot, _headMesh, furMat, parts.AllSealRenderers);
            headObj.transform.localPosition = new Vector3(0f, 0.10f, 0.03f);

            // Chubby cream whisker pads (muzzle left & right)
            var muzzleL = AddMeshPart("MuzzleL", headPivot, _muzzleMesh, muzzleMat, parts.AllSealRenderers);
            muzzleL.transform.localPosition = new Vector3(-0.078f, 0.055f, 0.245f);
            muzzleL.transform.localRotation = Quaternion.Euler(8f, -18f, 10f);

            var muzzleR = AddMeshPart("MuzzleR", headPivot, _muzzleMesh, muzzleMat, parts.AllSealRenderers);
            muzzleR.transform.localPosition = new Vector3(0.078f, 0.055f, 0.245f);
            muzzleR.transform.localRotation = Quaternion.Euler(8f, 18f, -10f);

            // Cute shiny black heart-shaped nose (bold & unmistakable!)
            var nose = AddMeshPart("Nose", headPivot, _noseMesh, noseMat, parts.AllSealRenderers);
            nose.transform.localPosition = new Vector3(0f, 0.10f, 0.312f);
            nose.transform.localScale = new Vector3(1.25f, 1.25f, 1.25f);

            // Jaw & pink tongue (opens when barking / jumpscaring!)
            var jawPivot = new GameObject("JawPivot").transform;
            jawPivot.SetParent(headPivot, false);
            jawPivot.localPosition = new Vector3(0f, 0.015f, 0.18f);
            parts.JawPivot = jawPivot;

            var lowerChin = AddMeshPart("LowerChin", jawPivot, _sphereHiMesh, muzzleMat, parts.AllSealRenderers);
            lowerChin.transform.localPosition = new Vector3(0f, -0.025f, 0.055f);
            lowerChin.transform.localScale = new Vector3(0.14f, 0.075f, 0.13f);

            var mouthCav = AddMeshPart("MouthCavity", jawPivot, _sphereHiMesh, mouthInsideMat, parts.AllSealRenderers);
            mouthCav.transform.localPosition = new Vector3(0f, 0.005f, 0.065f);
            mouthCav.transform.localScale = new Vector3(0.115f, 0.05f, 0.10f);

            var tongue = AddMeshPart("Tongue", jawPivot, _sphereHiMesh, tongueMat, parts.AllSealRenderers);
            tongue.transform.localPosition = new Vector3(0f, -0.005f, 0.095f);
            tongue.transform.localScale = new Vector3(0.075f, 0.025f, 0.095f);

            // Big glossy adorable dark seal eyes sitting PROUDLY on the front surface of the head!
            BuildEye("EyeL", headPivot, new Vector3(-0.115f, 0.162f, 0.244f), -1f, eyeMat, glintMat, parts.AllSealRenderers);
            BuildEye("EyeR", headPivot, new Vector3(0.115f, 0.162f, 0.244f), 1f, eyeMat, glintMat, parts.AllSealRenderers);

            // Expressive eyebrows (tilt sharply down into angry chase eyebrows!)
            var browLPivot = new GameObject("BrowL").transform;
            browLPivot.SetParent(headPivot, false);
            browLPivot.localPosition = new Vector3(-0.115f, 0.238f, 0.242f);
            var browLMesh = AddMeshPart("BrowLMesh", browLPivot, _sphereHiMesh, browMat, parts.AllSealRenderers);
            browLMesh.transform.localScale = new Vector3(0.11f, 0.030f, 0.036f);
            parts.BrowLeft = browLPivot;

            var browRPivot = new GameObject("BrowR").transform;
            browRPivot.SetParent(headPivot, false);
            browRPivot.localPosition = new Vector3(0.115f, 0.238f, 0.242f);
            var browRMesh = AddMeshPart("BrowRMesh", browRPivot, _sphereHiMesh, browMat, parts.AllSealRenderers);
            browRMesh.transform.localScale = new Vector3(0.11f, 0.030f, 0.036f);
            parts.BrowRight = browRPivot;

            // 12 Whiskers (6 per side)
            for (int side = -1; side <= 1; side += 2)
            {
                for (int w = 0; w < 6; w++)
                {
                    int row = w / 3;
                    int col = w % 3;
                    var whisk = AddMeshPart($"Whisker_{side}_{w}", headPivot, _cylinderMesh, whiskerMat, parts.AllSealRenderers);
                    float yOff = 0.032f + row * 0.032f;
                    float zOff = 0.245f - col * 0.014f;
                    float len = 0.17f + col * 0.022f;
                    whisk.transform.localPosition = new Vector3(side * (0.115f + len * 0.42f), yOff - col * 0.008f, zOff);
                    whisk.transform.localRotation = Quaternion.Euler(8f - row * 12f, side * (-16f - col * 8f), side * (86f + col * 6f));
                    whisk.transform.localScale = new Vector3(0.0065f, len, 0.0065f);
                }
            }

            // Front Flippers (pivoted at shoulders so they balance on hoverboard & paddle on stairs!)
            var leftArmPivot = new GameObject("LeftFlipperPivot").transform;
            leftArmPivot.SetParent(torsoObj.transform, false);
            leftArmPivot.localPosition = new Vector3(-0.275f, 0.16f, 0.05f);
            AddMeshPart("LeftFlipper", leftArmPivot, _frontFlipperMeshL, flipperMat, parts.AllSealRenderers);
            AddFlipperClaws(leftArmPivot, false, darkClawMat, parts.AllSealRenderers);
            parts.LeftFlipperPivot = leftArmPivot;

            var rightArmPivot = new GameObject("RightFlipperPivot").transform;
            rightArmPivot.SetParent(torsoObj.transform, false);
            rightArmPivot.localPosition = new Vector3(0.275f, 0.16f, 0.05f);
            AddMeshPart("RightFlipper", rightArmPivot, _frontFlipperMeshR, flipperMat, parts.AllSealRenderers);
            AddFlipperClaws(rightArmPivot, true, darkClawMat, parts.AllSealRenderers);
            parts.RightFlipperPivot = rightArmPivot;

            // Rear Hind Flippers (planted right onto the two hoverboard footpads!)
            var leftHindPivot = new GameObject("LeftHindPivot").transform;
            leftHindPivot.SetParent(torsoObj.transform, false);
            leftHindPivot.localPosition = new Vector3(-0.18f, -0.52f, -0.02f);
            AddMeshPart("LeftHindFlipper", leftHindPivot, _hindFlipperMeshL, flipperMat, parts.AllSealRenderers);
            parts.LeftHindPivot = leftHindPivot;

            var rightHindPivot = new GameObject("RightHindPivot").transform;
            rightHindPivot.SetParent(torsoObj.transform, false);
            rightHindPivot.localPosition = new Vector3(0.18f, -0.52f, -0.02f);
            AddMeshPart("RightHindFlipper", rightHindPivot, _hindFlipperMeshR, flipperMat, parts.AllSealRenderers);
            parts.RightHindPivot = rightHindPivot;

            // Cute little stubby tail at the back
            var tailPivot = new GameObject("TailPivot").transform;
            tailPivot.SetParent(torsoObj.transform, false);
            tailPivot.localPosition = new Vector3(0f, -0.45f, -0.18f);
            var tailObj = AddMeshPart("TailStub", tailPivot, _sphereHiMesh, furMat, parts.AllSealRenderers);
            tailObj.transform.localScale = new Vector3(0.13f, 0.13f, 0.22f);
            tailObj.transform.localRotation = Quaternion.Euler(-22f, 0f, 0f);
            parts.TailPivot = tailPivot;

            // ===================== 2. HOVERBOARD HIERARCHY (WORLD OBJECT!) =====================
            var hbRoot = new GameObject("SealMod_Hoverboard_" + tagSuffix);
            hbRoot.transform.position = grannyHost.transform.position;
            hbRoot.transform.rotation = grannyHost.transform.rotation;
            parts.HoverboardRoot = hbRoot;

            // Hoverboard visual slightly widened & bold so wheels, fenders & headlights stand out clearly under seal!
            var hbVisual = new GameObject("HoverboardVisual").transform;
            hbVisual.SetParent(hbRoot.transform, false);
            hbVisual.localPosition = new Vector3(0f, 0.16f, 0f); // Center of wheels above floor!
            hbVisual.localScale = new Vector3(1.22f, 1.18f, 1.22f);
            parts.HoverboardVisual = hbVisual;

            // Left & Right sleek red hoverboard deck shells
            var deckL = AddMeshPart("DeckLeft", hbVisual, _deckHalfMesh, deckMat, parts.AllBoardRenderers);
            deckL.transform.localPosition = new Vector3(-0.18f, 0.01f, 0f);
            var deckR = AddMeshPart("DeckRight", hbVisual, _deckHalfMesh, deckMat, parts.AllBoardRenderers);
            deckR.transform.localPosition = new Vector3(0.18f, 0.01f, 0f);
            deckR.transform.localScale = new Vector3(-1f, 1f, 1f);

            // Center hinge axle + black rubber grip footpads
            var axle = AddMeshPart("CenterAxle", hbVisual, _cylinderMesh, trimMat, parts.AllBoardRenderers);
            axle.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            axle.transform.localScale = new Vector3(0.11f, 0.16f, 0.11f);

            var padL = AddMeshPart("FootPadL", hbVisual, _sphereHiMesh, gripMat, parts.AllBoardRenderers);
            padL.transform.localPosition = new Vector3(-0.18f, 0.056f, 0f);
            padL.transform.localScale = new Vector3(0.21f, 0.025f, 0.24f);

            var padR = AddMeshPart("FootPadR", hbVisual, _sphereHiMesh, gripMat, parts.AllBoardRenderers);
            padR.transform.localPosition = new Vector3(0.18f, 0.056f, 0f);
            padR.transform.localScale = new Vector3(0.21f, 0.025f, 0.24f);

            // Center glowing battery LED
            var led = AddMeshPart("BatteryLED", hbVisual, _sphereHiMesh, batteryLedMat, parts.AllBoardRenderers);
            led.transform.localPosition = new Vector3(0f, 0.062f, 0.02f);
            led.transform.localScale = new Vector3(0.06f, 0.016f, 0.03f);

            // Front dual neon LED headlights!
            var hlL = AddMeshPart("HeadlightL", hbVisual, _sphereHiMesh, headLightMat, parts.AllBoardRenderers);
            hlL.transform.localPosition = new Vector3(-0.17f, 0.01f, 0.145f);
            hlL.transform.localScale = new Vector3(0.13f, 0.042f, 0.045f);

            var hlR = AddMeshPart("HeadlightR", hbVisual, _sphereHiMesh, headLightMat, parts.AllBoardRenderers);
            hlR.transform.localPosition = new Vector3(0.17f, 0.01f, 0.145f);
            hlR.transform.localScale = new Vector3(0.13f, 0.042f, 0.045f);

            // Rear red brake lights
            var tlL = AddMeshPart("TaillightL", hbVisual, _sphereHiMesh, tailLightMat, parts.AllBoardRenderers);
            tlL.transform.localPosition = new Vector3(-0.17f, 0.01f, -0.142f);
            tlL.transform.localScale = new Vector3(0.10f, 0.030f, 0.035f);

            var tlR = AddMeshPart("TaillightR", hbVisual, _sphereHiMesh, tailLightMat, parts.AllBoardRenderers);
            tlR.transform.localPosition = new Vector3(0.17f, 0.01f, -0.142f);
            tlR.transform.localScale = new Vector3(0.10f, 0.030f, 0.035f);

            // Underglow strip
            var glowStrip = AddMeshPart("UnderGlow", hbVisual, _sphereHiMesh, underGlowMat, parts.AllBoardRenderers);
            glowStrip.transform.localPosition = new Vector3(0f, -0.045f, 0f);
            glowStrip.transform.localScale = new Vector3(0.46f, 0.018f, 0.14f);

            // Wheel Fenders (curved wheel arches over each wheel)
            var fendL = AddMeshPart("FenderL", hbVisual, _sphereHiMesh, deckMat, parts.AllBoardRenderers);
            fendL.transform.localPosition = new Vector3(-0.34f, 0.085f, 0f);
            fendL.transform.localScale = new Vector3(0.12f, 0.075f, 0.29f);

            var fendR = AddMeshPart("FenderR", hbVisual, _sphereHiMesh, deckMat, parts.AllBoardRenderers);
            fendR.transform.localPosition = new Vector3(0.34f, 0.085f, 0f);
            fendR.transform.localScale = new Vector3(0.12f, 0.075f, 0.29f);

            // Spinning Left & Right Wheels with 5 chrome spokes so rotation is super clear!
            parts.WheelLeft = BuildWheel("WheelL", hbVisual, new Vector3(-0.37f, 0f, 0f), tireMat, rimMat, headLightMat, parts.AllBoardRenderers);
            parts.WheelRight = BuildWheel("WheelR", hbVisual, new Vector3(0.37f, 0f, 0f), tireMat, rimMat, headLightMat, parts.AllBoardRenderers);

            // Soft dynamic headlight cast forward onto floor (placed slightly ahead so it lights the floor, not bleaching the belly!)
            var lightObj = new GameObject("HoverboardLight");
            lightObj.transform.SetParent(hbVisual, false);
            lightObj.transform.localPosition = new Vector3(0f, -0.02f, 0.65f);
            var light = lightObj.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(0.18f, 0.85f, 1.0f);
            light.intensity = 0.85f;
            light.range = 6.5f;
            parts.HoverLight = light;

            // Gentle warm neutral fill light slightly above & in front of seal's face so natural grey/cream spotted fur pops!
            var faceFillObj = new GameObject("SealFaceFillLight");
            faceFillObj.transform.SetParent(sealRoot.transform, false);
            faceFillObj.transform.localPosition = new Vector3(0.25f, 1.55f, 1.15f);
            var faceLight = faceFillObj.AddComponent<Light>();
            faceLight.type = LightType.Point;
            faceLight.color = new Color(1.0f, 0.94f, 0.86f);
            faceLight.intensity = 0.95f;
            faceLight.range = 5.5f;

            return parts;
        }

        private static void BuildEye(string name, Transform parent, Vector3 pos, float side, Material eyeMat, Material glintMat, List<Renderer> list)
        {
            var eye = AddMeshPart(name, parent, _sphereHiMesh, eyeMat, list);
            eye.transform.localPosition = pos;
            eye.transform.localScale = new Vector3(0.102f, 0.108f, 0.082f);

            var glint1 = AddMeshPart(name + "_Glint1", eye.transform, _sphereHiMesh, glintMat, list);
            glint1.transform.localPosition = new Vector3(-side * 0.14f, 0.18f, 0.42f);
            glint1.transform.localScale = new Vector3(0.28f, 0.28f, 0.22f);

            var glint2 = AddMeshPart(name + "_Glint2", eye.transform, _sphereHiMesh, glintMat, list);
            glint2.transform.localPosition = new Vector3(side * 0.16f, -0.14f, 0.44f);
            glint2.transform.localScale = new Vector3(0.14f, 0.14f, 0.12f);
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

            // Tire cylinder (radius 0.135 => diameter 0.27, width 0.095)
            var tire = AddMeshPart(name + "_Tire", wheelPivot, _cylinderMesh, tireMat, list);
            tire.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            tire.transform.localScale = new Vector3(0.27f, 0.095f, 0.27f);

            // Inner metallic hub
            var hub = AddMeshPart(name + "_Hub", wheelPivot, _cylinderMesh, rimMat, list);
            hub.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            hub.transform.localScale = new Vector3(0.175f, 0.102f, 0.175f);

            // 5 bright spokes so spinning motion pops visually!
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

        // Smooth chubby seal body (36x36 parametric sculpted mesh, ~2592 tris!)
        private static Mesh BuildSealTorsoMesh()
        {
            int rings = 36;
            int segs = 36;
            var verts = new List<Vector3>((rings + 1) * (segs + 1));
            var uvs = new List<Vector2>((rings + 1) * (segs + 1));
            var tris = new List<int>(rings * segs * 6);

            for (int i = 0; i <= rings; i++)
            {
                float v = (float)i / rings; // 0 = bottom (hind flippers), 1 = top (neck)
                float y = (v - 0.5f) * 1.12f; // -0.56 to +0.56

                // Chubby rounded pear/teardrop seal silhouette!
                float baseR;
                if (v < 0.08f)
                {
                    float t = v / 0.08f;
                    baseR = Mathf.Lerp(0.05f, 0.21f, Mathf.Sin(t * Mathf.PI * 0.5f));
                }
                else if (v < 0.55f)
                {
                    float t = (v - 0.08f) / 0.47f;
                    // Swells into a glorious chubby belly!
                    baseR = 0.21f + 0.145f * Mathf.Sin(t * Mathf.PI * 0.65f);
                }
                else
                {
                    float t = (v - 0.55f) / 0.45f;
                    // Smooth plump chest tapering to thick neck
                    float bellyPeak = 0.21f + 0.145f * Mathf.Sin(0.65f * Mathf.PI);
                    baseR = Mathf.Lerp(bellyPeak, 0.195f, t * t * (3f - 2f * t));
                    // Subtle adorable neck roll fold around v = 0.85
                    baseR += 0.018f * Mathf.Sin(t * Mathf.PI * 2f) * (1f - t);
                }
                if (v > 0.96f)
                {
                    float cap = (v - 0.96f) / 0.04f;
                    baseR *= Mathf.Cos(cap * Mathf.PI * 0.48f);
                }

                // Chubby forward belly bulge (+Z) & slight chest curve
                float zOffset = 0.055f * Mathf.Sin(v * Mathf.PI);
                float xScale = 1.06f; // Wide plump seal
                float zScale = 0.98f;

                for (int j = 0; j <= segs; j++)
                {
                    float u = (float)j / segs;
                    float theta = u * Mathf.PI * 2f; // 0 = +Z (front belly!)
                    float sinT = Mathf.Sin(theta);
                    float cosT = Mathf.Cos(theta);

                    // Extra soft belly roundness on the front (+Z)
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
                    // Outward normals in Unity left-handed space (+X x +Y = +Z)
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(a); tris.Add(d); tris.Add(c);
                }
            }

            return FinishMesh("SealTorsoMesh", verts, uvs, tris);
        }

        // Smooth cute seal head (rounded dome with gentle snout taper)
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

                    // Wider chubby cheeks below middle, slightly protruding snout in +Z
                    float cheekFactor = 1f + 0.12f * Mathf.Clamp01(-sinP);
                    float snoutPush = (cosT > 0.2f && Mathf.Abs(sinP + 0.12f) < 0.6f)
                        ? 0.045f * Mathf.Pow(Mathf.Clamp01(cosT), 2f)
                        : 0f;

                    float x = sinT * cosP * 0.245f * cheekFactor;
                    float y = sinP * 0.215f;
                    float z = cosT * cosP * 0.245f + snoutPush;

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

        // Organic flattened curved flipper mesh (for front flippers AND wide rear standing flippers!)
        private static Mesh BuildFlipperMesh(bool isRight, bool isHind)
        {
            int lenSegs = 14;
            int radSegs = 14;
            var verts = new List<Vector3>((lenSegs + 1) * (radSegs + 1));
            var uvs = new List<Vector2>((lenSegs + 1) * (radSegs + 1));
            var tris = new List<int>(lenSegs * radSegs * 6);

            float side = isRight ? 1f : -1f;
            float totalLen = isHind ? 0.34f : 0.39f;

            for (int i = 0; i <= lenSegs; i++)
            {
                float t = (float)i / lenSegs; // 0 = shoulder/ankle, 1 = tip

                // Width (chord along Z or X) and thickness
                float chord = isHind
                    ? (0.075f + 0.115f * Mathf.Sin(Mathf.Pow(t, 0.72f) * Mathf.PI * 0.88f))
                    : (0.068f + 0.082f * Mathf.Sin(Mathf.Pow(t, 0.68f) * Mathf.PI * 0.90f));
                float thick = (isHind ? 0.036f : 0.044f) * (1f - 0.65f * t) * Mathf.Sin(Mathf.Clamp01(t * 5f + 0.2f) * Mathf.PI * 0.5f);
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
                        // Front flipper extends outward along +/-X with gentle backward sweep & droop
                        float x = side * (t * totalLen);
                        float y = sa * thick - 0.045f * t * t;
                        float z = ca * chord + 0.055f * Mathf.Sin(t * Mathf.PI);
                        p = new Vector3(x, y, z);
                    }
                    else
                    {
                        // Hind flipper lies flat on the hoverboard pad, extending forward (+Z) and slightly outward!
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
                        // b-a = +X, d-a = +Y => Cross(b-a, c-a) = +Z outward
                        tris.Add(a); tris.Add(b); tris.Add(c);
                        tris.Add(a); tris.Add(c); tris.Add(d);
                    }
                    else
                    {
                        // Front left (b-a=-X, d-a=+Y) & Hind (b-a=+Z, d-a=+Y) => Cross(c-a, b-a) outward
                        tris.Add(a); tris.Add(c); tris.Add(b);
                        tris.Add(a); tris.Add(d); tris.Add(c);
                    }
                }
            }

            return FinishMesh(isHind ? "HindFlipperMesh" : "FrontFlipperMesh", verts, uvs, tris);
        }

        // Cute rounded triangular seal nose
        private static Mesh BuildNoseMesh()
        {
            var m = BuildEllipsoidMesh(12, 12, 0.046f, 0.034f, 0.036f);
            var verts = m.vertices;
            var outV = new Vector3[verts.Length];
            for (int i = 0; i < verts.Length; i++)
            {
                var p = verts[i];
                // Slightly flatter on top, narrower towards bottom (cute inverted triangle!)
                if (p.y < 0) p.x *= (1f + p.y * 10f);
                outV[i] = p;
            }
            m.vertices = new Il2CppStructArray<Vector3>(outV);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        // Sleek sculpted half-deck for the hoverboard ("hourglass" silhouette)
        private static Mesh BuildHoverboardDeckMesh()
        {
            // Sculpted rounded super-ellipsoid pad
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
                // Flatten top & bottom (super-ellipsoid look)
                float sy = Mathf.Sign(sinP) * Mathf.Pow(Mathf.Abs(sinP), 0.55f) * 0.056f;
                float rMul = Mathf.Pow(Mathf.Max(0.001f, cosP), 0.55f);

                for (int j = 0; j <= segs; j++)
                {
                    float u = (float)j / segs;
                    float theta = u * Mathf.PI * 2f;
                    float x = Mathf.Cos(theta) * rMul * 0.165f;
                    // Hourglass flare towards outer wheel side (-X)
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
                    // b-a = +Y, d-a = +Z => Cross(+Y, +Z) = +X outward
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

            // Side wall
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

            // Top & bottom caps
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

        // ===================== PROCEDURAL TEXTURES =====================

        // Spotted Baikal/Harbor Seal coat: creamy pale belly in front (u near 0 or 1), silvery spotted back (u near 0.5)!
        private static Texture2D BuildSealFurTexture()
        {
            const int W = 512, H = 512;
            var pixels = new Color32[W * H];
            var rng = new System.Random(2026);

            // Generate 135 organic dark & ringed seal spots
            int spotCount = 135;
            float[] sx = new float[spotCount];
            float[] sy = new float[spotCount];
            float[] sr = new float[spotCount];
            bool[] isRing = new bool[spotCount];
            for (int k = 0; k < spotCount; k++)
            {
                sx[k] = (float)rng.NextDouble();
                sy[k] = (float)rng.NextDouble();
                sr[k] = 0.012f + (float)rng.NextDouble() * 0.026f;
                isRing[k] = rng.NextDouble() < 0.38;
            }

            Color backCol = new Color(0.42f, 0.44f, 0.47f);
            Color bellyCol = new Color(0.84f, 0.81f, 0.75f);
            Color spotDark = new Color(0.14f, 0.15f, 0.18f);
            Color ringLight = new Color(0.76f, 0.77f, 0.78f);

            for (int y = 0; y < H; y++)
            {
                float v = (float)y / H;
                for (int x = 0; x < W; x++)
                {
                    float u = (float)x / W;
                    // u=0 / u=1 is front (+Z belly), u=0.5 is back (-Z spine)
                    float frontness = Mathf.Cos(u * Mathf.PI * 2f) * 0.5f + 0.5f; // 1 on belly, 0 on back
                    float bellyMask = Mathf.SmoothStep(0.35f, 0.82f, frontness);
                    Color c = Color.Lerp(backCol, bellyCol, bellyMask);

                    // Soft vertical shading (slightly darker near tail bottom)
                    c *= Mathf.Lerp(0.86f, 1.04f, v);

                    // Micro fur grain
                    float grain = (float)((((x * 374761393 + y * 668265263) ^ (x * y)) & 255) / 255.0 - 0.5) * 0.045f;
                    c.r += grain; c.g += grain; c.b += grain;

                    // Organic spots (denser on back & sides, fewer on belly!)
                    float spotStrength = 1f - bellyMask * 0.72f;
                    if (spotStrength > 0.05f)
                    {
                        for (int k = 0; k < spotCount; k++)
                        {
                            float dx = u - sx[k];
                            if (dx > 0.5f) dx -= 1f;
                            if (dx < -0.5f) dx += 1f;
                            float dy = v - sy[k];
                            float d2 = dx * dx + dy * dy;
                            float r = sr[k];
                            if (d2 < r * r * 1.4f)
                            {
                                float d = Mathf.Sqrt(d2) / r;
                                if (isRing[k])
                                {
                                    float ring = Mathf.Exp(-Mathf.Pow((d - 0.78f) * 4.5f, 2f));
                                    c = Color.Lerp(c, ringLight, ring * 0.35f * spotStrength);
                                    if (d < 0.62f)
                                        c = Color.Lerp(c, spotDark, (1f - d / 0.62f) * 0.55f * spotStrength);
                                }
                                else if (d < 1f)
                                {
                                    float alpha = (1f - d * d) * 0.65f * spotStrength;
                                    c = Color.Lerp(c, spotDark, alpha);
                                }
                            }
                        }
                    }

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
