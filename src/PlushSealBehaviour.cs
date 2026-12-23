using System;
using System.Collections.Generic;
using UnityEngine;

namespace GrannyLegacySealMod
{
    public static class PlushSealRegistry
    {
        private static readonly Dictionary<int, PlushSealBehaviour> _byHostId = new Dictionary<int, PlushSealBehaviour>();

        public static bool TryGet(GameObject host, out PlushSealBehaviour plush)
        {
            plush = null;
            if (host == null) return false;
            int id = host.GetInstanceID();
            if (_byHostId.TryGetValue(id, out var existing))
            {
                if (existing != null)
                {
                    plush = existing;
                    return true;
                }
                _byHostId.Remove(id);
            }
            return false;
        }

        public static bool IsInsideAnyRegisteredPlush(Transform t)
        {
            Transform cur = t;
            while (cur != null)
            {
                if (_byHostId.ContainsKey(cur.gameObject.GetInstanceID()))
                    return true;
                cur = cur.parent;
            }
            return false;
        }

        public static void Register(GameObject host, PlushSealBehaviour plush)
        {
            if (host == null || plush == null) return;
            _byHostId[host.GetInstanceID()] = plush;
        }

        public static void Unregister(GameObject host)
        {
            if (host == null) return;
            _byHostId.Remove(host.GetInstanceID());
        }
    }

    /// <summary>
    /// Replaces Granny Legacy's Teddy Bear EVERYWHERE (world pickups, freshly dropped/thrown prefabs,
    /// player's hand TeddyH/TeddyHand/H_TE, and crib TeddyObj) with an adorable 3D Plush Baby Seal ("белёк")!
    /// Features frame-0 drop replacement, elastic physics bounce-squeaks when tossed onto stairs/obstacles,
    /// and spooky ruby-red glowing eyes when summoning Mama Seal!
    /// </summary>
    public class PlushSealBehaviour : MonoBehaviour
    {
        public PlushSealBehaviour(IntPtr ptr) : base(ptr) { }

        private PlushSealParts _parts;
        private readonly HashSet<int> _ourRendererIds = new HashSet<int>();
        private readonly List<Renderer> _cachedOrigRenderers = new List<Renderer>();
        private bool _initialized;
        private bool _isHeldInHand;
        private bool _isCrib;
        private bool _isMenuPreview;
        private bool _forceRedEyesDemo;
        private CribTrigger _cribTrigger;
        private Rigidbody _rb;
        private Vector3 _prevVel;
        private float _bounceSquash;
        private float _bounceSfxCooldown;
        private float _hideScanTimer;
        private float _squeakCooldown;
        private bool _wasActive;
        private Vector3 _basePlushScale = Vector3.one;
        private Vector3 _basePlushLocalPos = Vector3.zero;
        private float _cribFadeScale = 1f;
        private AudioSource _sfxSource;
        private float _phaseOffset;

        public void Initialize(bool isHeldInHand, bool isCrib, bool isMenuPreview = false, CribTrigger cribTrigger = null)
        {
            if (_initialized) return;
            _initialized = true;
            _isHeldInHand = isHeldInHand;
            _isCrib = isCrib;
            _isMenuPreview = isMenuPreview;
            _cribTrigger = cribTrigger;
            _phaseOffset = UnityEngine.Random.Range(0f, 6.28f);

            SealAudioBank.EnsureLoaded(Plugin.PluginDir);

            // Clean up any stale cloned SealMod_ child in case Unity instantiated a clone of a modded Teddy!
            for (int c = transform.childCount - 1; c >= 0; c--)
            {
                var ch = transform.GetChild(c);
                if (ch != null && ch.name != null && ch.name.StartsWith("SealMod_"))
                    Destroy(ch.gameObject);
            }

            // Measure original Teddy's exact local bounding box (works even if Teddy is currently inactive!)
            MeasureOriginalTeddyLocalBounds(out Vector3 localCenter, out float localMinY, out float origWorldHeight, out Vector3 invScale);

            string tag = isMenuPreview ? "MenuPreview" : (isHeldInHand ? "Hand" : (isCrib ? "Crib" : "World"));
            _parts = SealModelBuilder.BuildPlushBabySeal(gameObject, tag);

            if (isMenuPreview)
            {
                _basePlushLocalPos = Vector3.zero;
                _basePlushScale = Vector3.one;
            }
            else
            {
                // Canonical plush height is ~0.56 units; match original Teddy's real world height cleanly!
                float targetWorldH = origWorldHeight > 0.04f
                    ? Mathf.Clamp(origWorldHeight * 1.06f, 0.10f, 1.85f)
                    : (isHeldInHand ? 0.22f : 1.35f);
                float uniformWorldScale = targetWorldH / 0.56f;
                _basePlushScale = invScale * uniformWorldScale;
                _basePlushLocalPos = new Vector3(localCenter.x, localMinY, localCenter.z);
            }

            _parts.Root.transform.localPosition = _basePlushLocalPos;
            _parts.Root.transform.localScale = _basePlushScale;

            foreach (var r in _parts.AllRenderers)
                if (r != null) _ourRendererIds.Add(r.GetInstanceID());

            if (!isMenuPreview)
            {
                HideOriginalTeddyRenderers();
                _rb = GetComponent<Rigidbody>() ?? GetComponentInParent<Rigidbody>();
            }

            // AudioSource on EVERY plush seal so both pickup AND stair-bounce squeaks work!
            var sfxGo = new GameObject("PlushSqueakSource");
            sfxGo.transform.SetParent(_parts.Root.transform, false);
            _sfxSource = sfxGo.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = (isHeldInHand || isMenuPreview) ? 0f : 0.88f;
            _sfxSource.minDistance = 2.0f;
            _sfxSource.maxDistance = 22.0f;
            _sfxSource.volume = 0.88f;

            _wasActive = gameObject.activeInHierarchy;
            Plugin.Log.LogInfo($"[PlushSeal] Replaced Teddy '{gameObject.name}' ({tag})! origH={origWorldHeight:F2}, scale={_basePlushScale}, hasRb={_rb != null}");
        }

