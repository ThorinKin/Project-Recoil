// Assets/Scripts/Presentation/Common/FlashColorPresenter.cs
// 总注释：通用闪色组件；受击时立即打出闪白，再靠弹簧回弹。

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LiangWu.GameFeel
{
    public sealed class FlashColorPresenter : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        [System.Serializable]
        private sealed class RendererColorBinding
        {
            public Renderer renderer;
            public string colorProperty = "_BaseColor";
            [HideInInspector] public int colorPropertyId;
            [HideInInspector] public Color baseColor = Color.white;
            [HideInInspector] public bool valid;
        }

        [SerializeField] private bool autoCollectTargets = true;
        [SerializeField] private bool includeChildren = true;
        [SerializeField] private bool useUnscaledTime;

        [Header("Spring")]
        [SerializeField, Range(0f, 4f)] private float dampingRatio = 0.65f;
        [SerializeField, Min(0f)] private float frequency = 12f;

        [Header("Flash")]
        [SerializeField, Range(0f, 1f)] private float baseFlashAmount = 0.95f;
        [SerializeField] private float flashVelocity = 2f;
        [SerializeField] private Color flashColor = Color.white;

        [Header("手动指定（留空则自动收集）")]
        [SerializeField] private List<SpriteRenderer> spriteRenderers = new List<SpriteRenderer>();
        [SerializeField] private List<Graphic> graphics = new List<Graphic>();
        [SerializeField] private List<RendererColorBinding> renderers = new List<RendererColorBinding>();

        private readonly List<MaterialPropertyBlock> _mpbs = new List<MaterialPropertyBlock>();
        private readonly List<Color> _spriteBaseColors = new List<Color>();
        private readonly List<Color> _graphicBaseColors = new List<Color>();
        private SpringFloat _spring;
        private bool _initialized;

        // 运行时调参；给外部脚本把闪白参数调到指定值用。
        public void SetRuntimeTuning(
            float newDampingRatio,
            float newFrequency,
            float newBaseFlashAmount,
            float newFlashVelocity)
        {
            dampingRatio = Mathf.Clamp(newDampingRatio, 0f, 4f);
            frequency = Mathf.Max(0f, newFrequency);
            baseFlashAmount = Mathf.Clamp01(newBaseFlashAmount);
            flashVelocity = newFlashVelocity;
        }

        private void Awake()
        {
            InitIfNeeded();
        }

        private void OnEnable()
        {
            InitIfNeeded();
        }

        private void Update()
        {
            if (!_initialized)
            {
                return;
            }

            float dt = HitStopService.GetDeltaTime(useUnscaledTime);
            _spring.SetTarget(0f);

            float t = _spring.Step(dt, dampingRatio, frequency);
            t = Mathf.Clamp01(t);

            ApplyColor(t);
        }

        private void OnDisable()
        {
            if (_initialized)
            {
                ApplyColor(0f);
            }
        }

        public void Flash()
        {
            Flash(1f);
        }

        public void Flash(float strength)
        {
            InitIfNeeded();

            float s = Mathf.Max(0f, strength);
            if (s <= 0f)
            {
                return;
            }

            float current = Mathf.Clamp01(_spring.Value);
            float targetValue = Mathf.Max(current, baseFlashAmount * s);

            _spring.AddOffset(targetValue - current);
            _spring.AddVelocity(flashVelocity * s);

            ApplyColor(Mathf.Clamp01(_spring.Value));
        }

        public void Flash(Color overrideColor, float strength = 1f)
        {
            flashColor = overrideColor;
            Flash(strength);
        }

        public void ResetStateImmediate()
        {
            InitIfNeeded();
            _spring.Reset(0f);
            ApplyColor(0f);
        }

        private void InitIfNeeded()
        {
            if (_initialized)
            {
                return;
            }

            if (autoCollectTargets)
            {
                CollectTargets();
            }

            CacheBaseColors();
            _spring = new SpringFloat(0f);
            _initialized = true;
        }

        private void CollectTargets()
        {
            spriteRenderers.Clear();
            graphics.Clear();
            renderers.Clear();

            if (includeChildren)
            {
                spriteRenderers.AddRange(GetComponentsInChildren<SpriteRenderer>(true));
                graphics.AddRange(GetComponentsInChildren<Graphic>(true));

                Renderer[] foundRenderers = GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < foundRenderers.Length; i++)
                {
                    Renderer r = foundRenderers[i];
                    if (r is SpriteRenderer)
                    {
                        continue;
                    }

                    renderers.Add(new RendererColorBinding { renderer = r });
                }
            }
            else
            {
                SpriteRenderer sr = GetComponent<SpriteRenderer>();
                if (sr != null)
                {
                    spriteRenderers.Add(sr);
                }

                Graphic g = GetComponent<Graphic>();
                if (g != null)
                {
                    graphics.Add(g);
                }

                Renderer r = GetComponent<Renderer>();
                if (r != null && !(r is SpriteRenderer))
                {
                    renderers.Add(new RendererColorBinding { renderer = r });
                }
            }
        }

        private void CacheBaseColors()
        {
            _spriteBaseColors.Clear();
            _graphicBaseColors.Clear();
            _mpbs.Clear();

            for (int i = 0; i < spriteRenderers.Count; i++)
            {
                _spriteBaseColors.Add(spriteRenderers[i] != null ? spriteRenderers[i].color : Color.white);
            }

            for (int i = 0; i < graphics.Count; i++)
            {
                _graphicBaseColors.Add(graphics[i] != null ? graphics[i].color : Color.white);
            }

            for (int i = 0; i < renderers.Count; i++)
            {
                RendererColorBinding binding = renderers[i];
                MaterialPropertyBlock mpb = new MaterialPropertyBlock();
                _mpbs.Add(mpb);

                if (binding == null || binding.renderer == null)
                {
                    continue;
                }

                Material sharedMat = binding.renderer.sharedMaterial;
                if (sharedMat == null)
                {
                    continue;
                }

                int propertyId;
                if (!string.IsNullOrEmpty(binding.colorProperty) && sharedMat.HasProperty(binding.colorProperty))
                {
                    propertyId = Shader.PropertyToID(binding.colorProperty);
                }
                else if (sharedMat.HasProperty(BaseColorId))
                {
                    propertyId = BaseColorId;
                }
                else if (sharedMat.HasProperty(ColorId))
                {
                    propertyId = ColorId;
                }
                else
                {
                    propertyId = -1;
                }

                binding.colorPropertyId = propertyId;
                binding.valid = propertyId != -1;
                if (binding.valid)
                {
                    binding.baseColor = sharedMat.GetColor(propertyId);
                }
            }
        }

        private void ApplyColor(float t)
        {
            for (int i = 0; i < spriteRenderers.Count; i++)
            {
                SpriteRenderer sr = spriteRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                Color baseColor = i < _spriteBaseColors.Count ? _spriteBaseColors[i] : Color.white;
                sr.color = Color.LerpUnclamped(baseColor, flashColor, t);
            }

            for (int i = 0; i < graphics.Count; i++)
            {
                Graphic g = graphics[i];
                if (g == null)
                {
                    continue;
                }

                Color baseColor = i < _graphicBaseColors.Count ? _graphicBaseColors[i] : Color.white;
                g.color = Color.LerpUnclamped(baseColor, flashColor, t);
            }

            for (int i = 0; i < renderers.Count; i++)
            {
                RendererColorBinding binding = renderers[i];
                if (binding == null || binding.renderer == null || !binding.valid)
                {
                    continue;
                }

                MaterialPropertyBlock mpb = i < _mpbs.Count ? _mpbs[i] : null;
                if (mpb == null)
                {
                    continue;
                }

                binding.renderer.GetPropertyBlock(mpb);
                mpb.SetColor(binding.colorPropertyId, Color.LerpUnclamped(binding.baseColor, flashColor, t));
                binding.renderer.SetPropertyBlock(mpb);
            }
        }
    }
}