using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.AI;

namespace GrannyLegacySealMod
{
    public enum SealMoveState
    {
        Riding,
        ThrowingHoverboard,
        CrawlingStairs,
        MountingHoverboard
    }

    /// <summary>
    /// Attached to AI_Granny (and decorative menu/ragdoll Granny instances).
    /// Replaces Granny's visuals with a chubby 3D seal riding a neon hoverboard,
    /// plays hilarious chase music when spotting the player, and throws the hoverboard
    /// ahead of stairs before belly-crawling up or down and remounting!
    /// </summary>
    public class SealHoverboardRig : MonoBehaviour
    {
        public SealHoverboardRig(IntPtr ptr) : base(ptr) { }

        // Non-serialized runtime fields (managed C# side on Il2Cpp-registered MonoBehaviour)
        private AI_Granny _ai;
        private NavMeshAgent _agent;
        private SealVisualParts _parts;
        private bool _isDecorativeOnly;
        private bool _isRagdollStyle;
        private bool _initialized;

        // Hidden original Granny renderers (periodically re-enforced so skin scripts don't re-show Granny)
        private readonly HashSet<int> _ourRendererIds = new HashSet<int>();
        private float _hideScanTimer;
        private float _floorLocalY;
        private float _modelScale = 1.0f;

        // Movement tracking
        private Vector3 _prevPos;
        private float _prevYaw;
        private Vector3 _smoothVel;
        private float _wheelAngle;
        private float _ridePhase;
        private float _attackAnimTimer;
        private float _barkMouthTimer;

        // Stairs + Hoverboard Throw State Machine
        private SealMoveState _state = SealMoveState.Riding;
        private float _stateTimer;
        private float _stairCooldown;
        private float _slopeAccumTimer;
        private float _flatFloorTimer;
        private bool _crawlingUp;
        private float _crawlPhase;
        private float _lastSlapHalfCycle;
        private float _crawlBlend; // 0 = standing on hoverboard, 1 = lying flat on belly crawling

        // Thrown hoverboard trajectory
        private bool _boardLaunched;
        private bool _boardLanded;
        private bool _boardReturning;
        private float _boardFlightTimer;
        private float _boardFlightDuration = 0.65f;
        private float _boardBounceTimer;
        private Vector3 _boardStartPos;
        private Vector3 _boardTargetPos;
        private float _boardArcPeakY;
        private Quaternion _boardLandRot;
        private Vector3 _boardSpinEuler;

        // Audio Sources
        private AudioSource _chaseMusicSource;
        private AudioSource _hoverHumSource;
        private AudioSource _sfxSource;
        private AudioSource _boardSfxSource;

        // Chase state
        private bool _isChasingNow;
        private float _chaseHoldTimer;
        private float _chaseVolume;
        private float _barkCooldown;
        private static float _musicVolumeMultiplier = 0.85f;
        private static int _musicVolumeMode = 1; // 0=60%, 1=85%, 2=120%

        // Reliable hotkeys via user32 (works regardless of Old vs New Unity Input System!)
        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);
        private bool _f8WasDown;
        private bool _f9WasDown;
        private bool _loggedFirstLiveTick;
        private bool _loggedFirstPatrolMove;
        private float _totalPatrolDist;

        public bool IsChasingActive => _isChasingNow || _chaseHoldTimer > 0f;
        public SealMoveState CurrentState => _state;

        public void Initialize(AI_Granny ai, bool decorativeOnly, bool ragdollStyle = false)
        {
            if (_initialized) return;
            _initialized = true;
            _ai = ai;
            _isDecorativeOnly = decorativeOnly;
            _isRagdollStyle = ragdollStyle;
            if (_ai != null) _agent = _ai.Agent != null ? _ai.Agent : GetComponent<NavMeshAgent>();

            SealAudioBank.EnsureLoaded(Plugin.PluginDir);

            // Compute exact floor offset & parent scale compensation before hiding Granny's meshes
            MeasureOriginalBounds(out float localMinY, out Vector3 invScale, out float origHeight);
            _floorLocalY = localMinY;
            // Match Granny's real world height (in Granny Legacy Granny is ~5.6 units tall!)
            _modelScale = origHeight > 0.5f ? Mathf.Clamp((origHeight * 0.80f) / 1.68f, 1.05f, 2.75f) : 2.35f;

            string suffix = decorativeOnly ? (ragdollStyle ? "Ragdoll" : "Menu") : "Live";
            _parts = SealModelBuilder.BuildSealAndHoverboard(gameObject, suffix);

            // Apply scale compensation + Granny-matched world scale!
            _parts.SealRoot.transform.localPosition = new Vector3(0f, _floorLocalY, 0f);
            _parts.SealRoot.transform.localScale = invScale * _modelScale;
            _parts.HoverboardRoot.transform.localScale = Vector3.one * _modelScale;

            // Track our own renderer IDs so we never accidentally hide our seal!
            foreach (var r in _parts.AllSealRenderers) if (r != null) _ourRendererIds.Add(r.GetInstanceID());
            foreach (var r in _parts.AllBoardRenderers) if (r != null) _ourRendererIds.Add(r.GetInstanceID());

            HideOriginalGrannyRenderers();

            if (_isRagdollStyle)
            {
                // Knocked-out seal tipped onto its side + hoverboard tossed next to it!
                _parts.BodyPivot.localPosition = new Vector3(0f, 0.35f, 0f);
                _parts.BodyPivot.localRotation = Quaternion.Euler(82f, 25f, 18f);
                _parts.HoverboardRoot.transform.position = transform.position + transform.right * (0.95f * _modelScale) + Vector3.up * 0.05f;
                _parts.HoverboardRoot.transform.rotation = Quaternion.Euler(14f, transform.eulerAngles.y + 52f, 175f);
                if (_parts.HoverLight != null) _parts.HoverLight.intensity = 0.4f;
                return;
            }

            if (!_isDecorativeOnly)
            {
                SetupAudioSources();
            }

            _prevPos = transform.position;
            _prevYaw = transform.eulerAngles.y;
            SnapHoverboardUnderSeal(0f, 0f);

            Plugin.Log.LogInfo($"[SealHoverboardRig] Initialized ({suffix}) on '{gameObject.name}'! origHeight={origHeight:F2}, modelScale={_modelScale:F2}, floorLocalY={_floorLocalY:F3}");
        }

        private void MeasureOriginalBounds(out float localMinY, out Vector3 invScale, out float origHeight)
        {
            Vector3 ls = transform.lossyScale;
            invScale = new Vector3(
                Mathf.Abs(ls.x) > 0.01f ? 1f / ls.x : 1f,
                Mathf.Abs(ls.y) > 0.01f ? 1f / ls.y : 1f,
                Mathf.Abs(ls.z) > 0.01f ? 1f / ls.z : 1f
            );

            localMinY = 0f;
            origHeight = 0f;
            var rends = GetComponentsInChildren<Renderer>(true);
            if (rends != null && rends.Length > 0)
            {
                float minWorldY = float.MaxValue;
                float maxWorldY = float.MinValue;
                bool found = false;
                for (int i = 0; i < rends.Length; i++)
                {
                    var r = rends[i];
                    if (r == null || !r.enabled) continue;
                    if (r.bounds.size.sqrMagnitude < 0.0001f) continue;
                    if (r.bounds.min.y < minWorldY) minWorldY = r.bounds.min.y;
                    if (r.bounds.max.y > maxWorldY) maxWorldY = r.bounds.max.y;
                    found = true;
                }
                if (found)
                {
                    origHeight = maxWorldY - minWorldY;
                    float deltaWorld = minWorldY - transform.position.y;
                    if (Mathf.Abs(deltaWorld) < 1.5f)
                        localMinY = deltaWorld * invScale.y;
                }
            }
        }