        public void SetForceRedEyesDemo(bool red)
        {
            _forceRedEyesDemo = red;
            if (red) PlaySqueak();
        }

        public void PlaySqueak()
        {
            if (_squeakCooldown > 0f) return;
            _squeakCooldown = 1.0f;
            if (_sfxSource != null && SealAudioBank.SealPlushSqueak != null)
            {
                _sfxSource.pitch = UnityEngine.Random.Range(0.94f, 1.08f);
                _sfxSource.PlayOneShot(SealAudioBank.SealPlushSqueak, 0.90f);
            }
        }

        private void PlayBounceSqueak(float intensity)
        {
            if (_bounceSfxCooldown > 0f) return;
            _bounceSfxCooldown = 0.24f;
            _bounceSquash = Mathf.Clamp01(0.45f + intensity * 0.12f);
            var clip = SealAudioBank.SealPlushBounce ?? SealAudioBank.SealPlushSqueak;
            if (_sfxSource != null && clip != null)
            {
                _sfxSource.pitch = UnityEngine.Random.Range(0.92f, 1.24f);
                _sfxSource.PlayOneShot(clip, Mathf.Clamp(0.45f + intensity * 0.10f, 0.45f, 0.95f));
            }
        }

        private void MeasureOriginalTeddyLocalBounds(out Vector3 localCenter, out float localMinY, out float origWorldHeight, out Vector3 invScale)
        {
            Vector3 ls = transform.lossyScale;
            invScale = new Vector3(
                Mathf.Abs(ls.x) > 0.001f ? 1f / Mathf.Abs(ls.x) : 1f,
                Mathf.Abs(ls.y) > 0.001f ? 1f / Mathf.Abs(ls.y) : 1f,
                Mathf.Abs(ls.z) > 0.001f ? 1f / Mathf.Abs(ls.z) : 1f
            );

            localCenter = Vector3.zero;
            localMinY = 0f;
            origWorldHeight = 0f;

            Vector3 minL = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            Vector3 maxL = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            bool found = false;

            // 1. Inspect MeshFilters directly (works accurately even on INACTIVE TeddyHand / Crib / Prefab Teddy!)
            var mfs = GetComponentsInChildren<MeshFilter>(true);
            if (mfs != null)
            {
                for (int i = 0; i < mfs.Length; i++)
                {
                    var mf = mfs[i];
                    if (mf == null || mf.sharedMesh == null) continue;
                    if (IsInsideOurPlush(mf.transform)) continue;
                    Bounds b = mf.sharedMesh.bounds;
                    if (b.size.sqrMagnitude < 0.00001f) continue;

                    Vector3 c = b.center;
                    Vector3 e = b.extents;
                    for (int sx = -1; sx <= 1; sx += 2)
                    for (int sy = -1; sy <= 1; sy += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        Vector3 worldPt = mf.transform.TransformPoint(c + new Vector3(e.x * sx, e.y * sy, e.z * sz));
                        Vector3 localPt = transform.InverseTransformPoint(worldPt);
                        minL = Vector3.Min(minL, localPt);
                        maxL = Vector3.Max(maxL, localPt);
                        found = true;
                    }
                }
            }

            // 2. Fallback to SkinnedMeshRenderers if Teddy uses a skinned mesh!
            if (!found)
            {
                var smrs = GetComponentsInChildren<SkinnedMeshRenderer>(true);
                if (smrs != null)
                {
                    for (int i = 0; i < smrs.Length; i++)
                    {
                        var smr = smrs[i];
                        if (smr == null || IsInsideOurPlush(smr.transform)) continue;
                        Bounds b = smr.localBounds;
                        if (b.size.sqrMagnitude < 0.00001f) b = smr.bounds;
                        if (b.size.sqrMagnitude < 0.00001f) continue;
                        Vector3 c = b.center;
                        Vector3 e = b.extents;
                        for (int sx = -1; sx <= 1; sx += 2)
                        for (int sy = -1; sy <= 1; sy += 2)
                        for (int sz = -1; sz <= 1; sz += 2)
                        {
                            Vector3 worldPt = smr.transform.TransformPoint(c + new Vector3(e.x * sx, e.y * sy, e.z * sz));
                            Vector3 localPt = transform.InverseTransformPoint(worldPt);
                            minL = Vector3.Min(minL, localPt);
                            maxL = Vector3.Max(maxL, localPt);
                            found = true;
                        }
                    }
                }
            }

            if (found)
            {
                localCenter = (minL + maxL) * 0.5f;
                localMinY = minL.y;
                float localH = maxL.y - minL.y;
                origWorldHeight = localH * Mathf.Abs(ls.y);
            }
        }

