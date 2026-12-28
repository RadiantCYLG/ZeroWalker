using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;
using ZeroWalker.Framework.Content;
using ZeroWalker.Player;

namespace ZeroWalker.UI
{
    /// <summary>
    /// 战斗 HUD：左下角显示血量（初始 200）与冲刺气力条。
    /// 数据只从 PlayerStatusMgr 读取；冲刺触发时气力清零，
    /// 用 DoTween 在剩余冷却时间内线性回满。
    /// </summary>
    public class GameHudPanel : BasePanel
    {
        [SerializeField] private Text healthLabel;
        [SerializeField] private Text healthValue;
        [SerializeField] private Text staminaLabel;
        [SerializeField] private RectTransform healthSegmentsRoot;
        [SerializeField] private RectTransform[] healthSegmentRoots;
        [SerializeField] private Image[] healthSegmentFills;
        [SerializeField] private RectTransform staminaBarRoot;
        [SerializeField] private Image staminaFill;

        private Tween _staminaTween;
        private float _stamina01 = 1f;

        protected override void Init()
        {
            healthLabel.text = ContentLoader.GetText("hud_health_label");
            staminaLabel.text = ContentLoader.GetText("hud_stamina_label");

            ApplyLayout();

            PlayerStatusMgr.Instance.HealthChanged += HandleHealthChanged;
            PlayerStatusMgr.Instance.DashStarted += HandleDashStarted;
        }

        public override void ShowMe()
        {
            base.ShowMe();

            var status = PlayerStatusMgr.Instance;
            SetHealth(status.Health, status.MaxHealth);
            StartStaminaRecovery(status.DashRecovery01, status.DashCooldownRemaining);
        }

        protected override void OnDestroy()
        {
            PlayerStatusMgr.Instance.HealthChanged -= HandleHealthChanged;
            PlayerStatusMgr.Instance.DashStarted -= HandleDashStarted;
            KillStaminaTween();
            base.OnDestroy();
        }

        /// <summary>按 ui.json 同步分段尺寸与气力条尺寸，避免改表后还要重做预制体。</summary>
        private void ApplyLayout()
        {
            var tuning = ContentLoader.Current.ui;
            var count = healthSegmentFills != null ? healthSegmentFills.Length : 0;

            if (healthSegmentsRoot != null)
            {
                var totalWidth = count * tuning.hudHealthSegmentWidth
                    + Mathf.Max(0, count - 1) * tuning.hudHealthSegmentGap;
                healthSegmentsRoot.sizeDelta = new Vector2(totalWidth, tuning.hudHealthSegmentHeight);
            }

            for (var i = 0; i < count; i++)
            {
                if (healthSegmentRoots == null || i >= healthSegmentRoots.Length)
                {
                    continue;
                }

                var segment = healthSegmentRoots[i];
                if (segment == null)
                {
                    continue;
                }

                segment.sizeDelta = new Vector2(tuning.hudHealthSegmentWidth, tuning.hudHealthSegmentHeight);
                segment.anchoredPosition = new Vector2(
                    i * (tuning.hudHealthSegmentWidth + tuning.hudHealthSegmentGap),
                    0f);
            }

            if (staminaBarRoot != null)
            {
                staminaBarRoot.sizeDelta = new Vector2(tuning.hudStaminaBarWidth, tuning.hudStaminaBarHeight);
            }
        }

        private void HandleHealthChanged(int current, int max)
        {
            SetHealth(current, max);
        }

        private void HandleDashStarted(float cooldownDuration)
        {
            StartStaminaRecovery(0f, cooldownDuration);
        }

        private void SetHealth(int current, int max)
        {
            if (healthValue != null)
            {
                healthValue.text = current + "/" + max;
            }

            if (healthSegmentFills == null)
            {
                return;
            }

            var count = healthSegmentFills.Length;
            for (var i = 0; i < count; i++)
            {
                var fill = 0f;
                if (max > 0 && count > 0)
                {
                    var start = max * i / (float)count;
                    var end = max * (i + 1) / (float)count;
                    fill = Mathf.Clamp01((current - start) / (end - start));
                }

                var image = healthSegmentFills[i];
                if (image == null)
                {
                    continue;
                }

                image.fillAmount = fill;
            }
        }

        private void StartStaminaRecovery(float from, float duration)
        {
            KillStaminaTween();

            _stamina01 = Mathf.Clamp01(from);
            ApplyStaminaFill();

            if (_stamina01 >= 1f || duration <= 0f)
            {
                _stamina01 = 1f;
                ApplyStaminaFill();
                return;
            }

            _staminaTween = DOTween.To(
                    () => _stamina01,
                    value =>
                    {
                        _stamina01 = value;
                        ApplyStaminaFill();
                    },
                    1f,
                    duration)
                .SetEase(Ease.Linear)
                .OnComplete(() =>
                {
                    _staminaTween = null;
                    _stamina01 = 1f;
                    ApplyStaminaFill();
                });
        }

        private void ApplyStaminaFill()
        {
            if (staminaFill == null)
            {
                return;
            }

            staminaFill.fillAmount = _stamina01;
        }

        private void KillStaminaTween()
        {
            if (_staminaTween != null && _staminaTween.IsActive())
            {
                _staminaTween.Kill(false);
            }

            _staminaTween = null;
        }
    }
}
