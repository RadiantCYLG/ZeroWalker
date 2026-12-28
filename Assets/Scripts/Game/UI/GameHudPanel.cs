using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;
using ZeroWalker.Framework.Content;
using ZeroWalker.Player;

namespace ZeroWalker.UI
{
    /// <summary>
    /// 战斗 HUD：左下角显示血量与冲刺体力。
    /// 布局与样式直接使用预制体；数据只从 PlayerStatusMgr 读取。
    /// 冲刺触发时体力清零，用 DoTween 在剩余冷却时间内线性回满。
    /// </summary>
    public class GameHudPanel : BasePanel
    {
        [SerializeField] private Text healthLabel;
        [SerializeField] private Text healthValue;
        [SerializeField] private Text staminaLabel;
        [SerializeField] private Image[] healthSegmentFills;
        [SerializeField] private Image staminaFill;

        private Tween _staminaTween;
        private float _stamina01 = 1f;

        protected override void Init()
        {
            healthLabel.text = ContentLoader.GetText("hud_health_label");
            staminaLabel.text = ContentLoader.GetText("hud_stamina_label");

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