        private bool IsInsideOurPlush(Transform t)
        {
            Transform cur = t;
            while (cur != null && cur != transform)
            {
                if (cur.name != null && cur.name.StartsWith("SealMod_")) return true;
                cur = cur.parent;
            }
            return false;
        }

        public void HideOriginalTeddyRenderers()
        {
            if (_cachedOrigRenderers.Count == 0)
            {
                var rends = GetComponentsInChildren<Renderer>(true);
                if (rends != null)
                {
                    for (int i = 0; i < rends.Length; i++)
                    {
                        var r = rends[i];
                        if (r == null) continue;
                        if (_ourRendererIds.Contains(r.GetInstanceID())) continue;
                        if (IsInsideOurPlush(r.transform)) continue;
                        _cachedOrigRenderers.Add(r);
                    }
                }
            }
            for (int i = 0; i < _cachedOrigRenderers.Count; i++)
            {
                var r = _cachedOrigRenderers[i];
                if (r != null && r.enabled) r.enabled = false;
            }
        }

        public void Start()
        {
            if (_initialized && !_isMenuPreview)
                HideOriginalTeddyRenderers();
        }

        public void OnEnable()
        {
            if (_initialized)
            {
                if (!_isMenuPreview) HideOriginalTeddyRenderers();
                if (_isHeldInHand)
                {
                    PlaySqueak();
                    SealToastHud.Show("🧸 Плюшевый тюленчик призвал Маму-тюленя!");
                }
            }
        }