        private void SetupAudioSources()
        {
            // 1. 2D Hilarious Chase Music Source (attached to SealRoot, 2D so it blasts cleanly everywhere during chase!)
            var musicGo = new GameObject("SealChaseMusicSource");
            musicGo.transform.SetParent(_parts.SealRoot.transform, false);
            _chaseMusicSource = musicGo.AddComponent<AudioSource>();
            _chaseMusicSource.clip = SealAudioBank.ChaseMusic;
            _chaseMusicSource.loop = true;
            _chaseMusicSource.playOnAwake = false;
            _chaseMusicSource.spatialBlend = 0f; // Pure 2D hilarious chase music!
            _chaseMusicSource.priority = 0;
            _chaseMusicSource.volume = 0f;

            // 2. 3D Hoverboard Electric Motor Hum (spatial 3D on the hoverboard itself, scaled to Granny world units!)
            _hoverHumSource = _parts.HoverboardRoot.AddComponent<AudioSource>();
            _hoverHumSource.clip = SealAudioBank.HoverboardHum;
            _hoverHumSource.loop = true;
            _hoverHumSource.playOnAwake = false;
            _hoverHumSource.spatialBlend = 1f;
            _hoverHumSource.minDistance = 2.0f * _modelScale;
            _hoverHumSource.maxDistance = 20f * _modelScale;
            _hoverHumSource.rolloffMode = AudioRolloffMode.Linear;
            _hoverHumSource.volume = 0f;

            // 3. 3D Seal SFX (barks, belly-slaps)
            var sfxGo = new GameObject("SealSfxSource");
            sfxGo.transform.SetParent(_parts.SealRoot.transform, false);
            _sfxSource = sfxGo.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0.85f;
            _sfxSource.minDistance = 2.5f * _modelScale;
            _sfxSource.maxDistance = 28f * _modelScale;
            _sfxSource.volume = 0.95f;

            // 4. 3D Hoverboard SFX (throw whoosh, landing clatter, mount beep-beep!)
            var bSfxGo = new GameObject("HoverboardSfxSource");
            bSfxGo.transform.SetParent(_parts.HoverboardRoot.transform, false);
            _boardSfxSource = bSfxGo.AddComponent<AudioSource>();
            _boardSfxSource.playOnAwake = false;
            _boardSfxSource.spatialBlend = 0.9f;
            _boardSfxSource.minDistance = 2.5f * _modelScale;
            _boardSfxSource.maxDistance = 30f * _modelScale;
            _boardSfxSource.volume = 0.95f;
        }

        private void HideOriginalGrannyRenderers()
        {
            var rends = GetComponentsInChildren<Renderer>(true);
            if (rends == null) return;
            for (int i = 0; i < rends.Length; i++)
            {
                var r = rends[i];
                if (r == null) continue;
                if (_ourRendererIds.Contains(r.GetInstanceID())) continue;
                if (IsInsideSealModHierarchy(r.transform)) continue;
                if (r.enabled) r.enabled = false;
            }
        }

        private bool IsInsideSealModHierarchy(Transform t)
        {
            Transform cur = t;
            while (cur != null && cur != transform)
            {
                if (cur.name != null && cur.name.StartsWith("SealMod_")) return true;
                cur = cur.parent;
            }
            return false;
        }

        public void OnGrannyRespawned()
        {
            if (!_initialized || _parts == null) return;
            _state = SealMoveState.Riding;
            _stateTimer = 0f;
            _crawlBlend = 0f;
            _stairCooldown = 1.2f;
            _boardLaunched = false;
            _boardLanded = false;
            _boardReturning = false;
            _prevPos = transform.position;
            SnapHoverboardUnderSeal(0f, 0f);
            HideOriginalGrannyRenderers();
        }

        public void TriggerChaseSpotted()
        {
            if (_isDecorativeOnly || !_initialized) return;
            if (!_isChasingNow && _barkCooldown <= 0f)
            {
                PlayBark();
                _barkCooldown = 4.5f;
            }
            _isChasingNow = true;
            _chaseHoldTimer = 2.2f;
        }

        private void PlayBark()
        {
            _barkMouthTimer = 0.55f;
            if (_sfxSource != null && SealAudioBank.SealBark != null)
            {
                _sfxSource.pitch = UnityEngine.Random.Range(0.92f, 1.12f);
                _sfxSource.PlayOneShot(SealAudioBank.SealBark, 1.0f);
            }
        }

