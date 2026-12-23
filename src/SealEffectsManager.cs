using System;
using System.Collections.Generic;
using UnityEngine;

namespace GrannyLegacySealMod
{
    /// <summary>
    /// Zero-allocation pooled 3D VFX system for the Hoverboard Seal Mod v2.0.0:
    /// - Glowing hoverboard plasma/RGB chase trails behind both wheels
    /// - Golden/cyan corner-drift sparks
    /// - Hoverboard throw & landing shockwave dust puffs
    /// - Stair belly-crawl impact puffs
    /// - Plush baby seal summoning aura sparkles
    /// </summary>
    public class SealVfxPool
    {
        private class ParticleSlot
        {
            public GameObject Go;
            public Transform Tr;
            public MeshRenderer Mr;
            public Material Mat;
            public Vector3 Vel;
            public float Age;
            public float Life;
            public float StartScale;
            public float EndScale;
            public float Gravity;
            public Vector3 Spin;
            public bool Active;
        }

        private readonly List<ParticleSlot> _slots = new List<ParticleSlot>();
        private Transform _container;
        private int _cursor;

        public SealVfxPool(string name, int capacity, Shader unlitShader, Shader litShader, Mesh particleMesh)
        {
            var root = new GameObject("SealMod_VfxPool_" + name);
            _container = root.transform;

            Shader sh = litShader != null ? litShader : unlitShader;
            for (int i = 0; i < capacity; i++)
            {
                var go = new GameObject($"P_{i}");
                go.transform.SetParent(_container, false);
                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = particleMesh;
                var mr = go.AddComponent<MeshRenderer>();
                var mat = new Material(sh);
                mat.color = Color.cyan;
                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", Color.cyan * 2.2f);
                }
                mr.sharedMaterial = mat;
                go.SetActive(false);

                _slots.Add(new ParticleSlot
                {
                    Go = go,
                    Tr = go.transform,
                    Mr = mr,
                    Mat = mat,
                    Active = false
                });
            }
        }

        public void Emit(Vector3 worldPos, Vector3 velocity, Color color, float startScale, float endScale, float life, float gravity = 0f, float emissionBoost = 2.4f)
        {
            if (_slots.Count == 0 || _container == null) return;
            var s = _slots[_cursor];
            _cursor = (_cursor + 1) % _slots.Count;
            if (s.Go == null) return;

            s.Active = true;
            s.Age = 0f;
            s.Life = Mathf.Max(0.05f, life);
            s.Vel = velocity;
            s.StartScale = startScale;
            s.EndScale = endScale;
            s.Gravity = gravity;
            s.Spin = new Vector3(
                UnityEngine.Random.Range(-360f, 360f),
                UnityEngine.Random.Range(-360f, 360f),
                UnityEngine.Random.Range(-360f, 360f)
            );

            s.Tr.position = worldPos;
            s.Tr.localScale = Vector3.one * startScale;
            s.Mat.color = color;
            if (s.Mat.HasProperty("_EmissionColor"))
                s.Mat.SetColor("_EmissionColor", color * emissionBoost);
            if (!s.Go.activeSelf) s.Go.SetActive(true);
        }

        public void EmitBurst(Vector3 worldPos, int count, Color color, float speed, float startScale, float life, float gravity = -4.5f, float emissionBoost = 2.6f)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 dir = UnityEngine.Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) * 0.85f + 0.15f;
                Emit(worldPos, dir * (speed * UnityEngine.Random.Range(0.55f, 1.35f)), color, startScale, startScale * 0.05f, life * UnityEngine.Random.Range(0.7f, 1.2f), gravity, emissionBoost);
            }
        }

        public void Update(float dt)
        {
            for (int i = 0; i < _slots.Count; i++)
            {
                var s = _slots[i];
                if (!s.Active || s.Go == null) continue;
                s.Age += dt;
                if (s.Age >= s.Life)
                {
                    s.Active = false;
                    s.Go.SetActive(false);
                    continue;
                }
                float u = s.Age / s.Life;
                s.Vel.y += s.Gravity * dt;
                s.Tr.position += s.Vel * dt;
                s.Tr.Rotate(s.Spin * dt, Space.Self);
                float sc = Mathf.Lerp(s.StartScale, s.EndScale, u * u);
                s.Tr.localScale = Vector3.one * Mathf.Max(0.001f, sc);
            }
        }

        public void Destroy()
        {
            if (_container != null) UnityEngine.Object.Destroy(_container.gameObject);
            _slots.Clear();
        }
    }

    /// <summary>
    /// Minimal sleek auto-fading HUD toast banner for v2.0.0 events & hotkeys.
    /// </summary>
    public static class SealToastHud
    {
        private static string _message = "";
        private static float _expireTime;

        public static void Show(string msg, float duration = 2.8f)
        {
            _message = msg ?? "";
            _expireTime = Time.unscaledTime + duration;
        }

        public static void Draw()
        {
            if (string.IsNullOrEmpty(_message) || Time.unscaledTime > _expireTime) return;
            float remain = _expireTime - Time.unscaledTime;
            float alpha = Mathf.Clamp01(remain * 1.8f);

            Color prev = GUI.color;
            GUI.color = new Color(1f, 0.96f, 0.85f, alpha * 0.94f);
            float w = Mathf.Clamp(_message.Length * 9.5f + 56f, 260f, 680f);
            GUI.Box(new Rect(18f, 18f, w, 34f), _message);
            GUI.color = prev;
        }
    }
}