        public void Update()
        {
            if (!_initialized || _parts == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0.00001f) return;

            if (_squeakCooldown > 0f) _squeakCooldown -= dt;
            if (_bounceSfxCooldown > 0f) _bounceSfxCooldown -= dt;
            if (_bounceSquash > 0f) _bounceSquash = Mathf.MoveTowards(_bounceSquash, 0f, dt * 4.5f);

            bool activeNow = gameObject.activeInHierarchy;
            if (activeNow && !_wasActive && _isHeldInHand)
            {
                PlaySqueak();
                SealToastHud.Show("🧸 Плюшевый тюленчик призвал Маму-тюленя!");
            }
            _wasActive = activeNow;

            // Zero-allocation cached hide check (every 0.5s, 0 allocations!)
            if (!_isMenuPreview)
            {
                _hideScanTimer -= dt;
                if (_hideScanTimer <= 0f)
                {
                    _hideScanTimer = 0.5f;
                    HideOriginalTeddyRenderers();
                }

                // Detect bounces when thrown/dropped onto stairs or obstacles -> elastic squish + cute squeak!
                if (!_isHeldInHand && !_isCrib && _rb != null)
                {
                    Vector3 curVel = _rb.velocity;
                    float dv = (curVel - _prevVel).magnitude;
                    if (dv > 2.2f && _prevVel.magnitude > 1.2f)
                    {
                        PlayBounceSqueak(dv);
                    }
                    _prevVel = curVel;
                }
            }

            float t = Time.time + _phaseOffset;
            bool summoning = _forceRedEyesDemo || (_isHeldInHand && activeNow) || Plugin.IsTeddySummoningGranny;

            // Spooky-cute pure crimson-red button eyes when summoning Mama Seal!
            if (_parts.EyeMat != null && _parts.EyeMat.HasProperty("_EmissionColor"))
            {
                if (summoning && (_isHeldInHand || _isMenuPreview))
                {
                    _parts.EyeMat.color = new Color(0.95f, 0.02f, 0.02f);
                    _parts.EyeMat.EnableKeyword("_EMISSION");
                    float pulse = 1.25f + Mathf.Sin(t * 9.5f) * 0.35f;
                    _parts.EyeMat.SetColor("_EmissionColor", new Color(1.0f, 0.0f, 0.0f) * pulse);
                }
                else
                {
                    _parts.EyeMat.color = new Color(0.02f, 0.02f, 0.025f);
                    _parts.EyeMat.SetColor("_EmissionColor", Color.black);
                }
            }

            // Crib fade-out synced with Slendrina's crib cutscene!
            if (_isCrib && _cribTrigger != null && _cribTrigger.TeddyFade)
            {
                _cribFadeScale = Mathf.MoveTowards(_cribFadeScale, 0.001f, dt * 0.65f);
                _parts.Root.transform.localScale = _basePlushScale * _cribFadeScale;
            }
            else if (_isCrib && _cribFadeScale < 1f)
            {
                _cribFadeScale = 1f;
                _parts.Root.transform.localScale = _basePlushScale;
            }

            // Adorable squishy plush animations!
            if (_isHeldInHand || _isMenuPreview)
            {
                float breath = Mathf.Sin(t * 3.8f);
                float excite = summoning ? Mathf.Sin(t * 16f) * 0.015f : 0f;
                float bobY = Mathf.Sin(t * 3.2f) * 0.014f;

                _parts.BodyPivot.localPosition = new Vector3(excite, 0.19f + bobY, 0f);
                _parts.BodyPivot.localRotation = Quaternion.Euler(Mathf.Sin(t * 2.4f) * 4f, 0f, Mathf.Sin(t * 2.8f) * (summoning ? 7f : 4f));
                _parts.BodyPivot.localScale = new Vector3(1f + breath * 0.035f, 1f - breath * 0.025f, 1f + breath * 0.035f);

                if (_parts.HeadPivot != null)
                {
                    float headTilt = Mathf.Sin(t * 1.9f) * 14f;
                    float headNod = Mathf.Sin(t * 3.6f) * 6f;
                    _parts.HeadPivot.localRotation = Quaternion.Euler(headNod, Mathf.Sin(t * 1.4f) * 12f, headTilt);
                }

                float flap = Mathf.Sin(t * (summoning ? 14f : 4.5f)) * (summoning ? 16f : 7f);
                if (_parts.LeftFlipperPivot != null)
                    _parts.LeftFlipperPivot.localRotation = Quaternion.Euler(14f, 38f + flap * 0.5f, 44f - flap);
                if (_parts.RightFlipperPivot != null)
                    _parts.RightFlipperPivot.localRotation = Quaternion.Euler(14f, -38f - flap * 0.5f, -44f + flap);
                if (_parts.TailPivot != null)
                    _parts.TailPivot.localRotation = Quaternion.Euler(0f, Mathf.Sin(t * 10f) * 18f, 0f);

                if (_isHeldInHand && Camera.main != null)
                {
                    Vector3 toCam = Camera.main.transform.position - _parts.Root.transform.position;
                    if (toCam.sqrMagnitude > 0.001f)
                    {
                        Quaternion lookWorld = Quaternion.LookRotation(toCam.normalized, Camera.main.transform.up);
                        _parts.Root.transform.rotation = Quaternion.Slerp(_parts.Root.transform.rotation, lookWorld, Mathf.Clamp01(dt * 10f));
                    }
                }
            }
            else
            {
                // World pickup / thrown / Crib plushie: elastic squash on bounce + gentle head charm!
                float sq = Mathf.Sin(_bounceSquash * Mathf.PI) * 0.24f;
                _parts.BodyPivot.localScale = new Vector3(1f + sq, 1f - sq * 0.85f, 1f + sq);
                float gentle = Mathf.Sin(t * 2.2f);
                if (_parts.HeadPivot != null)
                    _parts.HeadPivot.localRotation = Quaternion.Euler(0f, 0f, gentle * 4.5f);
            }
        }

        public void OnDestroy()
        {
            PlushSealRegistry.Unregister(gameObject);
        }
    }
}