        public void Update()
        {
            if (!_initialized || _parts == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0.00001f) return;

            // Keep original Granny meshes hidden even if skin/weapon scripts toggle them!
            _hideScanTimer -= dt;
            if (_hideScanTimer <= 0f)
            {
                _hideScanTimer = 0.45f;
                HideOriginalGrannyRenderers();
            }

            if (_isRagdollStyle) return;

            if (_isDecorativeOnly)
            {
                UpdateMenuDecorative(dt);
                return;
            }

            // Keep hoverboard active state synced with Granny active state
            bool grannyVisible = gameObject.activeInHierarchy;
            if (_parts.HoverboardRoot != null && _parts.HoverboardRoot.activeSelf != grannyVisible)
                _parts.HoverboardRoot.SetActive(grannyVisible);

            if (!_loggedFirstLiveTick)
            {
                _loggedFirstLiveTick = true;
                Plugin.Log.LogInfo($"[SealMod] First Live Update tick! pos={transform.position}, hasAgent={_agent != null}, agentSpeed={(_agent != null ? _agent.speed : 0f):F2}");
            }

            // Handle hotkeys reliably via GetAsyncKeyState (0x77 = F8, 0x78 = F9):
            bool f8Now = (GetAsyncKeyState(0x77) & 0x8000) != 0;
            bool f9Now = (GetAsyncKeyState(0x78) & 0x8000) != 0;
            bool f8Down = f8Now && !_f8WasDown;
            bool f9Down = f9Now && !_f9WasDown;
            _f8WasDown = f8Now;
            _f9WasDown = f9Now;

            if (f8Down && _state == SealMoveState.Riding)
            {
                Vector3 demoTarget = transform.position + transform.forward * 6.5f;
                if (NavMesh.SamplePosition(demoTarget, out NavMeshHit hit, 1.8f, -1))
                    demoTarget = hit.position;
                BeginThrowAndCrawl(demoTarget, false);
                Plugin.Log.LogInfo("[SealMod] F8 pressed -> Manual hoverboard throw & crawl triggered!");
            }
            if (f9Down)
            {
                _musicVolumeMode = (_musicVolumeMode + 1) % 3;
                _musicVolumeMultiplier = _musicVolumeMode == 0 ? 0.55f : (_musicVolumeMode == 1 ? 0.85f : 1.15f);
                Plugin.Log.LogInfo($"[SealMod] F9 pressed -> Chase music volume = {(int)(_musicVolumeMultiplier * 100)}%");
            }

            // Compute actual world velocity & turning rate
            Vector3 curPos = transform.position;
            float frameDist = Vector3.Distance(curPos, _prevPos);
            if (!_loggedFirstPatrolMove && frameDist < 5f * _modelScale)
            {
                _totalPatrolDist += frameDist;
                if (_totalPatrolDist > 2.0f * _modelScale)
                {
                    _loggedFirstPatrolMove = true;
                    Plugin.Log.LogInfo($"[SealMod] Live patrol confirmed! pos={curPos}, speed={(_smoothVel.magnitude):F2}, state={_state}");
                }
            }
            Vector3 rawVel = (curPos - _prevPos) / dt;
            if (rawVel.sqrMagnitude > 2500f * _modelScale) rawVel = Vector3.zero; // Teleport guard!
            _smoothVel = Vector3.Lerp(_smoothVel, rawVel, Mathf.Clamp01(dt * 12f));

            float curYaw = transform.eulerAngles.y;
            float yawRate = Mathf.DeltaAngle(_prevYaw, curYaw) / dt;
            _prevPos = curPos;
            _prevYaw = curYaw;

            Vector3 horizVel = new Vector3(_smoothVel.x, 0f, _smoothVel.z);
            float horizSpeed = horizVel.magnitude;
            float forwardSpeed = Vector3.Dot(horizVel, transform.forward);

            // Update chase detection, funny music, and bark!
            UpdateChaseAndMusic(dt);

            // Update hoverboard neon lights (cool cyan patrol -> CRAZY RGB PARTY CHASE!)
            UpdateHoverboardLights(dt);

            // Timers
            if (_stairCooldown > 0f) _stairCooldown -= dt;
            if (_barkCooldown > 0f) _barkCooldown -= dt;
            if (_barkMouthTimer > 0f) _barkMouthTimer -= dt;
            if (_attackAnimTimer > 0f) _attackAnimTimer -= dt;

            // Check if Granny is disabled / tranquilized / frozen / caught player
            bool caught = _ai != null && _ai.CaughtPlayer;
            bool disabled = _ai != null && (_ai.IsDying || _ai.Frozen || _ai.Tranquilized);
            if (caught && _attackAnimTimer <= 0f)
            {
                _attackAnimTimer = 1.4f;
                PlayBark();
            }

            // State Machine Update!
            switch (_state)
            {
                case SealMoveState.Riding:
                    UpdateRidingState(dt, horizSpeed, forwardSpeed, yawRate, disabled, caught);
                    break;
                case SealMoveState.ThrowingHoverboard:
                    UpdateThrowingState(dt);
                    break;
                case SealMoveState.CrawlingStairs:
                    UpdateCrawlingState(dt, horizSpeed, forwardSpeed, _smoothVel.y);
                    break;
                case SealMoveState.MountingHoverboard:
                    UpdateMountingState(dt);
                    break;
            }

            // Update thrown/returning hoverboard physics if detached from seal
            if (_state != SealMoveState.Riding)
            {
                UpdateDetachedHoverboard(dt);
            }

            // Update expressive seal head tracking, eyebrows, and mouth!
            UpdateHeadAndExpressions(dt, caught);

            // Update 3D hoverboard hum sound
            UpdateHoverboardHum(dt, horizSpeed, disabled);
        }

        private void UpdateMenuDecorative(float dt)
        {
            float t = Time.time;
            // Cute idle hoverboard balancing in Main Menu!
            float sway = Mathf.Sin(t * 2.1f) * 5.5f;
            float bob = Mathf.Sin(t * 4.2f) * 0.015f;
            _parts.BodyPivot.localPosition = new Vector3(0f, 0.25f + bob, 0f);
            _parts.BodyPivot.localRotation = Quaternion.Euler(4f + Mathf.Sin(t * 1.4f) * 3f, 0f, sway);
            _parts.LeftFlipperPivot.localRotation = Quaternion.Euler(0f, 0f, -14f + Mathf.Sin(t * 2.1f) * 14f);
            _parts.RightFlipperPivot.localRotation = Quaternion.Euler(0f, 0f, 14f - Mathf.Sin(t * 2.1f) * 14f);
            _parts.HeadPivot.localRotation = Quaternion.Euler(Mathf.Sin(t * 1.3f) * 5f, Mathf.Sin(t * 0.9f) * 18f, sway * 0.5f);

            // Slow wheel idle rock + hoverboard glow
            SnapHoverboardUnderSeal(Mathf.Sin(t * 1.4f) * 3f, sway * 0.35f);
            _wheelAngle += Mathf.Sin(t * 1.4f) * 45f * dt;
            if (_parts.WheelLeft != null) _parts.WheelLeft.localRotation = Quaternion.Euler(_wheelAngle, 0f, 0f);
            if (_parts.WheelRight != null) _parts.WheelRight.localRotation = Quaternion.Euler(_wheelAngle, 0f, 0f);
            UpdateHoverboardLights(dt);
        }

        private void UpdateChaseAndMusic(float dt)
        {
            if (_ai == null) return;

            bool seeing = false;
            try
            {
                if (_ai.EnemyVision != null)
                    seeing = _ai.EnemyVision.Seeing || _ai.EnemyVision.IsChasing;
            }
            catch { }

            bool bgHunting = false;
            try
            {
                if (_ai.MusicBG != null)
                    bgHunting = _ai.MusicBG.GrannyHunting;
            }
            catch { }

            bool grannyActive = gameObject.activeInHierarchy && !_ai.IsDying && !_ai.Frozen && !_ai.Tranquilized;
            bool rawChase = grannyActive && (_ai.IsChasing || seeing || bgHunting);

            if (rawChase)
            {
                if (!_isChasingNow && _chaseHoldTimer <= 0.1f && _barkCooldown <= 0f)
                {
                    PlayBark();
                    _barkCooldown = 4.5f;
                }
                _isChasingNow = true;
                _chaseHoldTimer = 2.0f; // Keep music pumping briefly around corners!
            }
            else
            {
                _isChasingNow = false;
                if (_chaseHoldTimer > 0f) _chaseHoldTimer -= dt;
            }

            // Mute original granny voice & footstep sources when riding so seal sounds shine
            try
            {
                if (_ai.FootstepS != null) _ai.FootstepS.volume = 0f;
            }
            catch { }

            // Play / fade hilarious chase music!
            if (_chaseMusicSource != null && _chaseMusicSource.clip != null)
            {
                bool shouldPlay = grannyActive && (_isChasingNow || _chaseHoldTimer > 0f) && Time.timeScale > 0.05f;
                float targetVol = shouldPlay ? (0.78f * _musicVolumeMultiplier) : 0f;
                float fadeSpeed = shouldPlay ? 5.5f : 1.15f;
                _chaseVolume = Mathf.MoveTowards(_chaseVolume, targetVol, fadeSpeed * dt);
                _chaseMusicSource.volume = _chaseVolume;

                if (_chaseVolume > 0.005f)
                {
                    if (!_chaseMusicSource.isPlaying) _chaseMusicSource.Play();
                    // Slightly speed up music pitch when seal is SUPER close to you for extra panic comedy!
                    float dist = _ai.DistanceFromPlayer;
                    float closeDist = 5.5f * _modelScale;
                    float targetPitch = (dist > 0.1f && dist < closeDist) ? Mathf.Lerp(1.13f, 1.0f, dist / closeDist) : 1.0f;
                    _chaseMusicSource.pitch = Mathf.Lerp(_chaseMusicSource.pitch, targetPitch, dt * 4f);
                }
                else if (_chaseMusicSource.isPlaying)
                {
                    _chaseMusicSource.Pause();
                }
            }
        }

