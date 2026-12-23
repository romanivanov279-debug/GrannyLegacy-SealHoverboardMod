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
    /// Features lifelike seal animation: realistic eyelid blinking, eye saccades, breathing,
    /// spring-damper belly jiggle physics, sniffing nose & twitching whiskers, belly-slapping idle fidgets,
    /// 168 BPM chase head-bob with wagging tongue, dual-gyro hoverboard steering,
    /// hilarious chase music, and full stairs hoverboard throw + belly-crawl + remount!
    /// </summary>
    public class SealHoverboardRig : MonoBehaviour
    {
        public SealHoverboardRig(IntPtr ptr) : base(ptr) { }

        private AI_Granny _ai;
        private NavMeshAgent _agent;
        private SealVisualParts _parts;
        private bool _isDecorativeOnly;
        private bool _isRagdollStyle;
        private bool _initialized;

        private readonly HashSet<int> _ourRendererIds = new HashSet<int>();
        private float _hideScanTimer;
        private float _floorLocalY;
        private float _modelScale = 1.0f;

        // Movement & inertia tracking
        private Vector3 _prevPos;
        private float _prevYaw;
        private Vector3 _smoothVel;
        private float _prevForwardSpeed;
        private float _smoothYawRate;
        private float _wheelAngleL;
        private float _wheelAngleR;
        private float _ridePhase;
        private float _attackAnimTimer;
        private float _barkMouthTimer;

        // ===== 4-PHASE FLIPPER KNOCKOUT COMBO STATE =====
        private bool _koActive;
        private bool _koIsDemo;
        private bool _koUnderBed;
        private float _koTimer;
        private float _koDuration = 1.18f;
        private bool _koHit1Fired;
        private bool _koHit2Fired;
        private bool _koSlamFired;
        private float _impactBurstTimer;
        private float _impactBurstDuration = 0.24f;
        private float _impactBurstScale = 1.0f;
        private Vector3 _impactBurstLocalPos;

        // ===== v2.0.0 MEGA EDITION VFX & CAMERA PUNCH =====
        private SealVfxPool _vfxPool;
        private float _trailEmitTimer;
        private float _driftSfxCooldown;
        private float _camPunchRoll;
        private float _camPunchPitch;

        // ===== LIFELIKE ANIMATION STATE =====
        // 1. Realistic Eyelid Blinking (single & occasional double-blink!)
        private float _nextBlinkTimer = 2.4f;
        private float _blinkProgress = -1f; // -1 = not blinking, 0..1 = blink cycle
        private int _blinksRemaining;

        // 2. Breathing & Spring-Damper Belly Jiggle Physics!
        private float _breathPhase;
        private float _bellyJigglePos;
        private float _bellyJiggleVel;

        // 3. Cute Sniffing & Whisker Twitching!
        private float _nextSniffTimer = 2.0f;
        private float _sniffTimeLeft;

        // 4. Eye Saccades (living eyes glancing around!)
        private float _nextSaccadeTimer = 1.2f;
        private Vector2 _eyeTargetOffset;
        private Vector2 _eyeCurrentOffset;

        // 5. Adorable Idle Fidgets: Curious Head Tilt & Viral Seal Belly-Slapping!
        private float _nextFidgetTimer = 2.1f;
        private float _bellySlapTimer;
        private float _lastBellySlapPulse;
        private float _headTiltTimer;
        private float _headTiltTargetDeg;
        private float _currentHeadTiltDeg;

        // Stairs + Hoverboard Throw State Machine
        private SealMoveState _state = SealMoveState.Riding;
        private float _stateTimer;
        private float _stairCooldown;
        private float _slopeAccumTimer;
        private float _flatFloorTimer;
        private bool _crawlingUp;
        private float _crawlPhase;
        private float _lastSlapHalfCycle;
        private float _crawlBlend;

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
        private static int _musicVolumeMode = 1;

        // Reliable Windows hotkeys via user32 (F8 = demo throw, F9 = music volume, F11 = fullscreen toggle)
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

            MeasureOriginalBounds(out float localMinY, out Vector3 invScale, out float origHeight);
            _floorLocalY = localMinY;
            _modelScale = origHeight > 0.5f ? Mathf.Clamp((origHeight * 0.80f) / 1.68f, 1.05f, 2.75f) : 2.35f;

            string suffix = decorativeOnly ? (ragdollStyle ? "Ragdoll" : "Menu") : "Live";
            _parts = SealModelBuilder.BuildSealAndHoverboard(gameObject, suffix);

            _parts.SealRoot.transform.localPosition = new Vector3(0f, _floorLocalY, 0f);
            _parts.SealRoot.transform.localScale = invScale * _modelScale;
            _parts.HoverboardRoot.transform.localScale = Vector3.one * _modelScale;

            foreach (var r in _parts.AllSealRenderers) if (r != null) _ourRendererIds.Add(r.GetInstanceID());
            foreach (var r in _parts.AllBoardRenderers) if (r != null) _ourRendererIds.Add(r.GetInstanceID());

            HideOriginalGrannyRenderers();

            if (_isRagdollStyle)
            {
                _parts.BodyPivot.localPosition = new Vector3(0f, 0.35f, 0f);
                _parts.BodyPivot.localRotation = Quaternion.Euler(82f, 25f, 18f);
                // Close eyes when knocked out!
                if (_parts.EyelidLeftPivot != null) _parts.EyelidLeftPivot.localRotation = Quaternion.Euler(58f, 0f, 0f);
                if (_parts.EyelidRightPivot != null) _parts.EyelidRightPivot.localRotation = Quaternion.Euler(58f, 0f, 0f);
                _parts.HoverboardRoot.transform.position = transform.position + transform.right * (0.95f * _modelScale) + Vector3.up * 0.05f;
                _parts.HoverboardRoot.transform.rotation = Quaternion.Euler(14f, transform.eulerAngles.y + 52f, 175f);
                if (_parts.HoverLight != null) _parts.HoverLight.intensity = 0.3f;
                return;
            }

            if (!_isDecorativeOnly)
            {
                SetupAudioSources();
                Shader lit = SealModelBuilder.FindLitShader(gameObject);
                Shader unlit = SealModelBuilder.FindUnlitShader(lit);
                _vfxPool = new SealVfxPool(suffix, 52, unlit, lit, SealModelBuilder.GetSharedSphereMesh());
            }
            else
            {
                // Lightweight SFX source + star/spark VFX on Menu seal too so F7 Knockout Demo shines!
                var sfxGo = new GameObject("SealMenuSfxSource");
                sfxGo.transform.SetParent(_parts.SealRoot.transform, false);
                _sfxSource = sfxGo.AddComponent<AudioSource>();
                _sfxSource.playOnAwake = false;
                _sfxSource.spatialBlend = 0f;
                _sfxSource.volume = 0.95f;
                Shader lit = SealModelBuilder.FindLitShader(gameObject);
                Shader unlit = SealModelBuilder.FindUnlitShader(lit);
                _vfxPool = new SealVfxPool("Menu", 24, unlit, lit, SealModelBuilder.GetSharedStarMesh());
            }

            _prevPos = transform.position;
            _prevYaw = transform.eulerAngles.y;
            SnapHoverboardUnderSeal(0f, 0f, 0f);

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
            var musicGo = new GameObject("SealChaseMusicSource");
            musicGo.transform.SetParent(_parts.SealRoot.transform, false);
            _chaseMusicSource = musicGo.AddComponent<AudioSource>();
            _chaseMusicSource.clip = SealAudioBank.ChaseMusic;
            _chaseMusicSource.loop = true;
            _chaseMusicSource.playOnAwake = false;
            _chaseMusicSource.spatialBlend = 0f;
            _chaseMusicSource.priority = 0;
            _chaseMusicSource.volume = 0f;

            _hoverHumSource = _parts.HoverboardRoot.AddComponent<AudioSource>();
            _hoverHumSource.clip = SealAudioBank.HoverboardHum;
            _hoverHumSource.loop = true;
            _hoverHumSource.playOnAwake = false;
            _hoverHumSource.spatialBlend = 1f;
            _hoverHumSource.minDistance = 2.0f * _modelScale;
            _hoverHumSource.maxDistance = 20f * _modelScale;
            _hoverHumSource.rolloffMode = AudioRolloffMode.Linear;
            _hoverHumSource.volume = 0f;

            var sfxGo = new GameObject("SealSfxSource");
            sfxGo.transform.SetParent(_parts.SealRoot.transform, false);
            _sfxSource = sfxGo.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0.85f;
            _sfxSource.minDistance = 2.5f * _modelScale;
            _sfxSource.maxDistance = 28f * _modelScale;
            _sfxSource.volume = 0.95f;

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
            if (rends != null)
            {
                for (int i = 0; i < rends.Length; i++)
                {
                    var r = rends[i];
                    if (r == null) continue;
                    if (_ourRendererIds.Contains(r.GetInstanceID())) continue;
                    if (IsInsideSealModHierarchy(r.transform)) continue;
                    if (r.enabled) r.enabled = false;
                }
            }
            // Also explicitly hide Granny's wooden bat so ONLY the seal's flippers hit the player!
            if (_ai != null && _ai.Bats != null)
            {
                var batRends = _ai.Bats.GetComponentsInChildren<Renderer>(true);
                if (batRends != null)
                {
                    for (int i = 0; i < batRends.Length; i++)
                    {
                        if (batRends[i] != null && batRends[i].enabled) batRends[i].enabled = false;
                    }
                }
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
            _koActive = false;
            _koTimer = 0f;
            _impactBurstTimer = 0f;
            if (_parts.ImpactBurstRoot != null) _parts.ImpactBurstRoot.gameObject.SetActive(false);
            _prevPos = transform.position;
            SnapHoverboardUnderSeal(0f, 0f, 0f);
            HideOriginalGrannyRenderers();
        }

        public void TriggerKnockoutAttack(bool underBed, bool isDemo = false)
        {
            if (!_initialized || _parts == null || _isRagdollStyle) return;
            // Don't double-restart if already mid-combo (e.g. SmackTimer + GrannyCaughtYou firing same frame)
            if (_koActive && _koTimer < 0.75f && !isDemo) return;

            _koActive = true;
            _koIsDemo = isDemo;
            _koUnderBed = underBed;
            _koTimer = 0f;
            _koHit1Fired = false;
            _koHit2Fired = false;
            _koSlamFired = false;
            _attackAnimTimer = 2.0f;

            // Match Granny's actual jumpscare clip duration when available
            _koDuration = 1.15f;
            try
            {
                if (_ai != null)
                {
                    var clip = underBed ? _ai.UnderBed : _ai.JumpscarePlayer;
                    if (clip != null && clip.length > 0.5f)
                        _koDuration = Mathf.Clamp(clip.length, 0.90f, 1.50f);
                }
            }
            catch { }

            // Immediately hide Granny's bat/meshes & recall hoverboard cleanly under the seal for the dramatic wheelie!
            HideOriginalGrannyRenderers();
            if (!_isDecorativeOnly && _state != SealMoveState.Riding)
            {
                _state = SealMoveState.Riding;
                _crawlBlend = 0f;
                _boardLaunched = false;
                _boardLanded = false;
                _boardReturning = false;
            }
            SnapHoverboardUnderSeal(-16f, 0f, 0f);

            // Opening angry battle bark!
            PlayBark();
            AddBellyJiggleImpulse(2.2f);
            Plugin.Log.LogInfo($"[SealMod] FLIPPER KNOCKOUT COMBO started! (underBed={underBed}, demo={isDemo}, dur={_koDuration:F2}s)");
        }

        public void OnKnockoutImpactConfirmed()
        {
            if (!_initialized || _parts == null) return;
            if (!_koActive)
            {
                TriggerKnockoutAttack(underBed: false, isDemo: false);
            }
            // Guarantee the mega-slam KO impact & audio fire right on the knockout frame!
            if (!_koSlamFired)
            {
                FireKnockoutMegaSlamImpact();
            }
        }

        private void PlayPunchSfx(AudioClip clip, float pitch, float volume)
        {
            if (_sfxSource == null || clip == null) return;
            float prevBlend = _sfxSource.spatialBlend;
            _sfxSource.spatialBlend = 0.12f; // Loud & visceral right in player's face!
            _sfxSource.pitch = pitch;
            _sfxSource.PlayOneShot(clip, volume);
            _sfxSource.spatialBlend = prevBlend;
        }

        private void TriggerImpactBurst(Vector3 localPos, float scale, float duration)
        {
            if (_parts.ImpactBurstRoot == null) return;
            _impactBurstLocalPos = localPos;
            _impactBurstScale = scale;
            _impactBurstDuration = duration;
            _impactBurstTimer = duration;
            _parts.ImpactBurstRoot.localPosition = localPos;
            _parts.ImpactBurstRoot.gameObject.SetActive(true);
        }

        private void FireKnockoutMegaSlamImpact()
        {
            _koSlamFired = true;
            PlayPunchSfx(SealAudioBank.SealKnockoutSlam ?? SealAudioBank.SealFlipperSlap, 1.0f, 1.0f);
            TriggerImpactBurst(new Vector3(0f, 1.08f, 0.78f), 1.75f, 0.36f);
            AddBellyJiggleImpulse(4.5f);
            ApplyCameraPunch(0f, 16f);
            if (_vfxPool != null && _parts.ImpactBurstRoot != null)
            {
                _vfxPool.EmitBurst(_parts.ImpactBurstRoot.position, 14, new Color(1.0f, 0.85f, 0.18f), 4.2f * _modelScale, 0.18f * _modelScale, 0.55f, -5f, 3.0f);
            }
        }

        private void ApplyCameraPunch(float rollDeg, float pitchDeg)
        {
            _camPunchRoll = Mathf.Clamp(_camPunchRoll + rollDeg, -24f, 24f);
            _camPunchPitch = Mathf.Clamp(_camPunchPitch + pitchDeg, -18f, 22f);
        }

        private void UpdateCameraPunch(float dt)
        {
            if (Mathf.Abs(_camPunchRoll) < 0.05f && Mathf.Abs(_camPunchPitch) < 0.05f) return;
            _camPunchRoll = Mathf.Lerp(_camPunchRoll, 0f, Mathf.Clamp01(dt * 9f));
            _camPunchPitch = Mathf.Lerp(_camPunchPitch, 0f, Mathf.Clamp01(dt * 9f));
            try
            {
                if (!_isDecorativeOnly && Camera.main != null && _koActive)
                {
                    Camera.main.transform.localRotation *= Quaternion.Euler(_camPunchPitch * dt * 5f, 0f, _camPunchRoll * dt * 5f);
                }
            }
            catch { }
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
            _barkMouthTimer = 0.58f;
            AddBellyJiggleImpulse(1.4f);
            if (_sfxSource != null && SealAudioBank.SealBark != null)
            {
                _sfxSource.pitch = UnityEngine.Random.Range(0.92f, 1.12f);
                _sfxSource.PlayOneShot(SealAudioBank.SealBark, 1.0f);
            }
        }

        private void AddBellyJiggleImpulse(float impulse)
        {
            _bellyJiggleVel = Mathf.Clamp(_bellyJiggleVel + impulse, -4.5f, 4.5f);
        }

        public void Update()
        {
            if (!_initialized || _parts == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0.00001f) return;

            _hideScanTimer -= dt;
            if (_hideScanTimer <= 0f)
            {
                _hideScanTimer = 0.45f;
                HideOriginalGrannyRenderers();
            }

            if (_isRagdollStyle) return;

            if (_isDecorativeOnly)
            {
                if (_vfxPool != null) _vfxPool.Update(dt);
                if (_koActive)
                {
                    UpdateBreathingAndBellyJiggle(dt, 0f);
                    UpdateKnockoutAttack(dt);
                    UpdateImpactBurstVisuals(dt);
                }
                else
                {
                    UpdateMenuDecorative(dt);
                    UpdateImpactBurstVisuals(dt);
                }
                return;
            }

            if (_vfxPool != null) _vfxPool.Update(dt);
            if (_driftSfxCooldown > 0f) _driftSfxCooldown -= dt;
            UpdateCameraPunch(dt);

            bool grannyVisible = gameObject.activeInHierarchy;
            if (_parts.HoverboardRoot != null && _parts.HoverboardRoot.activeSelf != grannyVisible)
                _parts.HoverboardRoot.SetActive(grannyVisible);

            if (!_loggedFirstLiveTick)
            {
                _loggedFirstLiveTick = true;
                Plugin.Log.LogInfo($"[SealMod] First Live Update tick! pos={transform.position}, hasAgent={_agent != null}, agentSpeed={(_agent != null ? _agent.speed : 0f):F2}");
            }

            // Hotkeys: F8 = demo hoverboard throw, F9 = chase music volume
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

            // Compute actual world velocity, acceleration & turning rate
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
            if (rawVel.sqrMagnitude > 2500f * _modelScale) rawVel = Vector3.zero;
            _smoothVel = Vector3.Lerp(_smoothVel, rawVel, Mathf.Clamp01(dt * 12f));

            float curYaw = transform.eulerAngles.y;
            float yawRate = Mathf.DeltaAngle(_prevYaw, curYaw) / dt;
            _smoothYawRate = Mathf.Lerp(_smoothYawRate, yawRate, Mathf.Clamp01(dt * 10f));
            _prevPos = curPos;
            _prevYaw = curYaw;

            Vector3 horizVel = new Vector3(_smoothVel.x, 0f, _smoothVel.z);
            float horizSpeed = horizVel.magnitude;
            float forwardSpeed = Vector3.Dot(horizVel, transform.forward);

            // Acceleration impulse into belly jiggle!
            float accel = (forwardSpeed - _prevForwardSpeed) / dt;
            _prevForwardSpeed = forwardSpeed;
            if (Mathf.Abs(accel) > 6f)
                AddBellyJiggleImpulse(Mathf.Clamp(-accel * 0.04f, -0.8f, 0.8f));

            UpdateChaseAndMusic(dt);
            UpdateHoverboardLights(dt);

            if (_stairCooldown > 0f) _stairCooldown -= dt;
            if (_barkCooldown > 0f) _barkCooldown -= dt;
            if (_barkMouthTimer > 0f) _barkMouthTimer -= dt;
            if (_attackAnimTimer > 0f) _attackAnimTimer -= dt;

            bool caught = (_ai != null && _ai.CaughtPlayer) || (_ai != null && _ai.PlayerStatus != null && _ai.PlayerStatus.IsJumpscared);
            bool disabled = _ai != null && (_ai.IsDying || !gameObject.activeInHierarchy);
            if (caught && !_koActive && _attackAnimTimer <= 0f)
            {
                TriggerKnockoutAttack(underBed: false, isDemo: false);
            }

            // Update organic life layers (breathing, belly jiggle, blinking, sniffing, idle fidgets!)
            UpdateBreathingAndBellyJiggle(dt, horizSpeed);

            if (_koActive)
            {
                // Keep Granny's bat 100% hidden every frame during the knockout animation!
                HideOriginalGrannyRenderers();
                UpdateKnockoutAttack(dt);
                UpdateImpactBurstVisuals(dt);
                UpdateHoverboardHum(dt, 4.5f, disabled);
                return;
            }

            UpdateImpactBurstVisuals(dt);
            UpdateBlinkingAndEyeSaccades(dt, caught);
            UpdateSniffAndWhiskers(dt, horizSpeed);
            UpdateIdleFidgets(dt, horizSpeed < 0.35f && _state == SealMoveState.Riding && !IsChasingActive && !caught);

            switch (_state)
            {
                case SealMoveState.Riding:
                    UpdateRidingState(dt, horizSpeed, forwardSpeed, _smoothYawRate, disabled, caught);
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

            if (_state != SealMoveState.Riding)
            {
                UpdateDetachedHoverboard(dt);
            }

            UpdateHeadAndExpressions(dt, caught, horizSpeed);
            UpdateHoverboardHum(dt, horizSpeed, disabled);
        }

        // ===================== EPIC 4-PHASE FLIPPER KNOCKOUT ANIMATION! =====================
        private void UpdateKnockoutAttack(float dt)
        {
            _koTimer += dt;
            float u = _koTimer / Mathf.Max(0.75f, _koDuration);
            float t = Time.time;

            // Default pose values sculpted across the 4 cinematic phases
            Vector3 bodyPos = new Vector3(0f, 0.25f, 0f);
            Vector3 bodyEuler = Vector3.zero;
            Vector3 upperEuler = Vector3.zero;
            Vector3 torsoScale = Vector3.one;
            Vector3 neckEuler = Vector3.zero;
            Vector3 headEuler = Vector3.zero;
            Vector3 leftFlipEuler = new Vector3(10f, -15f, 40f);
            Vector3 rightFlipEuler = new Vector3(10f, 15f, -40f);
            Vector3 leftTipEuler = Vector3.zero;
            Vector3 rightTipEuler = Vector3.zero;
            float boardPitch = 0f;
            float boardRoll = 0f;
            float boardDiff = 0f;
            float wheelSpinSpeed = 680f;
            float jawOpen = 30f;
            float browAngryDeg = 44f;
            float lidDeg = -86f; // Wide intense psycho eyes!
            bool wagTongue = true;

            float underBedPitchOffset = _koUnderBed ? 26f : 0f;

            if (u < 0.24f)
            {
                // PHASE 1: DRAMATIC HOVERBOARD WHEELIE & BOXER WIND-UP!
                float p = Mathf.Clamp01(u / 0.24f);
                float ease = 1f - (1f - p) * (1f - p);

                boardPitch = Mathf.Lerp(0f, -22f, ease); // Hoverboard pops a wheelie!
                boardDiff = Mathf.Lerp(0f, 12f, ease);
                bodyPos = new Vector3(0f, 0.25f + 0.08f * ease, -0.10f * ease);
                bodyEuler = new Vector3(underBedPitchOffset - 18f * ease, 0f, -8f * ease);
                upperEuler = new Vector3(-12f * ease, 54f * ease, -10f * ease); // Coils way back right!
                torsoScale = new Vector3(1f - 0.06f * ease, 1f + 0.11f * ease, 1f - 0.04f * ease);
                neckEuler = new Vector3(4f * ease, -24f * ease, 6f * ease);
                headEuler = new Vector3(-6f * ease, -24f * ease, 0f); // Eyes STAY locked on player!

                // Right flipper (+X) winds WAY BACKWARD (+Y) & HIGH (+Z); Left flipper (-X) braces forward (+Y)!
                rightFlipEuler = new Vector3(Mathf.Lerp(10f, -24f, ease), Mathf.Lerp(-15f, 64f, ease), Mathf.Lerp(-40f, 52f, ease));
                rightTipEuler = new Vector3(0f, 26f * ease, 18f * ease);
                leftFlipEuler = new Vector3(Mathf.Lerp(10f, 18f, ease), Mathf.Lerp(15f, 36f, ease), Mathf.Lerp(40f, -14f, ease));
                leftTipEuler = new Vector3(0f, -12f * ease, -10f * ease);
                jawOpen = 38f * ease;
            }
            else if (u < 0.44f)
            {
                // PHASE 2A: EXPLOSIVE RIGHT FLIPPER CROSS-SLAP RIGHT ACROSS THE SCREEN!
                float p = Mathf.Clamp01((u - 0.24f) / 0.20f);
                float snap = 1f - Mathf.Pow(1f - p, 3f);

                if (!_koHit1Fired && u >= 0.29f)
                {
                    _koHit1Fired = true;
                    PlayPunchSfx(SealAudioBank.SealFlipperSlap ?? SealAudioBank.SealCrawlSlap, 0.96f, 1.0f);
                    TriggerImpactBurst(new Vector3(-0.14f, 1.14f, 0.56f), 1.15f, 0.24f);
                    AddBellyJiggleImpulse(4.0f);
                    ApplyCameraPunch(-14f, 4f);
                    if (_vfxPool != null && _parts.ImpactBurstRoot != null)
                        _vfxPool.EmitBurst(_parts.ImpactBurstRoot.position, 8, new Color(1.0f, 0.65f, 0.15f), 3.0f * _modelScale, 0.14f * _modelScale, 0.38f, -4f, 2.8f);
                }

                boardPitch = Mathf.Lerp(-22f, 14f, snap);
                boardRoll = Mathf.Lerp(0f, -12f, snap);
                bodyPos = new Vector3(0f, 0.25f + 0.04f * (1f - snap), Mathf.Lerp(-0.10f, 0.26f, snap));
                bodyEuler = new Vector3(underBedPitchOffset + Mathf.Lerp(-18f, 22f, snap), 0f, Mathf.Lerp(-8f, 14f, snap));
                upperEuler = new Vector3(Mathf.Lerp(-12f, 16f, snap), Mathf.Lerp(54f, -62f, snap), Mathf.Lerp(-10f, 14f, snap));
                torsoScale = new Vector3(1f + 0.10f * Mathf.Sin(p * Mathf.PI), 1f - 0.08f * Mathf.Sin(p * Mathf.PI), 1f + 0.08f * Mathf.Sin(p * Mathf.PI));
                neckEuler = new Vector3(0f, Mathf.Lerp(-24f, 28f, snap), -8f * snap);
                headEuler = new Vector3(4f * snap, Mathf.Lerp(-24f, 28f, snap), 0f);

                // Right flipper (+X) whips FORWARD (-Y) straight across camera! Left flipper (-X) coils BACKWARD (-Y) for Hit 2!
                rightFlipEuler = new Vector3(Mathf.Lerp(-24f, 14f, snap), Mathf.Lerp(64f, -86f, snap), Mathf.Lerp(52f, 12f, snap));
                rightTipEuler = new Vector3(0f, Mathf.Lerp(26f, -34f, snap), -14f * snap);
                leftFlipEuler = new Vector3(Mathf.Lerp(18f, -24f, snap), Mathf.Lerp(36f, -64f, snap), Mathf.Lerp(-14f, -52f, snap));
                leftTipEuler = new Vector3(0f, -24f * snap, -18f * snap);
                jawOpen = 26f + 12f * (1f - p);
                lidDeg = -52f; // Fierce impact squint!
            }
            else if (u < 0.64f)
            {
                // PHASE 2B: LIGHTNING LEFT FLIPPER BACKHAND COUNTER-SLAP!
                float p = Mathf.Clamp01((u - 0.44f) / 0.20f);
                float snap = 1f - Mathf.Pow(1f - p, 3f);

                if (!_koHit2Fired && u >= 0.49f)
                {
                    _koHit2Fired = true;
                    PlayPunchSfx(SealAudioBank.SealFlipperSlap ?? SealAudioBank.SealCrawlSlap, 1.15f, 1.0f);
                    TriggerImpactBurst(new Vector3(0.14f, 1.18f, 0.56f), 1.25f, 0.24f);
                    AddBellyJiggleImpulse(-4.2f);
                    ApplyCameraPunch(16f, 4f);
                    if (_vfxPool != null && _parts.ImpactBurstRoot != null)
                        _vfxPool.EmitBurst(_parts.ImpactBurstRoot.position, 9, new Color(1.0f, 0.55f, 0.15f), 3.2f * _modelScale, 0.15f * _modelScale, 0.38f, -4f, 2.8f);
                }

                boardPitch = Mathf.Lerp(14f, 18f, snap);
                boardRoll = Mathf.Lerp(-12f, 14f, snap);
                bodyPos = new Vector3(0f, 0.26f, Mathf.Lerp(0.22f, 0.29f, snap));
                bodyEuler = new Vector3(underBedPitchOffset + 20f, 0f, Mathf.Lerp(14f, -15f, snap));
                upperEuler = new Vector3(14f, Mathf.Lerp(-62f, 64f, snap), Mathf.Lerp(14f, -14f, snap));
                torsoScale = new Vector3(1f + 0.11f * Mathf.Sin(p * Mathf.PI), 1f - 0.08f * Mathf.Sin(p * Mathf.PI), 1f + 0.09f * Mathf.Sin(p * Mathf.PI));
                neckEuler = new Vector3(0f, Mathf.Lerp(28f, -30f, snap), 10f * snap);
                headEuler = new Vector3(5f, Mathf.Lerp(28f, -30f, snap), 0f);

                // Left flipper (-X) whips FORWARD (+Y) across face! Right flipper swings back ready to raise overhead!
                leftFlipEuler = new Vector3(Mathf.Lerp(-24f, 14f, snap), Mathf.Lerp(-64f, 86f, snap), Mathf.Lerp(-52f, -12f, snap));
                leftTipEuler = new Vector3(0f, Mathf.Lerp(-24f, 34f, snap), 14f * snap);
                rightFlipEuler = new Vector3(Mathf.Lerp(14f, -20f, snap), Mathf.Lerp(-86f, 24f, snap), Mathf.Lerp(12f, 52f, snap));
                jawOpen = 34f;
                lidDeg = -48f;
            }
            else if (u < 0.78f)
            {
                // PHASE 3A: OVERHEAD DOUBLE-FLIPPER LEAP WIND-UP (HULK SMASH POSE!)
                float p = Mathf.Clamp01((u - 0.64f) / 0.14f);
                float ease = 1f - (1f - p) * (1f - p);

                boardPitch = Mathf.Lerp(18f, -22f, ease);
                bodyPos = new Vector3(0f, 0.25f + 0.18f * ease, Mathf.Lerp(0.26f, -0.04f, ease));
                bodyEuler = new Vector3(underBedPitchOffset + Mathf.Lerp(20f, -11f, ease), 0f, 0f);
                upperEuler = new Vector3(Mathf.Lerp(14f, -12f, ease), Mathf.Lerp(64f, 0f, ease), 0f);
                torsoScale = new Vector3(1f - 0.08f * ease, 1f + 0.15f * ease, 1f - 0.06f * ease);
                neckEuler = new Vector3(-6f * ease, 0f, 0f);
                headEuler = new Vector3(-8f * ease, 0f, 0f);

                // BOTH flippers shoot HIGH OVERHEAD clearly visible above the head before slamming down!
                leftFlipEuler = new Vector3(Mathf.Lerp(14f, -10f, ease), Mathf.Lerp(86f, 12f, ease), Mathf.Lerp(-12f, -82f, ease));
                rightFlipEuler = new Vector3(Mathf.Lerp(-20f, -10f, ease), Mathf.Lerp(24f, -12f, ease), Mathf.Lerp(52f, 82f, ease));
                leftTipEuler = new Vector3(0f, 0f, -20f * ease);
                rightTipEuler = new Vector3(0f, 0f, 20f * ease);
                jawOpen = 44f; // Huge battle roar!
                lidDeg = -90f; // Crazy wide eyes right before the knockout slam!
            }
            else if (u < 1.02f)
            {
                // PHASE 3B: DOUBLE-FLIPPER MEGA-SMACK KNOCKOUT BLOW STRAIGHT INTO THE CAMERA!
                float p = Mathf.Clamp01((u - 0.78f) / 0.18f);
                float slam = 1f - Mathf.Pow(1f - p, 4f); // Ultra-fast impact acceleration!

                if (!_koSlamFired && u >= 0.82f)
                {
                    FireKnockoutMegaSlamImpact();
                }

                boardPitch = Mathf.Lerp(-22f, 20f, slam);
                bodyPos = new Vector3(0f, Mathf.Lerp(0.43f, 0.22f, slam), Mathf.Lerp(-0.04f, 0.42f, slam));
                bodyEuler = new Vector3(underBedPitchOffset + Mathf.Lerp(-11f, 22f, slam), 0f, Mathf.Sin(t * 55f) * 3.5f * (1f - p));
                upperEuler = new Vector3(Mathf.Lerp(-12f, 20f, slam), 0f, 0f);
                float squash = Mathf.Sin(p * Mathf.PI);
                torsoScale = new Vector3(1f + 0.16f * squash, 1f - 0.15f * squash, 1f + 0.14f * squash);
                neckEuler = new Vector3(6f * slam, 0f, 0f);
                headEuler = new Vector3(6f * slam, 0f, 0f);

                // BOTH flippers slam FORWARD right into the player's eyes (negative Z/positive Z keeps them lifted at camera height!)
                leftFlipEuler = new Vector3(Mathf.Lerp(-10f, -32f, slam), Mathf.Lerp(12f, 76f, slam), Mathf.Lerp(-82f, -16f, slam));
                rightFlipEuler = new Vector3(Mathf.Lerp(-10f, -32f, slam), Mathf.Lerp(-12f, -76f, slam), Mathf.Lerp(82f, 16f, slam));
                leftTipEuler = new Vector3(0f, 26f * slam, 10f * slam);
                rightTipEuler = new Vector3(0f, -26f * slam, -10f * slam);
                jawOpen = Mathf.Lerp(44f, 20f, slam);
                lidDeg = -34f; // Intense impact squint!
            }
            else if (u < 1.55f)
            {
                // PHASE 4: SMUG VICTORY BOUNCE & CHEEKY BELLY-PAT AS PLAYER BLACKS OUT!
                float p = Mathf.Clamp01((u - 1.02f) / 0.53f);
                float rebound = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, p * 2.5f));
                float victorySlap = Mathf.Sin(t * 26f);

                boardPitch = Mathf.Lerp(22f, 0f, rebound);
                wheelSpinSpeed = Mathf.Lerp(680f, 60f, rebound);
                bodyPos = new Vector3(0f, 0.25f + Mathf.Abs(Mathf.Sin(t * 10f)) * 0.025f, Mathf.Lerp(0.38f, 0.04f, rebound));
                bodyEuler = new Vector3(Mathf.Lerp(28f, -4f, rebound), 0f, Mathf.Sin(t * 7f) * 6f);
                upperEuler = new Vector3(Mathf.Lerp(30f, -6f, rebound), Mathf.Sin(t * 6f) * 10f, 0f);
                neckEuler = new Vector3(0f, 0f, Mathf.Sin(t * 8f) * 14f); // Cheeky victory head tilt!
                headEuler = new Vector3(-4f, 0f, 0f);

                // Triumphant belly-pats (curled forward onto belly: Left +Y, Right -Y)!
                float inAng = 36f + victorySlap * 20f;
                leftFlipEuler = new Vector3(14f, inAng, 38f + victorySlap * 10f);
                rightFlipEuler = new Vector3(14f, -inAng, -38f - victorySlap * 10f);
                jawOpen = 22f; // Big happy victory grin with wagging tongue!
                browAngryDeg = Mathf.Lerp(44f, -8f, rebound);
                lidDeg = -58f; // Happy smug squint!
            }
            else
            {
                // End knockout sequence cleanly (returns to menu idle or resets when next day respawns!)
                _koActive = false;
                if (_parts.ImpactBurstRoot != null) _parts.ImpactBurstRoot.gameObject.SetActive(false);
                return;
            }

            // Apply transforms cleanly
            _parts.BodyPivot.localPosition = bodyPos;
            _parts.BodyPivot.localRotation = Quaternion.Euler(bodyEuler);
            _parts.TorsoTransform.localScale = torsoScale;
            if (_parts.UpperBodyPivot != null) _parts.UpperBodyPivot.localRotation = Quaternion.Euler(upperEuler);
            if (_parts.NeckPivot != null) _parts.NeckPivot.localRotation = Quaternion.Euler(neckEuler);
            if (_parts.HeadPivot != null) _parts.HeadPivot.localRotation = Quaternion.Euler(headEuler);

            if (_parts.LeftFlipperPivot != null) _parts.LeftFlipperPivot.localRotation = Quaternion.Euler(leftFlipEuler);
            if (_parts.RightFlipperPivot != null) _parts.RightFlipperPivot.localRotation = Quaternion.Euler(rightFlipEuler);
            if (_parts.LeftFlipperTip != null) _parts.LeftFlipperTip.localRotation = Quaternion.Euler(leftTipEuler);
            if (_parts.RightFlipperTip != null) _parts.RightFlipperTip.localRotation = Quaternion.Euler(rightTipEuler);

            if (_parts.LeftHindPivot != null) _parts.LeftHindPivot.localRotation = Quaternion.Euler(-boardPitch * 0.5f, -6f, 0f);
            if (_parts.RightHindPivot != null) _parts.RightHindPivot.localRotation = Quaternion.Euler(-boardPitch * 0.5f, 6f, 0f);
            if (_parts.TailPivot != null) _parts.TailPivot.localRotation = Quaternion.Euler(0f, Mathf.Sin(t * 28f) * 28f, 0f);

            // Face expressions: furious V-brows, locked eyes, flaring whiskers, open roaring mouth + wagging tongue!
            if (_parts.EyelidLeftPivot != null) _parts.EyelidLeftPivot.localRotation = Quaternion.Euler(lidDeg, 0f, 0f);
            if (_parts.EyelidRightPivot != null) _parts.EyelidRightPivot.localRotation = Quaternion.Euler(lidDeg, 0f, 0f);
            if (_parts.EyeLeftPivot != null) _parts.EyeLeftPivot.localRotation = Quaternion.identity;
            if (_parts.EyeRightPivot != null) _parts.EyeRightPivot.localRotation = Quaternion.identity;

            if (_parts.BrowLeft != null && _parts.BrowRight != null)
            {
                float bY = browAngryDeg > 10f ? 0.194f : 0.214f;
                Vector3 bScale = browAngryDeg > 10f ? new Vector3(1.38f, 1.42f, 1.2f) : Vector3.one;
                _parts.BrowLeft.localRotation = Quaternion.Euler(0f, 0f, -browAngryDeg);
                _parts.BrowRight.localRotation = Quaternion.Euler(0f, 0f, browAngryDeg);
                _parts.BrowLeft.localPosition = new Vector3(-0.106f, bY, 0.236f);
                _parts.BrowRight.localPosition = new Vector3(0.106f, bY, 0.236f);
                _parts.BrowLeft.localScale = bScale;
                _parts.BrowRight.localScale = bScale;
            }
            if (_parts.JawPivot != null)
                _parts.JawPivot.localRotation = Quaternion.Euler(jawOpen, 0f, 0f);
            if (_parts.TonguePivot != null)
            {
                _parts.TonguePivot.localScale = wagTongue ? Vector3.one : new Vector3(0.01f, 0.01f, 0.01f);
                _parts.TonguePivot.localPosition = new Vector3(0f, -0.008f, 0.122f);
                _parts.TonguePivot.localRotation = Quaternion.Euler(14f + Mathf.Sin(t * 24f) * 12f, Mathf.Sin(t * 28f) * 26f, 0f);
            }
            if (_parts.WhiskersLeftPivot != null && _parts.WhiskersRightPivot != null)
            {
                float brist = Mathf.Sin(t * 42f) * 12f;
                _parts.WhiskersLeftPivot.localRotation = Quaternion.Euler(brist, -18f, brist * 0.5f);
                _parts.WhiskersRightPivot.localRotation = Quaternion.Euler(brist, 18f, -brist * 0.5f);
            }

            // Wheelie hoverboard & aggressive fiery red/gold strobe lights!
            SnapHoverboardUnderSeal(boardPitch, boardRoll, boardDiff);
            _wheelAngleL += wheelSpinSpeed * dt;
            _wheelAngleR += wheelSpinSpeed * dt;
            if (_parts.WheelLeft != null) _parts.WheelLeft.localRotation = Quaternion.Euler(_wheelAngleL, 0f, 0f);
            if (_parts.WheelRight != null) _parts.WheelRight.localRotation = Quaternion.Euler(_wheelAngleR, 0f, 0f);

            Color koCol = (Mathf.Sin(t * 36f) > 0f) ? new Color(1.0f, 0.16f, 0.05f) : new Color(1.0f, 0.85f, 0.15f);
            if (_parts.HoverLight != null)
            {
                _parts.HoverLight.color = koCol;
                _parts.HoverLight.intensity = 2.4f;
            }
            if (_parts.HeadlightMat != null)
            {
                _parts.HeadlightMat.color = koCol;
                if (_parts.HeadlightMat.HasProperty("_EmissionColor"))
                    _parts.HeadlightMat.SetColor("_EmissionColor", koCol * 3.0f);
            }
        }

        private void UpdateImpactBurstVisuals(float dt)
        {
            if (_parts.ImpactBurstRoot == null) return;
            if (_impactBurstTimer <= 0f)
            {
                if (_parts.ImpactBurstRoot.gameObject.activeSelf)
                    _parts.ImpactBurstRoot.gameObject.SetActive(false);
                return;
            }

            _impactBurstTimer -= dt;
            float p = 1f - Mathf.Clamp01(_impactBurstTimer / Mathf.Max(0.05f, _impactBurstDuration));
            float fade = 1f - p * p;

            _parts.ImpactBurstRoot.localPosition = _impactBurstLocalPos + new Vector3(0f, 0f, p * 0.14f);

            // Core spiky comic flash pops big then shrinks rapidly!
            if (_parts.ImpactCore != null)
            {
                float coreS = _impactBurstScale * (0.45f + Mathf.Sin(p * Mathf.PI) * 0.85f) * fade;
                _parts.ImpactCore.localScale = new Vector3(coreS * 0.65f, coreS * 0.65f, coreS * 0.35f);
                _parts.ImpactCore.localRotation = Quaternion.Euler(0f, 0f, p * 140f);
            }

            // Shockwave ring expands swiftly outward!
            if (_parts.ImpactRing != null)
            {
                float ringS = _impactBurstScale * (0.35f + p * 1.65f);
                float ringThin = Mathf.Max(0.05f, fade);
                _parts.ImpactRing.localScale = new Vector3(ringS, ringS, ringThin);
            }

            // Golden dizzy KO stars spin & burst outward!
            if (_parts.ImpactStarsPivot != null)
            {
                float starExpand = _impactBurstScale * (0.55f + p * 1.45f);
                _parts.ImpactStarsPivot.localScale = new Vector3(starExpand, starExpand, 1f) * Mathf.Max(0.05f, fade);
                _parts.ImpactStarsPivot.localRotation = Quaternion.Euler(0f, 0f, -p * 260f);
            }

            if (_parts.ImpactFlashLight != null)
            {
                _parts.ImpactFlashLight.intensity = 5.5f * _impactBurstScale * fade;
            }

            if (_impactBurstTimer <= 0f)
            {
                if (_parts.ImpactFlashLight != null) _parts.ImpactFlashLight.intensity = 0f;
                _parts.ImpactBurstRoot.gameObject.SetActive(false);
            }
        }

        // ===================== ORGANIC LIFE SYSTEMS =====================

        private void UpdateBreathingAndBellyJiggle(float dt, float horizSpeed)
        {
            float breathFreq = IsChasingActive ? 4.2f : (1.7f + Mathf.Clamp01(horizSpeed / 5f) * 1.2f);
            _breathPhase += dt * breathFreq;
            float breath = Mathf.Sin(_breathPhase);

            // Spring-damper soft belly jiggle simulation!
            const float springK = 145f;
            const float damping = 10.5f;
            float force = -springK * _bellyJigglePos - damping * _bellyJiggleVel;
            _bellyJiggleVel += force * dt;
            _bellyJigglePos += _bellyJiggleVel * dt;
            _bellyJigglePos = Mathf.Clamp(_bellyJigglePos, -0.22f, 0.22f);

            if (_parts.BellyJigglePivot != null)
            {
                float bScale = 1f + breath * 0.042f + _bellyJigglePos * 0.48f;
                float bScaleY = 1f - _bellyJigglePos * 0.35f + breath * 0.025f;
                _parts.BellyJigglePivot.localScale = new Vector3(bScale, bScaleY, bScale);
                _parts.BellyJigglePivot.localPosition = new Vector3(0f, -0.09f + _bellyJigglePos * 0.08f, 0.225f + breath * 0.012f);
            }
        }

        private void UpdateBlinkingAndEyeSaccades(float dt, bool caught)
        {
            // Eyelid blinking timer
            if (_blinkProgress >= 0f)
            {
                _blinkProgress += dt * 6.8f; // Natural ~0.15s crisp blink!
                if (_blinkProgress >= 1f)
                {
                    if (_blinksRemaining > 0)
                    {
                        _blinksRemaining--;
                        _blinkProgress = 0f; // Cute double-blink!
                    }
                    else
                    {
                        _blinkProgress = -1f;
                        _nextBlinkTimer = UnityEngine.Random.Range(2.1f, 4.8f);
                    }
                }
            }
            else
            {
                _nextBlinkTimer -= dt;
                if (_nextBlinkTimer <= 0f)
                {
                    _blinkProgress = 0f;
                    _blinksRemaining = UnityEngine.Random.value < 0.28f ? 1 : 0;
                }
            }

            // Compute eyelid angle: -82 = wide open, -44 = intense chase squint, +58 = cleanly closed blink!
            float baseOpenDeg = caught ? -86f : (IsChasingActive ? -44f : -80f);
            float lidDeg = baseOpenDeg;
            if (_blinkProgress >= 0f)
            {
                float closedT = Mathf.Sin(_blinkProgress * Mathf.PI);
                lidDeg = Mathf.Lerp(baseOpenDeg, 58f, closedT);
            }
            if (_parts.EyelidLeftPivot != null) _parts.EyelidLeftPivot.localRotation = Quaternion.Euler(lidDeg, 0f, 0f);
            if (_parts.EyelidRightPivot != null) _parts.EyelidRightPivot.localRotation = Quaternion.Euler(lidDeg, 0f, 0f);

            // Living eyeball saccades (micro eye movements looking left/right/up/down!)
            _nextSaccadeTimer -= dt;
            if (_nextSaccadeTimer <= 0f)
            {
                _nextSaccadeTimer = IsChasingActive ? UnityEngine.Random.Range(0.5f, 1.4f) : UnityEngine.Random.Range(1.1f, 2.8f);
                if (IsChasingActive || caught)
                {
                    // Laser-focused on player with tiny micro-darts
                    _eyeTargetOffset = new Vector2(UnityEngine.Random.Range(-5f, 5f), UnityEngine.Random.Range(-4f, 4f));
                }
                else
                {
                    // Curious seal glancing around!
                    _eyeTargetOffset = new Vector2(UnityEngine.Random.Range(-15f, 15f), UnityEngine.Random.Range(-8f, 10f));
                }
            }
            _eyeCurrentOffset = Vector2.Lerp(_eyeCurrentOffset, _eyeTargetOffset, Mathf.Clamp01(dt * 16f));
            Quaternion eyeRot = Quaternion.Euler(-_eyeCurrentOffset.y, _eyeCurrentOffset.x, 0f);
            if (_parts.EyeLeftPivot != null) _parts.EyeLeftPivot.localRotation = eyeRot;
            if (_parts.EyeRightPivot != null) _parts.EyeRightPivot.localRotation = eyeRot;
        }

        private void UpdateSniffAndWhiskers(float dt, float horizSpeed)
        {
            if (_sniffTimeLeft > 0f)
            {
                _sniffTimeLeft -= dt;
            }
            else
            {
                _nextSniffTimer -= dt;
                if (_nextSniffTimer <= 0f)
                {
                    _sniffTimeLeft = UnityEngine.Random.Range(0.45f, 0.85f);
                    _nextSniffTimer = UnityEngine.Random.Range(2.4f, 5.5f);
                }
            }

            float sniffPulse = _sniffTimeLeft > 0f ? Mathf.Abs(Mathf.Sin(_sniffTimeLeft * 26f)) : 0f;
            float windFactor = Mathf.Clamp01(horizSpeed / 6f);
            float windFlutter = windFactor * Mathf.Sin(Time.time * 34f) * 8f;

            if (_parts.NosePivot != null)
            {
                _parts.NosePivot.localPosition = new Vector3(0f, 0.104f + sniffPulse * 0.012f, 0.308f + sniffPulse * 0.008f);
                _parts.NosePivot.localRotation = Quaternion.Euler(-sniffPulse * 14f, 0f, 0f);
            }
            if (_parts.MuzzleLeft != null && _parts.MuzzleRight != null)
            {
                float ms = 1f + sniffPulse * 0.07f;
                _parts.MuzzleLeft.localScale = new Vector3(ms, ms, ms);
                _parts.MuzzleRight.localScale = new Vector3(ms, ms, ms);
            }
            if (_parts.WhiskersLeftPivot != null && _parts.WhiskersRightPivot != null)
            {
                float twitch = sniffPulse * 14f + Mathf.Sin(Time.time * 4.5f) * 2.5f;
                float sweepBack = windFactor * 22f;
                _parts.WhiskersLeftPivot.localRotation = Quaternion.Euler(twitch, sweepBack + windFlutter, twitch * 0.6f);
                _parts.WhiskersRightPivot.localRotation = Quaternion.Euler(twitch, -sweepBack - windFlutter, -twitch * 0.6f);
            }
        }

        private void UpdateIdleFidgets(float dt, bool allowIdleFidgets)
        {
            if (!allowIdleFidgets)
            {
                _bellySlapTimer = 0f;
                _headTiltTimer = 0f;
                _currentHeadTiltDeg = Mathf.Lerp(_currentHeadTiltDeg, 0f, dt * 8f);
                return;
            }

            if (_bellySlapTimer > 0f)
            {
                _bellySlapTimer -= dt;
                float slapPulse = Mathf.Floor((_bellySlapTimer) * 5.2f);
                if (slapPulse != _lastBellySlapPulse)
                {
                    _lastBellySlapPulse = slapPulse;
                    AddBellyJiggleImpulse(1.55f); // Chubby belly jiggles on every slap!
                }
            }
            if (_headTiltTimer > 0f)
            {
                _headTiltTimer -= dt;
                _currentHeadTiltDeg = Mathf.Lerp(_currentHeadTiltDeg, _headTiltTargetDeg, dt * 5f);
            }
            else
            {
                _currentHeadTiltDeg = Mathf.Lerp(_currentHeadTiltDeg, 0f, dt * 4f);
            }

            _nextFidgetTimer -= dt;
            if (_nextFidgetTimer <= 0f && _bellySlapTimer <= 0f)
            {
                if (UnityEngine.Random.value < 0.55f)
                {
                    // Viral happy seal belly-slap fidget!
                    _bellySlapTimer = 1.15f;
                    _lastBellySlapPulse = -1f;
                    _nextFidgetTimer = UnityEngine.Random.Range(4.8f, 8.5f);
                }
                else
                {
                    // Adorable curious head tilt!
                    _headTiltTimer = UnityEngine.Random.Range(1.8f, 3.2f);
                    _headTiltTargetDeg = (UnityEngine.Random.value > 0.5f ? 1f : -1f) * UnityEngine.Random.Range(14f, 23f);
                    _nextFidgetTimer = UnityEngine.Random.Range(3.2f, 6.0f);
                }
            }
        }

        // ===================== LIVELY MAIN MENU SEAL =====================
        private void UpdateMenuDecorative(float dt)
        {
            float t = Time.time;
            UpdateBreathingAndBellyJiggle(dt, 0f);
            UpdateBlinkingAndEyeSaccades(dt, false);
            UpdateSniffAndWhiskers(dt, 0f);
            UpdateIdleFidgets(dt, true);

            // Living, playful balance on the hoverboard in the main menu!
            float sway = Mathf.Sin(t * 1.9f) * 5.2f + Mathf.Sin(t * 0.73f) * 2.5f;
            float pitchRock = Mathf.Sin(t * 1.3f) * 3.8f;
            float breath = Mathf.Sin(_breathPhase);

            _parts.BodyPivot.localPosition = new Vector3(0f, 0.25f + Mathf.Abs(Mathf.Sin(t * 1.9f)) * 0.014f, 0f);
            _parts.BodyPivot.localRotation = Quaternion.Euler(3f + pitchRock, 0f, sway);

            // Flexible upper chest counter-balances & breathes!
            if (_parts.UpperBodyPivot != null)
            {
                _parts.UpperBodyPivot.localRotation = Quaternion.Euler(breath * 2.8f - pitchRock * 0.35f, Mathf.Sin(t * 0.85f) * 8f, -sway * 0.45f);
                _parts.UpperBodyPivot.localScale = new Vector3(1f + breath * 0.024f, 1f + breath * 0.015f, 1f + breath * 0.028f);
            }

            // Natural relaxed flippers along the chubby belly OR doing viral belly-slaps!
            ApplyNaturalFlippers(dt, 0f, 0f, sway, false);

            // Curious living head looking slightly toward camera with adorable head tilts!
            if (_parts.NeckPivot != null)
                _parts.NeckPivot.localRotation = Quaternion.Euler(Mathf.Sin(t * 1.1f) * 4f, Mathf.Sin(t * 0.65f) * 14f, _currentHeadTiltDeg);
            if (_parts.HeadPivot != null)
                _parts.HeadPivot.localRotation = Quaternion.Euler(-2f + breath * 2.2f, Mathf.Sin(t * 1.25f) * 6f, sway * 0.3f);

            // Subtle expressive brows nestled inside head silhouette during menu idle
            if (_parts.BrowLeft != null && _parts.BrowRight != null)
            {
                float bAng = _headTiltTimer > 0f ? -10f : -5f;
                float bY = _headTiltTimer > 0f ? 0.214f : 0.208f;
                _parts.BrowLeft.localRotation = Quaternion.Slerp(_parts.BrowLeft.localRotation, Quaternion.Euler(0f, 0f, -bAng), dt * 8f);
                _parts.BrowRight.localRotation = Quaternion.Slerp(_parts.BrowRight.localRotation, Quaternion.Euler(0f, 0f, bAng), dt * 8f);
                _parts.BrowLeft.localPosition = Vector3.Lerp(_parts.BrowLeft.localPosition, new Vector3(-0.106f, bY, 0.234f), dt * 8f);
                _parts.BrowRight.localPosition = Vector3.Lerp(_parts.BrowRight.localPosition, new Vector3(0.106f, bY, 0.234f), dt * 8f);
            }

            // Closed peaceful smile when calm; opens happily with tongue peeking during belly-slaps!
            bool happySlap = _bellySlapTimer > 0f;
            if (_parts.JawPivot != null)
                _parts.JawPivot.localRotation = Quaternion.Slerp(_parts.JawPivot.localRotation, Quaternion.Euler(happySlap ? 18f : 0f, 0f, 0f), dt * 14f);
            if (_parts.TonguePivot != null)
            {
                Vector3 tScale = happySlap ? Vector3.one : new Vector3(0.01f, 0.01f, 0.01f);
                _parts.TonguePivot.localScale = Vector3.Lerp(_parts.TonguePivot.localScale, tScale, dt * 16f);
                _parts.TonguePivot.localPosition = Vector3.Lerp(_parts.TonguePivot.localPosition, new Vector3(0f, -0.006f, happySlap ? 0.112f : 0.058f), dt * 14f);
                _parts.TonguePivot.localRotation = Quaternion.Euler(happySlap ? 12f : 0f, happySlap ? Mathf.Sin(t * 16f) * 16f : 0f, 0f);
            }

            if (_parts.TailPivot != null)
                _parts.TailPivot.localRotation = Quaternion.Euler(0f, Mathf.Sin(t * 3.4f) * 16f, 0f);

            // Dual-gyro hoverboard gently rocks as seal shifts weight!
            SnapHoverboardUnderSeal(pitchRock * 0.85f, sway * 0.3f, Mathf.Sin(t * 1.9f) * 6f);
            float wheelDelta = Mathf.Cos(t * 1.3f) * 35f * dt;
            _wheelAngleL += wheelDelta;
            _wheelAngleR += wheelDelta;
            if (_parts.WheelLeft != null) _parts.WheelLeft.localRotation = Quaternion.Euler(_wheelAngleL, 0f, 0f);
            if (_parts.WheelRight != null) _parts.WheelRight.localRotation = Quaternion.Euler(_wheelAngleR, 0f, 0f);
            UpdateHoverboardLights(dt);
        }

        // Natural, expressive flipper poses (relaxed droop -> playful belly-slap -> dynamic surfer balance!)
        private void ApplyNaturalFlippers(float dt, float speedFactor, float yawRate, float balanceSway, bool caught)
        {
            if (_parts.LeftFlipperPivot == null || _parts.RightFlipperPivot == null) return;

            Quaternion targetL, targetR, tipL = Quaternion.identity, tipR = Quaternion.identity;

            if (caught)
            {
                // Frantic comedic flipper slapping during jumpscare!
                float f = Mathf.Sin(Time.time * 26f);
                targetL = Quaternion.Euler(25f + f * 35f, -35f, -20f + f * 40f);
                targetR = Quaternion.Euler(25f - f * 35f, 35f, 20f + f * 40f);
            }
            else if (_bellySlapTimer > 0f)
            {
                // Viral seal belly-slap! Flippers curl FORWARD onto the chubby belly and slap rhythmically!
                float slap = Mathf.Sin(_bellySlapTimer * 32f);
                float inAngle = 36f + slap * 24f;
                targetL = Quaternion.Euler(14f, inAngle, 34f + slap * 10f);
                targetR = Quaternion.Euler(14f, -inAngle, -34f - slap * 10f);
                tipL = Quaternion.Euler(0f, 18f, 12f);
                tipR = Quaternion.Euler(0f, -18f, -12f);
            }
            else
            {
                // Natural relaxed seal posture when slow (draped ~48 deg down along belly, NOT stiff T-pose!)
                // Smoothly spreads outward like a surfer as speed increases!
                float relaxDroop = Mathf.Lerp(50f, 16f, speedFactor);
                float balanceWave = Mathf.Sin(_ridePhase) * (8f + speedFactor * 18f);
                float turnCounter = Mathf.Clamp(yawRate * 0.24f, -22f, 22f);
                float breathLift = Mathf.Sin(_breathPhase) * 4f;
                float fwdSweep = Mathf.Lerp(16f, -8f, speedFactor);

                // Left flipper: positive Z drops DOWN toward belly, negative Z raises OUTWARD!
                float zL = relaxDroop + balanceWave - turnCounter - breathLift;
                // Right flipper: negative Z drops DOWN toward belly, positive Z raises OUTWARD!
                float zR = -relaxDroop + balanceWave - turnCounter + breathLift;

                targetL = Quaternion.Euler(10f + speedFactor * 10f, fwdSweep, zL);
                targetR = Quaternion.Euler(10f + speedFactor * 10f, -fwdSweep, zR);

                // Soft outward wrist curl at the flipper tips (gives lifelike organic flexibility!)
                float tipFlex = Mathf.Sin(_ridePhase - 0.7f) * (8f + speedFactor * 14f);
                tipL = Quaternion.Euler(0f, 0f, -14f + tipFlex);
                tipR = Quaternion.Euler(0f, 0f, 14f + tipFlex);
            }

            _parts.LeftFlipperPivot.localRotation = Quaternion.Slerp(_parts.LeftFlipperPivot.localRotation, targetL, Mathf.Clamp01(dt * 12f));
            _parts.RightFlipperPivot.localRotation = Quaternion.Slerp(_parts.RightFlipperPivot.localRotation, targetR, Mathf.Clamp01(dt * 12f));
            if (_parts.LeftFlipperTip != null) _parts.LeftFlipperTip.localRotation = Quaternion.Slerp(_parts.LeftFlipperTip.localRotation, tipL, Mathf.Clamp01(dt * 14f));
            if (_parts.RightFlipperTip != null) _parts.RightFlipperTip.localRotation = Quaternion.Slerp(_parts.RightFlipperTip.localRotation, tipR, Mathf.Clamp01(dt * 14f));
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

            bool grannyActive = gameObject.activeInHierarchy && !_ai.IsDying;
            bool rawChase = grannyActive && (_ai.IsChasing || seeing || bgHunting);

            if (rawChase)
            {
                if (!_isChasingNow && _chaseHoldTimer <= 0.1f && _barkCooldown <= 0f)
                {
                    PlayBark();
                    _barkCooldown = 4.5f;
                }
                _isChasingNow = true;
                _chaseHoldTimer = 2.0f;
            }
            else
            {
                _isChasingNow = false;
                if (_chaseHoldTimer > 0f) _chaseHoldTimer -= dt;
            }

            try
            {
                if (_ai.FootstepS != null) _ai.FootstepS.volume = 0f;
            }
            catch { }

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
                float hue = (Time.time * 1.85f) % 1f;
                col = Color.HSVToRGB(hue, 0.95f, 1f);
                intensity = 1.45f + Mathf.Sin(Time.time * 18f) * 0.35f;
            }
            else if (_state == SealMoveState.CrawlingStairs)
            {
                float blink = Mathf.Sin(Time.time * 9f) > 0f ? 1f : 0.25f;
                col = new Color(1.0f, 0.72f, 0.1f) * blink;
                intensity = 1.15f * blink;
            }
            else
            {
                col = new Color(0.18f, 0.85f, 1.0f);
                intensity = 0.35f;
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
                    _parts.HeadlightMat.SetColor("_EmissionColor", col * 2.4f);
            }
            if (_parts.UnderGlowMat != null)
            {
                _parts.UnderGlowMat.color = col;
                if (_parts.UnderGlowMat.HasProperty("_EmissionColor"))
                    _parts.UnderGlowMat.SetColor("_EmissionColor", col * 2.0f);
            }

            // Iconic Granny Teddy-Summon reaction: when player holds the Plush Baby Seal, Mama Seal's eyes glow SPOOKY RED!
            bool teddySummonAngry = Plugin.IsTeddySummoningGranny;
            try
            {
                if (!teddySummonAngry && _ai != null && _ai.TH != null)
                    teddySummonAngry = _ai.TH.AlwaysAngry1 || (_ai.TH.TeddyH != null && _ai.TH.TeddyH.activeInHierarchy);
            }
            catch { }

            if (_parts.EyeMat != null && _parts.EyeMat.HasProperty("_EmissionColor"))
            {
                if (teddySummonAngry)
                {
                    _parts.EyeMat.color = new Color(0.95f, 0.02f, 0.02f);
                    _parts.EyeMat.EnableKeyword("_EMISSION");
                    float redPulse = 1.25f + Mathf.Sin(Time.time * 11f) * 0.35f;
                    _parts.EyeMat.SetColor("_EmissionColor", new Color(1.0f, 0.0f, 0.0f) * redPulse);
                    if (_parts.IrisRimMat != null && _parts.IrisRimMat.HasProperty("_EmissionColor"))
                    {
                        _parts.IrisRimMat.EnableKeyword("_EMISSION");
                        _parts.IrisRimMat.SetColor("_EmissionColor", new Color(0.85f, 0.0f, 0.0f));
                    }
                }
                else
                {
                    _parts.EyeMat.color = new Color(0.015f, 0.015f, 0.020f);
                    _parts.EyeMat.SetColor("_EmissionColor", Color.black);
                    if (_parts.IrisRimMat != null && _parts.IrisRimMat.HasProperty("_EmissionColor"))
                        _parts.IrisRimMat.SetColor("_EmissionColor", new Color(0.10f, 0.097f, 0.093f));
                }
            }
        }

        // ===================== STATE 1: LIVELY RIDING ON DUAL-GYRO HOVERBOARD =====================
        private void UpdateRidingState(float dt, float horizSpeed, float forwardSpeed, float yawRate, bool disabled, bool caught)
        {
            _crawlBlend = Mathf.MoveTowards(_crawlBlend, 0f, dt * 5f);

            // Differential wheel spinning (outer wheel spins faster on turns like a real hoverboard!)
            float wheelRadius = 0.16f * _modelScale;
            float turnDiff = yawRate * Mathf.Deg2Rad * (0.37f * _modelScale);
            _wheelAngleL += ((forwardSpeed + turnDiff) / wheelRadius) * Mathf.Rad2Deg * dt;
            _wheelAngleR += ((forwardSpeed - turnDiff) / wheelRadius) * Mathf.Rad2Deg * dt;
            if (_parts.WheelLeft != null) _parts.WheelLeft.localRotation = Quaternion.Euler(_wheelAngleL, 0f, 0f);
            if (_parts.WheelRight != null) _parts.WheelRight.localRotation = Quaternion.Euler(_wheelAngleR, 0f, 0f);

            // Calibrated to Granny Legacy speeds (patrol ~2.2, chase ~5-8)
            float speedFactor = Mathf.Clamp01(horizSpeed / 4.2f);
            _ridePhase += dt * (2.6f + speedFactor * (IsChasingActive ? 8.2f : 5.0f));

            // 168 BPM chase groove bounce!
            float chaseBeat = IsChasingActive ? Mathf.Abs(Mathf.Sin(Time.time * (168f / 60f) * Mathf.PI)) : 0f;

            float forwardLean = Mathf.Clamp(forwardSpeed * 3.6f, -8f, 19f);
            float turnRoll = Mathf.Clamp(-yawRate * 0.15f, -20f, 20f);
            float balanceSway = Mathf.Sin(_ridePhase) * (3.2f + speedFactor * 6.5f);
            float bouncyBob = Mathf.Abs(Mathf.Sin(_ridePhase)) * (0.012f + speedFactor * 0.028f) + chaseBeat * 0.025f;

            if (caught)
            {
                forwardLean = 14f;
                balanceSway = Mathf.Sin(Time.time * 24f) * 12f;
                bouncyBob = Mathf.Abs(Mathf.Sin(Time.time * 18f)) * 0.06f;
            }

            _parts.BodyPivot.localPosition = new Vector3(0f, 0.25f + bouncyBob, 0f);
            _parts.BodyPivot.localRotation = Quaternion.Euler(forwardLean, 0f, turnRoll + balanceSway);

            // Soft torso squash & stretch with breathing
            float breath = Mathf.Sin(_breathPhase);
            _parts.TorsoTransform.localScale = new Vector3(
                1f + breath * 0.018f + Mathf.Sin(_ridePhase * 2f) * 0.024f * speedFactor,
                1f - Mathf.Sin(_ridePhase * 2f) * 0.022f * speedFactor - chaseBeat * 0.03f,
                1f + breath * 0.022f + Mathf.Sin(_ridePhase * 2f) * 0.024f * speedFactor
            );

            // Upper spine twists dynamically into turns and grooves to chase music!
            if (_parts.UpperBodyPivot != null)
            {
                float spineTwist = Mathf.Clamp(yawRate * 0.16f, -22f, 22f);
                float spinePitch = breath * 2.5f + chaseBeat * 6.5f;
                float spineCounterRoll = -balanceSway * 0.35f;
                _parts.UpperBodyPivot.localRotation = Quaternion.Slerp(
                    _parts.UpperBodyPivot.localRotation,
                    Quaternion.Euler(spinePitch, spineTwist, spineCounterRoll),
                    dt * 12f
                );
            }

            ApplyNaturalFlippers(dt, speedFactor, yawRate, balanceSway, caught);

            // Hind flippers press dynamically on dual-gyro footpads!
            float diffTilt = Mathf.Clamp(yawRate * 0.12f, -14f, 14f);
            _parts.LeftHindPivot.localRotation = Quaternion.Euler(-forwardLean * 0.65f + diffTilt, -6f, -(turnRoll + balanceSway) * 0.45f);
            _parts.RightHindPivot.localRotation = Quaternion.Euler(-forwardLean * 0.65f - diffTilt, 6f, -(turnRoll + balanceSway) * 0.45f);
            _parts.TailPivot.localRotation = Quaternion.Euler(0f, Mathf.Sin(_ridePhase * 1.6f) * (16f + speedFactor * 14f), 0f);

            // Hoverboard deck halves tilt differentially when steering!
            SnapHoverboardUnderSeal(forwardLean * 0.55f, turnRoll * 0.32f, diffTilt);

            // v2.0.0 MEGA VFX: Dual-wheel neon plasma trails + RGB chase boost + golden drift sparks!
            if (_vfxPool != null && horizSpeed > 0.65f && _parts.WheelLeft != null && _parts.WheelRight != null)
            {
                _trailEmitTimer -= dt;
                float interval = IsChasingActive ? 0.032f : 0.085f;
                if (_trailEmitTimer <= 0f)
                {
                    _trailEmitTimer = interval;
                    Color trailCol = IsChasingActive
                        ? Color.HSVToRGB((Time.time * 2.2f) % 1f, 0.95f, 1f)
                        : new Color(0.15f, 0.88f, 1.0f);
                    float pScale = (IsChasingActive ? 0.085f : 0.052f) * _modelScale;
                    Vector3 backVel = -transform.forward * (0.8f * _modelScale) + Vector3.up * (0.25f * _modelScale);
                    _vfxPool.Emit(_parts.WheelLeft.position - transform.forward * (0.16f * _modelScale), backVel, trailCol, pScale, 0.004f, IsChasingActive ? 0.38f : 0.26f, 0.3f, IsChasingActive ? 3.2f : 2.2f);
                    _vfxPool.Emit(_parts.WheelRight.position - transform.forward * (0.16f * _modelScale), backVel, trailCol, pScale, 0.004f, IsChasingActive ? 0.38f : 0.26f, 0.3f, IsChasingActive ? 3.2f : 2.2f);

                    // Sharp corner drift sparks + futuristic drift whine!
                    if (Mathf.Abs(yawRate) > 55f && horizSpeed > 2.4f)
                    {
                        Vector3 outerWheel = yawRate > 0f ? _parts.WheelLeft.position : _parts.WheelRight.position;
                        _vfxPool.EmitBurst(outerWheel, 3, new Color(1.0f, 0.78f, 0.18f), 2.4f * _modelScale, 0.055f * _modelScale, 0.32f, -4.5f, 3.2f);
                        if (_driftSfxCooldown <= 0f && _boardSfxSource != null && SealAudioBank.SealDriftWhoosh != null)
                        {
                            _driftSfxCooldown = 1.6f;
                            _boardSfxSource.pitch = UnityEngine.Random.Range(0.92f, 1.15f);
                            _boardSfxSource.PlayOneShot(SealAudioBank.SealDriftWhoosh, 0.65f);
                        }
                    }
                }
            }

            if (!disabled && !caught && _stairCooldown <= 0f && horizSpeed > 0.55f)
            {
                if (DetectUpcomingStairs(out Vector3 throwTarget, out bool goingUp))
                {
                    BeginThrowAndCrawl(throwTarget, goingUp);
                }
            }
        }

        private void SnapHoverboardUnderSeal(float pitchDeg, float rollDeg, float diffGyroTilt)
        {
            if (_parts.HoverboardRoot == null) return;
            Vector3 worldFloorPos = _parts.SealRoot.transform.position;
            _parts.HoverboardRoot.transform.position = worldFloorPos;
            _parts.HoverboardRoot.transform.rotation = transform.rotation;
            _parts.HoverboardVisual.localPosition = new Vector3(0f, 0.16f, 0f);
            _parts.HoverboardVisual.localRotation = Quaternion.Euler(pitchDeg, 0f, rollDeg);

            if (_parts.DeckLeftPivot != null) _parts.DeckLeftPivot.localRotation = Quaternion.Euler(diffGyroTilt, 0f, 0f);
            if (_parts.DeckRightPivot != null) _parts.DeckRightPivot.localRotation = Quaternion.Euler(-diffGyroTilt, 0f, 0f);
        }

        // ===================== STAIRS DETECTION (UP & DOWN, GRANNY LEGACY CALIBRATED!) =====================
        private bool DetectUpcomingStairs(out Vector3 throwTarget, out bool goingUp)
        {
            throwTarget = Vector3.zero;
            goingUp = true;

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
                                            stairEndIdx = i;
                                        else break;
                                    }
                                    else break;
                                }
                                distWalked += segLen;
                                if (stairStartIdx < 0 && distWalked > 4.5f) break;
                            }
                            prev = next;
                        }

                        if (stairStartIdx >= 0 && Mathf.Abs(totalDy) >= 1.6f)
                        {
                            goingUp = totalDy > 0f;
                            Vector3 endCorner = corners[stairEndIdx];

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

            float desiredPeak = Mathf.Max(_boardStartPos.y, _boardTargetPos.y) + (0.90f * ws) + dist * 0.14f;
            Vector3 midXZ = (_boardStartPos + _boardTargetPos) * 0.5f;
            Vector3 rayOrigin = new Vector3(midXZ.x, Mathf.Max(_boardStartPos.y, _boardTargetPos.y) + 0.3f * ws, midXZ.z);
            if (Physics.Raycast(rayOrigin, Vector3.up, out RaycastHit ceilHit, 4.5f * ws))
            {
                desiredPeak = Mathf.Min(desiredPeak, ceilHit.point.y - 0.35f * ws);
            }
            _boardArcPeakY = Mathf.Max(desiredPeak, Mathf.Max(_boardStartPos.y, _boardTargetPos.y) + 0.35f * ws);

            _boardSpinEuler = new Vector3(
                UnityEngine.Random.Range(420f, 640f),
                UnityEngine.Random.Range(220f, 440f) * (UnityEngine.Random.value > 0.5f ? 1f : -1f),
                UnityEngine.Random.Range(180f, 340f)
            );
            Vector3 flatDir = _boardTargetPos - _boardStartPos;
            flatDir.y = 0f;
            float landYaw = flatDir.sqrMagnitude > 0.01f ? Quaternion.LookRotation(flatDir).eulerAngles.y : transform.eulerAngles.y;
            _boardLandRot = Quaternion.Euler(0f, landYaw + UnityEngine.Random.Range(-25f, 25f), 0f);

            AddBellyJiggleImpulse(2.0f);
            SealToastHud.Show(goingUp ? "🛴 Тюлень швырнул гироскутер ВВЕРХ по лестнице!" : "🛴 Тюлень швырнул гироскутер ВНИЗ по лестнице!", 2.4f);
            Plugin.Log.LogInfo($"[SealMod] STAIRS DETECTED ({(goingUp ? "UP" : "DOWN")})! Throwing hoverboard {dist:F1}m ahead to {_boardTargetPos}!");
        }

        private void UpdateThrowingState(float dt)
        {
            _stateTimer += dt;
            const float launchTime = 0.14f;
            const float throwTotalDur = 0.34f;

            if (_stateTimer < launchTime)
            {
                float u = _stateTimer / launchTime;
                _parts.BodyPivot.localPosition = new Vector3(0f, Mathf.Lerp(0.25f, 0.13f, u), -0.06f * u);
                _parts.BodyPivot.localRotation = Quaternion.Euler(Mathf.Lerp(6f, -18f, u), 0f, 0f);
                if (_parts.UpperBodyPivot != null) _parts.UpperBodyPivot.localRotation = Quaternion.Euler(-14f * u, 0f, 0f);
                _parts.LeftFlipperPivot.localRotation = Quaternion.Euler(-48f * u, 30f * u, -38f);
                _parts.RightFlipperPivot.localRotation = Quaternion.Euler(-48f * u, -30f * u, 38f);
                SnapHoverboardUnderSeal(-10f * u, 0f, 0f);
            }
            else
            {
                if (!_boardLaunched)
                {
                    _boardLaunched = true;
                    _boardStartPos = _parts.HoverboardRoot.transform.position;
                    AddBellyJiggleImpulse(-2.6f);
                    if (_boardSfxSource != null && SealAudioBank.HoverboardThrow != null)
                    {
                        _boardSfxSource.pitch = UnityEngine.Random.Range(0.92f, 1.12f);
                        _boardSfxSource.PlayOneShot(SealAudioBank.HoverboardThrow, 1.0f);
                    }
                    _barkMouthTimer = 0.38f;
                }

                float u = Mathf.Clamp01((_stateTimer - launchTime) / (throwTotalDur - launchTime));
                _crawlBlend = u;
                _parts.BodyPivot.localPosition = new Vector3(0f, Mathf.Lerp(0.18f, 0.26f, u), 0.10f * Mathf.Sin(u * Mathf.PI));
                _parts.BodyPivot.localRotation = Quaternion.Euler(Mathf.Lerp(28f, 80f, u), 0f, 0f);
                if (_parts.UpperBodyPivot != null) _parts.UpperBodyPivot.localRotation = Quaternion.Euler(Mathf.Lerp(22f, -12f, u), 0f, 0f);
                _parts.LeftFlipperPivot.localRotation = Quaternion.Euler(Mathf.Lerp(68f, 20f, u), -35f, -18f);
                _parts.RightFlipperPivot.localRotation = Quaternion.Euler(Mathf.Lerp(68f, 20f, u), 35f, 18f);
            }

            if (_stateTimer >= throwTotalDur)
            {
                _state = SealMoveState.CrawlingStairs;
                _stateTimer = 0f;
            }
        }

        // ===================== STATE 3: FLEXIBLE BELLY-CRAWLING UP OR DOWN STAIRS! =====================
        private void UpdateCrawlingState(float dt, float horizSpeed, float forwardSpeed, float velY)
        {
            _stateTimer += dt;
            _crawlBlend = Mathf.MoveTowards(_crawlBlend, 1f, dt * 6f);

            float speedTotal = Mathf.Sqrt(horizSpeed * horizSpeed + velY * velY);
            float slopeDeg = speedTotal > 0.25f
                ? Mathf.Clamp(Mathf.Atan2(-velY, Mathf.Max(horizSpeed, 0.2f)) * Mathf.Rad2Deg, -42f, 42f)
                : (_crawlingUp ? -28f : 28f);

            if (speedTotal > 0.25f)
            {
                _crawlPhase += dt * (4.5f + speedTotal * 1.45f);
                float halfCycle = Mathf.Floor(_crawlPhase / Mathf.PI);
                if (halfCycle > _lastSlapHalfCycle)
                {
                    _lastSlapHalfCycle = halfCycle;
                    AddBellyJiggleImpulse(1.9f); // Big chubby belly bounce on every stair flop!
                    if (_vfxPool != null)
                    {
                        _vfxPool.EmitBurst(_parts.SealRoot.transform.position + Vector3.up * (0.12f * _modelScale), 4, new Color(0.85f, 0.82f, 0.76f), 1.4f * _modelScale, 0.08f * _modelScale, 0.35f, -1.5f, 0.8f);
                    }
                    if (_sfxSource != null && SealAudioBank.SealCrawlSlap != null)
                    {
                        _sfxSource.pitch = UnityEngine.Random.Range(0.85f, 1.22f);
                        _sfxSource.PlayOneShot(SealAudioBank.SealCrawlSlap, 0.85f);
                    }
                }
            }

            float hopWave = Mathf.Sin(_crawlPhase);
            float absHop = Mathf.Abs(hopWave);

            float bellyPitch = 84f + slopeDeg;
            float bellyRoll = Mathf.Sin(_crawlPhase * 0.5f) * 11f;
            float bellyHopY = 0.25f + absHop * 0.11f;

            _parts.BodyPivot.localPosition = new Vector3(0f, bellyHopY, 0.09f * hopWave);
            _parts.BodyPivot.localRotation = Quaternion.Euler(bellyPitch, 0f, bellyRoll);

            // Articulated spine arches & flexes organically like a real bouncing galumphing seal!
            if (_parts.UpperBodyPivot != null)
            {
                float spineArch = -14f - hopWave * 16f;
                float spineWiggle = Mathf.Cos(_crawlPhase * 0.5f) * 10f;
                _parts.UpperBodyPivot.localRotation = Quaternion.Euler(spineArch, spineWiggle, 0f);
            }

            _parts.TorsoTransform.localScale = new Vector3(
                1f + 0.09f * (1f - absHop),
                1f + 0.12f * hopWave,
                1f - 0.08f * hopWave
            );

            float stroke = Mathf.Sin(_crawlPhase);
            float lift = Mathf.Max(0f, Mathf.Cos(_crawlPhase)) * 30f;
            _parts.LeftFlipperPivot.localRotation = Quaternion.Euler(-66f + stroke * 38f, -25f - lift * 0.6f, -26f + lift);
            _parts.RightFlipperPivot.localRotation = Quaternion.Euler(-66f + stroke * 38f, 25f + lift * 0.6f, 26f - lift);

            float tailFlop = Mathf.Sin(_crawlPhase - 0.9f) * 28f;
            _parts.LeftHindPivot.localRotation = Quaternion.Euler(-75f + tailFlop, -10f, 0f);
            _parts.RightHindPivot.localRotation = Quaternion.Euler(-75f + tailFlop, 10f, 0f);
            _parts.TailPivot.localRotation = Quaternion.Euler(tailFlop * 0.9f, 0f, 0f);

            if (Mathf.Abs(velY) < (0.14f * _modelScale))
                _flatFloorTimer += dt;
            else
                _flatFloorTimer = 0f;

            float distToBoard = Vector3.Distance(_parts.SealRoot.transform.position, _parts.HoverboardRoot.transform.position);
            if (_boardLanded && !_boardReturning && distToBoard <= (1.55f * _modelScale))
            {
                BeginMountHoverboard();
                return;
            }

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

            float hopArc = Mathf.Sin(u * Mathf.PI) * 0.44f;
            _parts.BodyPivot.localPosition = new Vector3(0f, 0.25f + hopArc, 0f);
            _parts.BodyPivot.localRotation = Quaternion.Euler(Mathf.Lerp(78f, 6f, smooth), 0f, 0f);
            if (_parts.UpperBodyPivot != null)
                _parts.UpperBodyPivot.localRotation = Quaternion.Slerp(_parts.UpperBodyPivot.localRotation, Quaternion.identity, dt * 14f);
            _parts.TorsoTransform.localScale = Vector3.Lerp(_parts.TorsoTransform.localScale, Vector3.one, dt * 14f);

            _parts.LeftFlipperPivot.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-55f, 32f, smooth));
            _parts.RightFlipperPivot.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(55f, -32f, smooth));
            _parts.LeftHindPivot.localRotation = Quaternion.Euler(Mathf.Lerp(-60f, 0f, smooth), -6f, 0f);
            _parts.RightHindPivot.localRotation = Quaternion.Euler(Mathf.Lerp(-60f, 0f, smooth), 6f, 0f);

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
                AddBellyJiggleImpulse(-2.2f); // Chubby landing jiggle!
                SnapHoverboardUnderSeal(0f, 0f, 0f);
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

                Vector3 p0 = _boardStartPos;
                Vector3 p2 = _boardTargetPos;
                Vector3 p1 = new Vector3((p0.x + p2.x) * 0.5f, _boardArcPeakY, (p0.z + p2.z) * 0.5f);
                float omt = 1f - u;
                Vector3 pos = omt * omt * p0 + 2f * omt * u * p1 + u * u * p2;

                _parts.HoverboardRoot.transform.position = pos;
                _parts.HoverboardVisual.localPosition = new Vector3(0f, 0.16f, 0f);
                _parts.HoverboardVisual.Rotate(_boardSpinEuler * dt, Space.Self);

                if (_parts.WheelLeft != null) _parts.WheelLeft.Rotate(900f * dt, 0f, 0f, Space.Self);
                if (_parts.WheelRight != null) _parts.WheelRight.Rotate(900f * dt, 0f, 0f, Space.Self);

                if (u >= 1f)
                {
                    _boardLanded = true;
                    _boardBounceTimer = 0f;
                    _parts.HoverboardRoot.transform.position = _boardTargetPos;
                    _parts.HoverboardRoot.transform.rotation = _boardLandRot;
                    if (_boardSfxSource != null && SealAudioBank.HoverboardLand != null)
                    {
                        _boardSfxSource.pitch = UnityEngine.Random.Range(0.92f, 1.08f);
                        _boardSfxSource.PlayOneShot(SealAudioBank.HoverboardLand, 1.0f);
                    }
                    if (_vfxPool != null)
                    {
                        _vfxPool.EmitBurst(_boardTargetPos + Vector3.up * (0.12f * _modelScale), 10, new Color(0.25f, 0.92f, 1.0f), 2.8f * _modelScale, 0.09f * _modelScale, 0.45f, -3.5f, 2.6f);
                    }
                }
            }
            else
            {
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

        // ===================== EXPRESSIVE SEAL HEAD, NECK, EYEBROWS, JAW & WAGGING TONGUE =====================
        private void UpdateHeadAndExpressions(float dt, bool caught, float horizSpeed)
        {
            if (_parts.HeadPivot == null) return;

            float baseHeadPitch = Mathf.Lerp(0f, -64f, _crawlBlend);
            float targetYaw = 0f;
            float targetPitch = baseHeadPitch;
            float headBob = IsChasingActive ? Mathf.Sin(Time.time * (168f / 60f) * Mathf.PI * 2f) * 7f : 0f;

            // Expressive AI reactions: Peppered/Blinded flailing, Opening Door flipper push, Investigating Sound, Searching!
            bool peppered = false, openingDoor = false, investigating = false, searching = false;
            try
            {
                if (_ai != null)
                {
                    peppered = _ai.PepperedEnemy || _ai.IsBlind;
                    openingDoor = _ai.IsOpeningDoor;
                    investigating = _ai.IsFollowingSound;
                    searching = _ai.IsSearching;
                }
            }
            catch { }

            if (peppered)
            {
                // Squeezed shut eyes, frantic head shake & sneezing flail when pepper-sprayed!
                targetYaw = Mathf.Sin(Time.time * 28f) * 34f;
                targetPitch = -10f + Mathf.Cos(Time.time * 22f) * 14f;
                if (_parts.EyelidLeftPivot != null) _parts.EyelidLeftPivot.localRotation = Quaternion.Euler(58f, 0f, 0f);
                if (_parts.EyelidRightPivot != null) _parts.EyelidRightPivot.localRotation = Quaternion.Euler(58f, 0f, 0f);
                if (_parts.LeftFlipperPivot != null) _parts.LeftFlipperPivot.localRotation = Quaternion.Euler(-28f, 52f + Mathf.Sin(Time.time * 24f) * 20f, -36f);
                if (_parts.RightFlipperPivot != null) _parts.RightFlipperPivot.localRotation = Quaternion.Euler(-28f, -52f - Mathf.Sin(Time.time * 24f) * 20f, 36f);
            }
            else if (openingDoor)
            {
                // Reaches right front flipper forward to push the door open!
                if (_parts.RightFlipperPivot != null)
                    _parts.RightFlipperPivot.localRotation = Quaternion.Slerp(_parts.RightFlipperPivot.localRotation, Quaternion.Euler(-12f, -72f, 14f), dt * 14f);
            }
            else if ((IsChasingActive || caught) && _ai != null && _ai.PlayerHead != null)
            {
                Vector3 toPlayer = _ai.PlayerHead.position - _parts.HeadPivot.position;
                Vector3 localDir = _parts.UpperBodyPivot.InverseTransformDirection(toPlayer.normalized);
                targetYaw = Mathf.Clamp(Mathf.Atan2(localDir.x, localDir.z) * Mathf.Rad2Deg, -48f, 48f);
                float lookPitch = -Mathf.Asin(Mathf.Clamp(localDir.y, -0.7f, 0.7f)) * Mathf.Rad2Deg;
                targetPitch = Mathf.Clamp(baseHeadPitch + lookPitch * 0.55f + headBob, -75f, 28f);
            }
            else if (searching)
            {
                // Dramatic left-right detective head scanning!
                targetYaw = Mathf.Sin(Time.time * 2.8f) * 38f;
                targetPitch = baseHeadPitch + 4f + Mathf.Sin(Time.time * 1.6f) * 8f;
            }
            else if (investigating)
            {
                // Alert curious perk-up toward noise!
                targetYaw = Mathf.Sin(Time.time * 2.1f) * 14f;
                targetPitch = baseHeadPitch - 6f;
                _currentHeadTiltDeg = Mathf.Lerp(_currentHeadTiltDeg, 16f, dt * 4f);
            }
            else
            {
                targetYaw = Mathf.Sin(Time.time * 1.15f) * 16f + Mathf.Sin(Time.time * 0.43f) * 8f;
                targetPitch = baseHeadPitch + Mathf.Sin(Time.time * 2.0f) * 5.5f;
            }

            if (_parts.NeckPivot != null)
            {
                float neckRoll = IsChasingActive ? Mathf.Sin(Time.time * (168f / 60f) * Mathf.PI) * 9f : _currentHeadTiltDeg;
                _parts.NeckPivot.localRotation = Quaternion.Slerp(_parts.NeckPivot.localRotation, Quaternion.Euler(0f, targetYaw * 0.35f, neckRoll), dt * 8f);
            }

            _parts.HeadPivot.localRotation = Quaternion.Slerp(
                _parts.HeadPivot.localRotation,
                Quaternion.Euler(targetPitch, targetYaw * 0.65f, 0f),
                dt * 10f
            );

            // Angry furrowed eyebrows during chase vs subtle natural fur tufts nestled inside skull when calm!
            bool angry = IsChasingActive || caught;
            float browAngle = angry ? 32f : (_headTiltTimer > 0f ? -10f : -5f);
            float browY = angry ? 0.198f : (_headTiltTimer > 0f ? 0.214f : 0.208f);
            Vector3 browScale = angry ? new Vector3(1.25f, 1.30f, 1.15f) : Vector3.one;
            if (_parts.BrowLeft != null && _parts.BrowRight != null)
            {
                _parts.BrowLeft.localRotation = Quaternion.Slerp(_parts.BrowLeft.localRotation, Quaternion.Euler(0f, 0f, -browAngle), dt * 10f);
                _parts.BrowRight.localRotation = Quaternion.Slerp(_parts.BrowRight.localRotation, Quaternion.Euler(0f, 0f, browAngle), dt * 10f);
                _parts.BrowLeft.localPosition = Vector3.Lerp(_parts.BrowLeft.localPosition, new Vector3(-0.106f, browY, 0.234f), dt * 10f);
                _parts.BrowRight.localPosition = Vector3.Lerp(_parts.BrowRight.localPosition, new Vector3(0.106f, browY, 0.234f), dt * 10f);
                _parts.BrowLeft.localScale = Vector3.Lerp(_parts.BrowLeft.localScale, browScale, dt * 10f);
                _parts.BrowRight.localScale = Vector3.Lerp(_parts.BrowRight.localScale, browScale, dt * 10f);
            }

            // Closed peaceful mouth when calm; playful open mouth + wagging pink tongue during chase, barking & belly-slaps!
            bool stickOut = IsChasingActive || caught || _barkMouthTimer > 0f || _bellySlapTimer > 0f;
            if (_parts.JawPivot != null)
            {
                float jawOpen = 0f;
                if (caught) jawOpen = 30f + Mathf.Sin(Time.time * 22f) * 14f;
                else if (_barkMouthTimer > 0f) jawOpen = 32f * Mathf.Abs(Mathf.Sin(_barkMouthTimer * 18f));
                else if (IsChasingActive) jawOpen = 18f + Mathf.Sin(Time.time * 12f) * 6f;
                else if (_bellySlapTimer > 0f) jawOpen = 16f;
                _parts.JawPivot.localRotation = Quaternion.Slerp(_parts.JawPivot.localRotation, Quaternion.Euler(jawOpen, 0f, 0f), dt * 18f);
            }
            if (_parts.TonguePivot != null)
            {
                Vector3 targetScale = stickOut ? Vector3.one : new Vector3(0.01f, 0.01f, 0.01f);
                float targetZ = stickOut ? 0.118f : 0.058f;
                float wagYaw = stickOut ? Mathf.Sin(Time.time * 18f) * 20f : 0f;
                float wagPitch = stickOut ? (14f + Mathf.Sin(Time.time * 14f) * 10f) : 0f;
                _parts.TonguePivot.localScale = Vector3.Lerp(_parts.TonguePivot.localScale, targetScale, dt * 18f);
                _parts.TonguePivot.localPosition = Vector3.Lerp(_parts.TonguePivot.localPosition, new Vector3(0f, -0.008f, targetZ), dt * 14f);
                _parts.TonguePivot.localRotation = Quaternion.Slerp(_parts.TonguePivot.localRotation, Quaternion.Euler(wagPitch, wagYaw, 0f), dt * 16f);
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
            if (_vfxPool != null) _vfxPool.Destroy();
            if (_parts != null && _parts.HoverboardRoot != null)
                Destroy(_parts.HoverboardRoot);
        }
    }
}
