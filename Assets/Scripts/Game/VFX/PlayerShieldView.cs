using DG.Tweening;
using UnityEngine;
using ZeroWalker.Framework.Content;
using ZeroWalker.Player;

namespace ZeroWalker.VFX
{
    /// <summary>
    /// 2 技能的反击防御护罩表现：订阅 PlayerStatusMgr.CounterDefenseChanged。
    /// 运行时在玩家脚下到头顶之间生成一个浅蓝色球型护罩（不依赖额外美术资源），
    /// 随玩家移动，6 秒防御状态结束后淡出。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerShieldView : MonoBehaviour
    {
        private const int TextureSize = 256;
        private const int ShieldSortingOrder = 7;
        private const float FadeDuration = 0.15f;

        private static readonly Color ShieldTint = new Color(0.62f, 0.86f, 1f, 1f);

        private SpriteRenderer _renderer;
        private Sprite _sprite;
        private Texture2D _texture;
        private Tween _fadeTween;
        private float _alpha;

        private void Awake()
        {
            CreateVisual();
            ApplyAlpha(0f);
        }

        private void OnEnable()
        {
            PlayerStatusMgr.Instance.CounterDefenseChanged += HandleCounterDefenseChanged;
            ApplyDefenseState(PlayerStatusMgr.Instance.CounterDefenseActive, true);
        }

        private void OnDisable()
        {
            PlayerStatusMgr.Instance.CounterDefenseChanged -= HandleCounterDefenseChanged;
            KillFade();
        }

        private void OnDestroy()
        {
            KillFade();

            if (_renderer != null)
            {
                Destroy(_renderer.gameObject);
            }

            if (_sprite != null)
            {
                Destroy(_sprite);
            }

            if (_texture != null)
            {
                Destroy(_texture);
            }
        }

        private void HandleCounterDefenseChanged(bool active)
        {
            ApplyDefenseState(active, false);
        }

        private void ApplyDefenseState(bool active, bool immediate)
        {
            if (_renderer == null)
            {
                return;
            }

            KillFade();

            if (immediate)
            {
                _renderer.enabled = active;
                ApplyAlpha(active ? 1f : 0f);
                return;
            }

            if (active)
            {
                _renderer.enabled = true;
                _fadeTween = DOTween.To(
                        () => _alpha,
                        ApplyAlpha,
                        1f,
                        FadeDuration)
                    .SetUpdate(true)
                    .OnComplete(() => _fadeTween = null);
                return;
            }

            _fadeTween = DOTween.To(
                    () => _alpha,
                    ApplyAlpha,
                    0f,
                    FadeDuration)
                .SetUpdate(true)
                .OnComplete(() =>
                {
                    _fadeTween = null;
                    if (_renderer != null)
                    {
                        _renderer.enabled = false;
                    }
                });
        }

        private void ApplyAlpha(float alpha)
        {
            _alpha = alpha;
            if (_renderer == null)
            {
                return;
            }

            var color = ShieldTint;
            color.a = alpha;
            _renderer.color = color;
        }

        private void KillFade()
        {
            if (_fadeTween != null && _fadeTween.IsActive())
            {
                _fadeTween.Kill(false);
            }

            _fadeTween = null;
        }

        private void CreateVisual()
        {
            _texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false)
            {
                name = "PlayerShield",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color32[TextureSize * TextureSize];
            var center = (TextureSize - 1) * 0.5f;
            var radius = TextureSize * 0.5f;

            for (var y = 0; y < TextureSize; y++)
            {
                for (var x = 0; x < TextureSize; x++)
                {
                    var dx = (x - center) / radius;
                    var dy = (y - center) / radius;
                    var distance = Mathf.Sqrt(dx * dx + dy * dy);

                    // 很淡的空间填充 + 靠近球壳的浅蓝色亮边，让圆形读作一个透明球。
                    var fill = distance < 0.9f
                        ? Mathf.Lerp(0.05f, 0.14f, distance / 0.9f)
                        : 0f;
                    var rim = Mathf.Exp(-Mathf.Pow((distance - 0.88f) / 0.05f, 2f)) * 0.65f;
                    var alpha = Mathf.Clamp01(fill + rim);
                    if (distance > 0.96f)
                    {
                        alpha *= Mathf.Clamp01((1f - distance) / 0.04f);
                    }

                    pixels[y * TextureSize + x] = new Color32(
                        255,
                        255,
                        255,
                        (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            _texture.SetPixels32(pixels);
            _texture.Apply(false, true);

            _sprite = Sprite.Create(
                _texture,
                new Rect(0f, 0f, TextureSize, TextureSize),
                new Vector2(0.5f, 0.5f),
                TextureSize,
                0,
                SpriteMeshType.FullRect);
            _sprite.name = "PlayerShield";

            var visual = new GameObject("ShieldVisual");
            visual.transform.SetParent(transform, false);
            var playerTuning = ContentLoader.Current.player;
            visual.transform.localPosition = new Vector3(0f, playerTuning.skill2ShieldCenterY, 0f);
            visual.transform.localScale = Vector3.one * (playerTuning.skill2ShieldRadius * 2f);

            _renderer = visual.AddComponent<SpriteRenderer>();
            _renderer.sprite = _sprite;
            _renderer.color = ShieldTint;
            _renderer.sortingOrder = ShieldSortingOrder;
            _renderer.enabled = false;
        }
    }
}