        private void UpdateHoverboardLights(float dt)
        {
            Color col;
            float intensity;
            if (IsChasingActive)
            {
                // INSANE RGB PARTY CHASE LIGHTS!!
                float hue = (Time.time * 1.85f) % 1f;
                col = Color.HSVToRGB(hue, 0.95f, 1f);
                intensity = 1.6f + Mathf.Sin(Time.time * 18f) * 0.4f;
            }
            else if (_state == SealMoveState.CrawlingStairs)
            {
                // Blinking hazard amber/cyan while hoverboard waits at end of stairs!
                float blink = Mathf.Sin(Time.time * 9f) > 0f ? 1f : 0.25f;
                col = new Color(1.0f, 0.72f, 0.1f) * blink;
                intensity = 1.3f * blink;
            }
            else
            {
                // Cool icy cyan cruising headlights (not too bright so seal fur stays crisp!)
                col = new Color(0.18f, 0.85f, 1.0f);
                intensity = 0.85f;
            }

            if (_parts.HoverLight != null)
            {
                _parts.HoverLight.color = col;
                _parts.HoverLight.intensity = intensity;
            }
            if (_parts.HeadlightMat != null)
            {
                _parts.HeadlightMat.color = col;
                if (_parts.HeadlightMat.HasProperty("_EmissionColor"))
                    _parts.HeadlightMat.SetColor("_EmissionColor", col * 2.6f);
            }
            if (_parts.UnderGlowMat != null)
            {
                _parts.UnderGlowMat.color = col;
                if (_parts.UnderGlowMat.HasProperty("_EmissionColor"))
                    _parts.UnderGlowMat.SetColor("_EmissionColor", col * 2.2f);
            }
        }

        // ===================== STATE 1: RIDING ON HOVERBOARD =====================
        private void UpdateRidingState(float dt, float horizSpeed, float forwardSpeed, float yawRate, bool disabled, bool caught)
        {
            _crawlBlend = Mathf.MoveTowards(_crawlBlend, 0f, dt * 5f);

            // Spin hoverboard wheels proportionally to real forward travel!
            float wheelRadius = 0.16f * _modelScale;
            _wheelAngle += (forwardSpeed / wheelRadius) * Mathf.Rad2Deg * dt;
            if (_parts.WheelLeft != null) _parts.WheelLeft.localRotation = Quaternion.Euler(_wheelAngle, 0f, 0f);
            if (_parts.WheelRight != null) _parts.WheelRight.localRotation = Quaternion.Euler(_wheelAngle, 0f, 0f);

            // Dynamic leaning & hoverboard balance animation! (calibrated to Granny Legacy speeds: patrol ~2.2, chase ~5-8!)
            float speedFactor = Mathf.Clamp01(horizSpeed / 4.2f);
            _ridePhase += dt * (2.8f + speedFactor * (IsChasingActive ? 8.0f : 5.2f));

            float forwardLean = Mathf.Clamp(forwardSpeed * 3.6f, -8f, 19f);
            float turnRoll = Mathf.Clamp(-yawRate * 0.13f, -18f, 18f);
            float balanceSway = Mathf.Sin(_ridePhase) * (3.5f + speedFactor * 6.5f);
            float bouncyBob = Mathf.Abs(Mathf.Sin(_ridePhase)) * (0.012f + speedFactor * 0.032f);

            if (caught)
            {
                // Jumpscare pose: seal lunges forward & flaps wildly!
                forwardLean = 14f;
                balanceSway = Mathf.Sin(Time.time * 24f) * 12f;
                bouncyBob = Mathf.Abs(Mathf.Sin(Time.time * 18f)) * 0.06f;
            }

            _parts.BodyPivot.localPosition = new Vector3(0f, 0.25f + bouncyBob, 0f);
            _parts.BodyPivot.localRotation = Quaternion.Euler(forwardLean, 0f, turnRoll + balanceSway);
            _parts.TorsoTransform.localScale = new Vector3(
                1f + Mathf.Sin(_ridePhase * 2f) * 0.03f * speedFactor,
                1f - Mathf.Sin(_ridePhase * 2f) * 0.025f * speedFactor,
                1f + Mathf.Sin(_ridePhase * 2f) * 0.03f * speedFactor
            );

            // Front flippers held out to balance like a pro hoverboarder (or slapping wildly during attack!)
            float armFlap = caught
                ? Mathf.Sin(Time.time * 26f) * 48f
                : Mathf.Sin(_ridePhase) * (12f + speedFactor * 20f);
            float armRaise = 12f + speedFactor * 16f;
            _parts.LeftFlipperPivot.localRotation = Quaternion.Euler(forwardLean * 0.6f, -10f, -armRaise + armFlap);
            _parts.RightFlipperPivot.localRotation = Quaternion.Euler(forwardLean * 0.6f, 10f, armRaise + armFlap);

            // Hind flippers planted solidly on the two hoverboard footpads!
            _parts.LeftHindPivot.localRotation = Quaternion.Euler(-forwardLean * 0.7f, -6f, -(turnRoll + balanceSway) * 0.5f);
            _parts.RightHindPivot.localRotation = Quaternion.Euler(-forwardLean * 0.7f, 6f, -(turnRoll + balanceSway) * 0.5f);
            _parts.TailPivot.localRotation = Quaternion.Euler(0f, Mathf.Sin(_ridePhase * 1.5f) * 14f, 0f);

            // Keep hoverboard snapped smoothly beneath the seal's hind flippers!
            SnapHoverboardUnderSeal(forwardLean * 0.55f, turnRoll * 0.35f);

            // Check if we're approaching stairs (going UP or DOWN)!
            if (!disabled && !caught && _stairCooldown <= 0f && horizSpeed > 0.55f)
            {
                if (DetectUpcomingStairs(out Vector3 throwTarget, out bool goingUp))
                {
                    BeginThrowAndCrawl(throwTarget, goingUp);
                }
            }
        }

        private void SnapHoverboardUnderSeal(float pitchDeg, float rollDeg)
        {
            if (_parts.HoverboardRoot == null) return;
            Vector3 worldFloorPos = _parts.SealRoot.transform.position;
            _parts.HoverboardRoot.transform.position = worldFloorPos;
            _parts.HoverboardRoot.transform.rotation = transform.rotation;
            _parts.HoverboardVisual.localPosition = new Vector3(0f, 0.16f, 0f);
            _parts.HoverboardVisual.localRotation = Quaternion.Euler(pitchDeg, 0f, rollDeg);
        }

        // ===================== STAIRS DETECTION (UP & DOWN, CALIBRATED TO GRANNY LEGACY FLOOR HEIGHT ~6.0u!) =====================
        private bool DetectUpcomingStairs(out Vector3 throwTarget, out bool goingUp)
        {
            throwTarget = Vector3.zero;
            goingUp = true;

            // METHOD A: Look ahead along NavMeshAgent.path.corners!
            if (_agent != null && _agent.isOnNavMesh && _agent.hasPath)
            {
                var path = _agent.path;
                if (path != null)
                {
                    var corners = path.corners;
                    if (corners != null && corners.Length >= 2)
                    {
                        float distWalked = 0f;
                        int stairStartIdx = -1;
                        int stairEndIdx = -1;
                        float totalDy = 0f;
                        float stairSign = 0f;

                        Vector3 prev = transform.position;
                        for (int i = 0; i < corners.Length; i++)
                        {
                            Vector3 next = corners[i];
                            Vector3 seg = next - prev;
                            float dy = seg.y;
                            float horiz = new Vector2(seg.x, seg.z).magnitude;
                            float segLen = seg.magnitude;

                            if (segLen > 0.15f)
                            {
                                float slope = Mathf.Abs(dy) / Mathf.Max(horiz, 0.10f);
                                bool isSteep = (slope >= 0.24f && Mathf.Abs(dy) >= 0.45f) || Mathf.Abs(dy) >= 1.1f;

                                if (stairStartIdx < 0)
                                {
                                    // Trigger right as seal approaches first step (within 3.8u)
                                    if (isSteep && distWalked <= 3.8f)
                                    {
                                        stairStartIdx = i;
                                        stairEndIdx = i;
                                        stairSign = Mathf.Sign(dy);
                                        totalDy = dy;
                                    }
                                }
                                else
                                {
                                    // Follow the entire staircase flight (including small landings < 4.5u)
                                    if (isSteep && Mathf.Sign(dy) == stairSign)
                                    {
                                        stairEndIdx = i;
                                        totalDy += dy;
                                    }
                                    else if (Mathf.Abs(dy) < 0.6f && horiz < 4.5f && i + 1 < corners.Length)
                                    {
                                        Vector3 nextSeg = corners[i + 1] - next;
                                        float nextHoriz = new Vector2(nextSeg.x, nextSeg.z).magnitude;
                                        float nextSlope = Mathf.Abs(nextSeg.y) / Mathf.Max(nextHoriz, 0.10f);
                                        if (nextSlope >= 0.22f && Mathf.Sign(nextSeg.y) == stairSign)
                                        {
                                            stairEndIdx = i;
                                        }
                                        else break;
                                    }
                                    else
                                    {
                                        break;
                                    }
                                }
                                distWalked += segLen;
                                if (stairStartIdx < 0 && distWalked > 4.5f) break;
                            }
                            prev = next;
                        }

                        // Granny Legacy floor height is ~6.0u; real stairs span >= 1.6u vertical delta!
                        if (stairStartIdx >= 0 && Mathf.Abs(totalDy) >= 1.6f)
                        {
                            goingUp = totalDy > 0f;
                            Vector3 endCorner = corners[stairEndIdx];

                            // Step slightly past the stair exit onto the flat landing!
                            Vector3 exitDir = (stairEndIdx + 1 < corners.Length)
                                ? (corners[stairEndIdx + 1] - endCorner)
                                : (endCorner - (stairEndIdx > 0 ? corners[stairEndIdx - 1] : transform.position));
                            exitDir.y = 0f;
                            if (exitDir.sqrMagnitude > 0.01f) exitDir.Normalize();
                            else exitDir = transform.forward;

                            Vector3 rawTarget = endCorner + exitDir * 1.4f;
                            Vector3 toTarget = rawTarget - transform.position;
                            if (toTarget.magnitude > 18.0f)
                                rawTarget = transform.position + toTarget.normalized * 16.5f;

                            // Keep SamplePosition radius <= 2.2u so it NEVER snaps to a different floor!
                            if (NavMesh.SamplePosition(rawTarget, out NavMeshHit hit, 2.2f, -1))
                                throwTarget = hit.position;
                            else
                                throwTarget = endCorner;

                            if (Vector3.Distance(transform.position, throwTarget) >= 2.4f)
                                return true;
                        }
                    }
                }
            }

            // METHOD B: Live vertical slope detection fallback (works even on slow Easy patrol speed ~2.0!)
            float hSpd = new Vector2(_smoothVel.x, _smoothVel.z).magnitude;
            float liveSlope = Mathf.Abs(_smoothVel.y) / Mathf.Max(hSpd, 0.15f);
            if (Mathf.Abs(_smoothVel.y) > 0.42f && liveSlope > 0.25f)
            {
                _slopeAccumTimer += Time.deltaTime;
                if (_slopeAccumTimer >= 0.18f)
                {
                    _slopeAccumTimer = 0f;
                    goingUp = _smoothVel.y > 0f;
                    Vector3 fwd = new Vector3(_smoothVel.x, 0f, _smoothVel.z);
                    fwd = fwd.sqrMagnitude > 0.01f ? fwd.normalized : transform.forward;

                    Vector3 candidate = transform.position + fwd * 8.0f + Vector3.up * (goingUp ? 5.2f : -5.2f);
                    if (_agent != null && _agent.hasPath)
                    {
                        Vector3 end = _agent.pathEndPosition;
                        if (Mathf.Sign(end.y - transform.position.y) == (goingUp ? 1f : -1f)
                            && Vector3.Distance(transform.position, end) >= 2.5f
                            && Vector3.Distance(transform.position, end) <= 18.0f)
                        {
                            candidate = end;
                        }
                    }

                    if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 2.2f, -1))
                        throwTarget = hit.position;
                    else if (NavMesh.SamplePosition(transform.position + fwd * 5.5f + Vector3.up * (goingUp ? 3.2f : -3.2f), out NavMeshHit hit2, 2.2f, -1))
                        throwTarget = hit2.position;
                    else
                        throwTarget = candidate;

                    return true;
                }
            }
            else
            {
                _slopeAccumTimer = Mathf.MoveTowards(_slopeAccumTimer, 0f, Time.deltaTime * 2f);
            }

            return false;
        }

        // ===================== STATE 2: THROW HOVERBOARD AHEAD OF STAIRS! =====================
        private void BeginThrowAndCrawl(Vector3 targetPos, bool goingUp)
        {
            float ws = Mathf.Max(1.0f, _modelScale);
            _state = SealMoveState.ThrowingHoverboard;
            _stateTimer = 0f;
            _crawlingUp = goingUp;
            _flatFloorTimer = 0f;
            _crawlPhase = 0f;
            _lastSlapHalfCycle = 0f;

            _boardLaunched = false;
            _boardLanded = false;
            _boardReturning = false;
            _boardFlightTimer = 0f;
            _boardBounceTimer = 0f;
            _boardStartPos = _parts.SealRoot.transform.position;
            _boardTargetPos = targetPos;

            float dist = Vector3.Distance(_boardStartPos, _boardTargetPos);
            _boardFlightDuration = Mathf.Clamp(dist / (6.6f * ws), 0.48f, 1.15f);

            // Compute a nice comedic high arc while checking ceiling clearance!
            float desiredPeak = Mathf.Max(_boardStartPos.y, _boardTargetPos.y) + (0.90f * ws) + dist * 0.14f;
            Vector3 midXZ = (_boardStartPos + _boardTargetPos) * 0.5f;
            Vector3 rayOrigin = new Vector3(midXZ.x, Mathf.Max(_boardStartPos.y, _boardTargetPos.y) + 0.3f * ws, midXZ.z);
            if (Physics.Raycast(rayOrigin, Vector3.up, out RaycastHit ceilHit, 4.5f * ws))
            {
                desiredPeak = Mathf.Min(desiredPeak, ceilHit.point.y - 0.35f * ws);
            }
            _boardArcPeakY = Mathf.Max(desiredPeak, Mathf.Max(_boardStartPos.y, _boardTargetPos.y) + 0.35f * ws);

            // Random chaotic tumble spin in mid-air!
            _boardSpinEuler = new Vector3(
                UnityEngine.Random.Range(420f, 640f),
                UnityEngine.Random.Range(220f, 440f) * (UnityEngine.Random.value > 0.5f ? 1f : -1f),
                UnityEngine.Random.Range(180f, 340f)
            );
            Vector3 flatDir = _boardTargetPos - _boardStartPos;
            flatDir.y = 0f;
            float landYaw = flatDir.sqrMagnitude > 0.01f ? Quaternion.LookRotation(flatDir).eulerAngles.y : transform.eulerAngles.y;
            _boardLandRot = Quaternion.Euler(0f, landYaw + UnityEngine.Random.Range(-25f, 25f), 0f);

            Plugin.Log.LogInfo($"[SealMod] STAIRS DETECTED ({(goingUp ? "UP" : "DOWN")})! Throwing hoverboard {dist:F1}m ahead to {_boardTargetPos}!");
        }

        private void UpdateThrowingState(float dt)
        {
            _stateTimer += dt;
            const float launchTime = 0.14f;
            const float throwTotalDur = 0.34f;

            // Seal hops off hoverboard, winds up both flippers, and YEETS the hoverboard!
            if (_stateTimer < launchTime)
            {
                float u = _stateTimer / launchTime;
                // Wind-up crouch + flippers pull back!
                _parts.BodyPivot.localPosition = new Vector3(0f, Mathf.Lerp(0.20f, 0.12f, u), -0.06f * u);
                _parts.BodyPivot.localRotation = Quaternion.Euler(Mathf.Lerp(6f, -16f, u), 0f, 0f);
                _parts.LeftFlipperPivot.localRotation = Quaternion.Euler(-45f * u, 30f * u, -40f);
                _parts.RightFlipperPivot.localRotation = Quaternion.Euler(-45f * u, -30f * u, 40f);
                SnapHoverboardUnderSeal(-10f * u, 0f);
            }
            else
            {
                if (!_boardLaunched)
                {
                    _boardLaunched = true;
                    _boardStartPos = _parts.HoverboardRoot.transform.position;
                    // Play hilarious cartoon throw whoosh!
                    if (_boardSfxSource != null && SealAudioBank.HoverboardThrow != null)
                    {
                        _boardSfxSource.pitch = UnityEngine.Random.Range(0.92f, 1.12f);
                        _boardSfxSource.PlayOneShot(SealAudioBank.HoverboardThrow, 1.0f);
                    }
                    _barkMouthTimer = 0.35f;
                }

                float u = Mathf.Clamp01((_stateTimer - launchTime) / (throwTotalDur - launchTime));
                // Follow-through heave forward & flopping down onto belly!
                _crawlBlend = u;
                _parts.BodyPivot.localPosition = new Vector3(0f, Mathf.Lerp(0.18f, 0.26f, u), 0.10f * Mathf.Sin(u * Mathf.PI));
                _parts.BodyPivot.localRotation = Quaternion.Euler(Mathf.Lerp(28f, 80f, u), 0f, 0f);
                _parts.LeftFlipperPivot.localRotation = Quaternion.Euler(Mathf.Lerp(65f, 20f, u), -35f, -20f);
                _parts.RightFlipperPivot.localRotation = Quaternion.Euler(Mathf.Lerp(65f, 20f, u), 35f, 20f);
            }

            if (_stateTimer >= throwTotalDur)
            {
                _state = SealMoveState.CrawlingStairs;
                _stateTimer = 0f;
            }
        }

        // ===================== STATE 3: BELLY-CRAWLING UP OR DOWN STAIRS! =====================
        private void UpdateCrawlingState(float dt, float horizSpeed, float forwardSpeed, float velY)
        {
            _stateTimer += dt;
            _crawlBlend = Mathf.MoveTowards(_crawlBlend, 1f, dt * 6f);

            // Real staircase pitch angle based on vertical velocity!
            float speedTotal = Mathf.Sqrt(horizSpeed * horizSpeed + velY * velY);
            float slopeDeg = speedTotal > 0.25f
                ? Mathf.Clamp(Mathf.Atan2(-velY, Mathf.Max(horizSpeed, 0.2f)) * Mathf.Rad2Deg, -42f, 42f)
                : (_crawlingUp ? -28f : 28f);

            // Seal belly-hop / inchworm crawl cycle! (calibrated to Granny Legacy speeds ~2-7u/s!)
            if (speedTotal > 0.25f)
            {
                _crawlPhase += dt * (4.5f + speedTotal * 1.45f);
                float halfCycle = Mathf.Floor(_crawlPhase / Mathf.PI);
                if (halfCycle > _lastSlapHalfCycle)
                {
                    _lastSlapHalfCycle = halfCycle;
                    // Wet funny flipper/belly SLAP on every crawl stroke!
                    if (_sfxSource != null && SealAudioBank.SealCrawlSlap != null)
                    {
                        _sfxSource.pitch = UnityEngine.Random.Range(0.85f, 1.22f);
                        _sfxSource.PlayOneShot(SealAudioBank.SealCrawlSlap, 0.85f);
                    }
                }
            }

            float hopWave = Mathf.Sin(_crawlPhase);
            float absHop = Mathf.Abs(hopWave);

            // Lay seal flat on its plump belly (84 deg forward pitch + stair slope!)
            float bellyPitch = 84f + slopeDeg;
            float bellyRoll = Mathf.Sin(_crawlPhase * 0.5f) * 9f; // Funny side-to-side waddle
            float bellyHopY = 0.25f + absHop * 0.10f;

            _parts.BodyPivot.localPosition = new Vector3(0f, bellyHopY, 0.08f * hopWave);
            _parts.BodyPivot.localRotation = Quaternion.Euler(bellyPitch, 0f, bellyRoll);

            // Chubby inchworm squash-and-stretch!
            _parts.TorsoTransform.localScale = new Vector3(
                1f + 0.08f * (1f - absHop),
                1f + 0.11f * hopWave,
                1f - 0.07f * hopWave
            );

            // Front flippers reach far forward and paddle vigorously backward along the steps!
            float stroke = Mathf.Sin(_crawlPhase);
            float lift = Mathf.Max(0f, Mathf.Cos(_crawlPhase)) * 28f;
            _parts.LeftFlipperPivot.localRotation = Quaternion.Euler(-68f + stroke * 36f, -25f - lift * 0.6f, -32f + lift);
            _parts.RightFlipperPivot.localRotation = Quaternion.Euler(-68f + stroke * 36f, 25f + lift * 0.6f, 32f - lift);

            // Hind flippers trail behind & flop up and down!
            float tailFlop = Mathf.Sin(_crawlPhase - 0.9f) * 24f;
            _parts.LeftHindPivot.localRotation = Quaternion.Euler(-75f + tailFlop, -10f, 0f);
            _parts.RightHindPivot.localRotation = Quaternion.Euler(-75f + tailFlop, 10f, 0f);
            _parts.TailPivot.localRotation = Quaternion.Euler(tailFlop * 0.8f, 0f, 0f);

            // Track whether we've finished the stairs and reached flat ground
            if (Mathf.Abs(velY) < (0.14f * _modelScale))
                _flatFloorTimer += dt;
            else
                _flatFloorTimer = 0f;

            // Check if seal reached its thrown hoverboard -> REMOUNT!!
            float distToBoard = Vector3.Distance(_parts.SealRoot.transform.position, _parts.HoverboardRoot.transform.position);
            if (_boardLanded && !_boardReturning && distToBoard <= (1.55f * _modelScale))
            {
                BeginMountHoverboard();
                return;
            }

            // Smart recovery: if player baited Granny to turn around mid-stairs and she walked away on flat floor,
            // OR after 11 seconds max, summon the hoverboard rolling/flying back to the seal so it NEVER gets lost!
            if (_boardLanded && !_boardReturning)
            {
                bool wanderedAwayOnFlat = (_stateTimer > 1.3f && _flatFloorTimer > 0.9f && distToBoard > (2.5f * _modelScale));
                bool timeout = (_stateTimer > 12.0f);
                if (wanderedAwayOnFlat || timeout)
                {
                    Plugin.Log.LogInfo($"[SealMod] Recalling hoverboard back to seal (dist={distToBoard:F1}, flat={_flatFloorTimer:F1}s)");
                    _boardReturning = true;
                    _boardFlightTimer = 0f;
                    _boardFlightDuration = 0.45f;
                    _boardStartPos = _parts.HoverboardRoot.transform.position;
                    _boardArcPeakY = Mathf.Max(_boardStartPos.y, transform.position.y) + (0.65f * _modelScale);
                    if (_boardSfxSource != null && SealAudioBank.HoverboardThrow != null)
                    {
                        _boardSfxSource.pitch = 1.28f;
                        _boardSfxSource.PlayOneShot(SealAudioBank.HoverboardThrow, 0.7f);
                    }
                }
            }
        }

        // ===================== STATE 4: HOP BACK ONTO HOVERBOARD! =====================
        private void BeginMountHoverboard()
        {
            _state = SealMoveState.MountingHoverboard;
            _stateTimer = 0f;
            _boardStartPos = _parts.HoverboardRoot.transform.position;
            _boardLandRot = _parts.HoverboardRoot.transform.rotation;

            // Signature hoverboard power-on "BEEP-BEEP!"
            if (_boardSfxSource != null && SealAudioBank.HoverboardMount != null)
            {
                _boardSfxSource.pitch = 1.0f;
                _boardSfxSource.PlayOneShot(SealAudioBank.HoverboardMount, 0.95f);
            }
            Plugin.Log.LogInfo("[SealMod] Seal hopped back onto hoverboard!");
        }

        private void UpdateMountingState(float dt)
        {
            _stateTimer += dt;
            const float mountDur = 0.34f;
            float u = Mathf.Clamp01(_stateTimer / mountDur);
            float smooth = u * u * (3f - 2f * u);

            // Cute little celebratory hop from belly straight onto standing flippers!
            float hopArc = Mathf.Sin(u * Mathf.PI) * 0.42f;
            _parts.BodyPivot.localPosition = new Vector3(0f, Mathf.Lerp(0.25f, 0.25f, smooth) + hopArc, 0f);
            _parts.BodyPivot.localRotation = Quaternion.Euler(Mathf.Lerp(78f, 6f, smooth), 0f, 0f);
            _parts.TorsoTransform.localScale = Vector3.Lerp(_parts.TorsoTransform.localScale, Vector3.one, dt * 14f);

            // Flippers flare outward triumphantly!
            _parts.LeftFlipperPivot.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-55f, -18f, smooth));
            _parts.RightFlipperPivot.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(55f, 18f, smooth));
            _parts.LeftHindPivot.localRotation = Quaternion.Euler(Mathf.Lerp(-60f, 0f, smooth), -6f, 0f);
            _parts.RightHindPivot.localRotation = Quaternion.Euler(Mathf.Lerp(-60f, 0f, smooth), 6f, 0f);

            // Hoverboard glides cleanly right under the seal's feet!
            _parts.HoverboardRoot.transform.position = Vector3.Lerp(_boardStartPos, _parts.SealRoot.transform.position, smooth);
            _parts.HoverboardRoot.transform.rotation = Quaternion.Slerp(_boardLandRot, transform.rotation, smooth);
            _parts.HoverboardVisual.localPosition = new Vector3(0f, 0.16f, 0f);
            _parts.HoverboardVisual.localRotation = Quaternion.Slerp(_parts.HoverboardVisual.localRotation, Quaternion.identity, dt * 16f);

            if (_stateTimer >= mountDur)
            {
                _state = SealMoveState.Riding;
                _stateTimer = 0f;
                _stairCooldown = 0.85f;
                _crawlBlend = 0f;
                SnapHoverboardUnderSeal(0f, 0f);
            }
        }

        // ===================== DETACHED HOVERBOARD FLIGHT & BOUNCE PHYSICS =====================
        private void UpdateDetachedHoverboard(float dt)
        {
            if (!_boardLaunched || _state == SealMoveState.MountingHoverboard) return;

            if (_boardReturning)
            {
                _boardFlightTimer += dt;
                float u = Mathf.Clamp01(_boardFlightTimer / _boardFlightDuration);
                Vector3 dest = _parts.SealRoot.transform.position;
                Vector3 p = Vector3.Lerp(_boardStartPos, dest, u);
                float baseLine = Mathf.Lerp(_boardStartPos.y, dest.y, u);
                p.y = baseLine + Mathf.Sin(u * Mathf.PI) * 0.45f;
                _parts.HoverboardRoot.transform.position = p;
                _parts.HoverboardVisual.localRotation = Quaternion.Euler(0f, u * 720f, 0f);
                if (u >= 1f)
                {
                    _boardReturning = false;
                    BeginMountHoverboard();
                }
                return;
            }

            if (!_boardLanded)
            {
                _boardFlightTimer += dt;
                float u = Mathf.Clamp01(_boardFlightTimer / _boardFlightDuration);

                // Smooth quadratic Bezier arc from _boardStartPos -> peak -> _boardTargetPos!
                Vector3 p0 = _boardStartPos;
                Vector3 p2 = _boardTargetPos;
                Vector3 p1 = new Vector3((p0.x + p2.x) * 0.5f, _boardArcPeakY, (p0.z + p2.z) * 0.5f);
                float omt = 1f - u;
                Vector3 pos = omt * omt * p0 + 2f * omt * u * p1 + u * u * p2;

                _parts.HoverboardRoot.transform.position = pos;
                _parts.HoverboardVisual.localPosition = new Vector3(0f, 0.16f, 0f);
                _parts.HoverboardVisual.Rotate(_boardSpinEuler * dt, Space.Self);

                // Spin wheels wildly in mid-air too!
                if (_parts.WheelLeft != null) _parts.WheelLeft.Rotate(900f * dt, 0f, 0f, Space.Self);
                if (_parts.WheelRight != null) _parts.WheelRight.Rotate(900f * dt, 0f, 0f, Space.Self);

                if (u >= 1f)
                {
                    _boardLanded = true;
                    _boardBounceTimer = 0f;
                    _parts.HoverboardRoot.transform.position = _boardTargetPos;
                    _parts.HoverboardRoot.transform.rotation = _boardLandRot;
                    // Loud funny clatter sound on landing!
                    if (_boardSfxSource != null && SealAudioBank.HoverboardLand != null)
                    {
                        _boardSfxSource.pitch = UnityEngine.Random.Range(0.92f, 1.08f);
                        _boardSfxSource.PlayOneShot(SealAudioBank.HoverboardLand, 1.0f);
                    }
                }
            }
            else
            {
                // Cute damped bounce right after landing, then idle waiting on the landing!
                _boardBounceTimer += dt;
                if (_boardBounceTimer < 0.55f)
                {
                    float decay = Mathf.Exp(-_boardBounceTimer * 5.5f);
                    float bounce = Mathf.Abs(Mathf.Sin(_boardBounceTimer * 17f)) * 0.24f * decay;
                    float wobble = Mathf.Sin(_boardBounceTimer * 22f) * 26f * decay;
                    _parts.HoverboardVisual.localPosition = new Vector3(0f, 0.16f + bounce, 0f);
                    _parts.HoverboardVisual.localRotation = Quaternion.Euler(wobble, 0f, wobble * 0.6f);
                }
                else
                {
                    _parts.HoverboardVisual.localPosition = new Vector3(0f, 0.16f, 0f);
                    _parts.HoverboardVisual.localRotation = Quaternion.Slerp(_parts.HoverboardVisual.localRotation, Quaternion.identity, dt * 8f);
                }
            }
        }

        // ===================== EXPRESSIVE SEAL HEAD, EYEBROWS & JAW =====================
        private void UpdateHeadAndExpressions(float dt, bool caught)
        {
            if (_parts.HeadPivot == null) return;

            // When crawling on belly, crane head UP (-65 deg) so seal looks forward along the stairs!
            float baseHeadPitch = Mathf.Lerp(0f, -66f, _crawlBlend);
            float targetYaw = 0f;
            float targetPitch = baseHeadPitch;

            // Stare intensely at the player while chasing!!
            if ((IsChasingActive || caught) && _ai != null && _ai.PlayerHead != null)
            {
                Vector3 toPlayer = _ai.PlayerHead.position - _parts.HeadPivot.position;
                Vector3 localDir = _parts.TorsoTransform.InverseTransformDirection(toPlayer.normalized);
                targetYaw = Mathf.Clamp(Mathf.Atan2(localDir.x, localDir.z) * Mathf.Rad2Deg, -45f, 45f);
                float lookPitch = -Mathf.Asin(Mathf.Clamp(localDir.y, -0.7f, 0.7f)) * Mathf.Rad2Deg;
                targetPitch = Mathf.Clamp(baseHeadPitch + lookPitch * 0.55f, -75f, 25f);
            }
            else
            {
                // Cute curious looking around while patrolling!
                targetYaw = Mathf.Sin(Time.time * 1.1f) * 14f;
                targetPitch = baseHeadPitch + Mathf.Sin(Time.time * 2.1f) * 5f;
            }

            _parts.HeadPivot.localRotation = Quaternion.Slerp(
                _parts.HeadPivot.localRotation,
                Quaternion.Euler(targetPitch, targetYaw, 0f),
                dt * 9f
            );

            // Angry furrowed eyebrows during chase vs cute relaxed brows during patrol!
            bool angry = IsChasingActive || caught;
            float browAngle = angry ? 28f : -4f;
            float browY = angry ? 0.210f : 0.232f;
            if (_parts.BrowLeft != null && _parts.BrowRight != null)
            {
                _parts.BrowLeft.localRotation = Quaternion.Slerp(_parts.BrowLeft.localRotation, Quaternion.Euler(0f, 0f, -browAngle), dt * 10f);
                _parts.BrowRight.localRotation = Quaternion.Slerp(_parts.BrowRight.localRotation, Quaternion.Euler(0f, 0f, browAngle), dt * 10f);
                _parts.BrowLeft.localPosition = Vector3.Lerp(_parts.BrowLeft.localPosition, new Vector3(-0.115f, angry ? 0.220f : 0.242f, 0.242f), dt * 10f);
                _parts.BrowRight.localPosition = Vector3.Lerp(_parts.BrowRight.localPosition, new Vector3(0.115f, angry ? 0.220f : 0.242f, 0.242f), dt * 10f);
            }

            // Jaw opens when barking or catching player!
            if (_parts.JawPivot != null)
            {
                float jawOpen = 0f;
                if (caught) jawOpen = 28f + Mathf.Sin(Time.time * 22f) * 14f;
                else if (_barkMouthTimer > 0f) jawOpen = 32f * Mathf.Abs(Mathf.Sin(_barkMouthTimer * 18f));
                else if (IsChasingActive) jawOpen = 10f + Mathf.Sin(Time.time * 8f) * 5f;
                _parts.JawPivot.localRotation = Quaternion.Slerp(_parts.JawPivot.localRotation, Quaternion.Euler(jawOpen, 0f, 0f), dt * 18f);
            }
        }

        private void UpdateHoverboardHum(float dt, float horizSpeed, bool disabled)
        {
            if (_hoverHumSource == null || _hoverHumSource.clip == null) return;
            bool ridingActive = !disabled && _state == SealMoveState.Riding && gameObject.activeInHierarchy && Time.timeScale > 0.05f;
            float speedNorm = Mathf.Clamp01(horizSpeed / 5.5f);
            float targetVol = ridingActive ? (0.12f + speedNorm * 0.42f) : 0f;
            _hoverHumSource.volume = Mathf.MoveTowards(_hoverHumSource.volume, targetVol, dt * 3f);
            _hoverHumSource.pitch = Mathf.Lerp(0.75f, 1.55f, speedNorm);

            if (_hoverHumSource.volume > 0.01f)
            {
                if (!_hoverHumSource.isPlaying) _hoverHumSource.Play();
            }
            else if (_hoverHumSource.isPlaying)
            {
                _hoverHumSource.Pause();
            }
        }

        public void OnDestroy()
        {
            SealRigRegistry.Unregister(gameObject);
            if (_parts != null && _parts.HoverboardRoot != null)
                Destroy(_parts.HoverboardRoot);
        }
    }
}
