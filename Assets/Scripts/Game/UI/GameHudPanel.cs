using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;
using ZeroWalker.Combat;
using ZeroWalker.Framework.Content;
using ZeroWalker.Player;

namespace ZeroWalker.UI
{
    /// <summary>
    /// 战斗 HUD：左下角显示血量、冲刺体力与 Q/F 技能冷却遮罩。
    /// 布局与样式直接使用预制体；数据只从 PlayerStatusMgr 读取。
    /// 冲刺触发时体力清零，用 DoTween 在剩余冷却时间内线性回满；
    /// 技能释放时对应遮罩立刻铺满，再在冷却时长内用 DoTween 线性降到 0。
    /// 每次击杀时击杀图标从预制体原大小短暂放大，再用 DoTween 迅速恢复。
    /// </summary>
    public class GameHudPanel : BasePanel
    {
        [SerializeField] private Text healthLabel;
        [SerializeField] private Text healthValue;
        [SerializeField] private Text staminaLabel;
        [SerializeField] private Image[] healthSegmentFills;
        [SerializeField] private Image staminaFill;
        [SerializeField] private Image skill1Mask;
        [SerializeField] private Image skill2Mask;
        [SerializeField] private Image killIcon;
        [SerializeField] private Text killNum;

        private Tween _staminaTween;
        private Tween _skill1Tween;
        private Tween _skill2Tween;
        private Tween _killTween;
        private Tween _killIconPunchTween;
        private Vector3 _killIconBaseScale = Vector3.one;
        private float _stamina01 = 1f;
        private float _skill1Fill;
        private float _skill2Fill;
        private float _killAlpha;
        private float _killHideAt;
        private bool _killShowing;
        private Color _killIconBaseColor;
        private Color _killNumBaseColor;
        private string _killPrefix = string.Empty;

        protected override void Init()
        {
            healthLabel.text = ContentLoader.GetText("hud_health_label");
            staminaLabel.text = ContentLoader.GetText("hud_stamina_label");
            _killPrefix = ContentLoader.GetText("hud_kill_prefix");

            if (killIcon != null)
            {
                _killIconBaseColor = killIcon.color;
                _killIconBaseColor.a = 1f;
                _killIconBaseScale = killIcon.rectTransform.localScale;
            }

            if (killNum != null)
            {
                _killNumBaseColor = killNum.color;
                _killNumBaseColor.a = 1f;
            }

            PlayerStatusMgr.Instance.HealthChanged += HandleHealthChanged;
            PlayerStatusMgr.Instance.DashStarted += HandleDashStarted;
            PlayerStatusMgr.Instance.Skill1Started += HandleSkill1Started;
            PlayerStatusMgr.Instance.Skill2Started += HandleSkill2Started;
            KillCounterMgr.Instance.KillCountChanged += HandleKillCountChanged;
            ResetKillFeedback();
        }

        public override void ShowMe()
        {
            base.ShowMe();

            var status = PlayerStatusMgr.Instance;
            SetHealth(status.Health, status.MaxHealth);
            StartStaminaRecovery(status.DashRecovery01, status.DashCooldownRemaining);
            StartSkill1Cooldown(1f - status.Skill1Recovery01, status.Skill1CooldownRemaining);
            StartSkill2Cooldown(1f - status.Skill2Recovery01, status.Skill2CooldownRemaining);
            ResetKillFeedback();
        }

        private void Update()
        {
            if (!_killShowing || Time.unscaledTime < _killHideAt)
            {
                return;
            }

            _killShowing = false;
            StartKillVisibility(0f);
        }

        protected override void OnDestroy()
        {
            PlayerStatusMgr.Instance.HealthChanged -= HandleHealthChanged;
            PlayerStatusMgr.Instance.DashStarted -= HandleDashStarted;
            PlayerStatusMgr.Instance.Skill1Started -= HandleSkill1Started;
            PlayerStatusMgr.Instance.Skill2Started -= HandleSkill2Started;
            KillCounterMgr.Instance.KillCountChanged -= HandleKillCountChanged;
            KillStaminaTween();
            KillSkill1Tween();
            KillSkill2Tween();
            KillKillTween();
            KillKillIconPunchTween();
            base.OnDestroy();
        }

        private void HandleHealthChanged(int current, int max)
        {
            SetHealth(current, max);
        }

        private void HandleKillCountChanged(int count)
        {
            SetKillText(count);

            if (count <= 0)
            {
                _killShowing = false;
                KillKillIconPunchTween();
                ApplyKillIconBaseScale();
                StartKillVisibility(0f);
                return;
            }

            _killHideAt = Time.unscaledTime + ContentLoader.Current.ui.hudKillHoldDuration;
            PlayKillIconPunch();
            if (_killShowing)
            {
                return;
            }

            _killShowing = true;
            StartKillVisibility(1f);
        }

        private void HandleDashStarted(float cooldownDuration)
        {
            StartStaminaRecovery(0f, cooldownDuration);
        }

        private void HandleSkill1Started(float cooldownDuration)
        {
            StartSkill1Cooldown(1f, cooldownDuration);
        }

        private void HandleSkill2Started(float cooldownDuration)
        {
            StartSkill2Cooldown(1f, cooldownDuration);
        }

        private void StartSkill1Cooldown(float from, float duration)
        {
            KillSkill1Tween();
            _skill1Fill = Mathf.Clamp01(from);
            ApplySkill1Fill();

            if (_skill1Fill <= 0f || duration <= 0f)
            {
                _skill1Fill = 0f;
                ApplySkill1Fill();
                return;
            }

            _skill1Tween = DOTween.To(
                    () => _skill1Fill,
                    value =>
                    {
                        _skill1Fill = value;
                        ApplySkill1Fill();
                    },
                    0f,
                    duration)
                .SetEase(Ease.Linear)
                .OnComplete(() =>
                {
                    _skill1Tween = null;
                    _skill1Fill = 0f;
                    ApplySkill1Fill();
                });
        }

        private void StartSkill2Cooldown(float from, float duration)
        {
            KillSkill2Tween();
            _skill2Fill = Mathf.Clamp01(from);
            ApplySkill2Fill();

            if (_skill2Fill <= 0f || duration <= 0f)
            {
                _skill2Fill = 0f;
                ApplySkill2Fill();
                return;
            }

            _skill2Tween = DOTween.To(
                    () => _skill2Fill,
                    value =>
                    {
                        _skill2Fill = value;
                        ApplySkill2Fill();
                    },
                    0f,
                    duration)
                .SetEase(Ease.Linear)
                .OnComplete(() =>
                {
                    _skill2Tween = null;
                    _skill2Fill = 0f;
                    ApplySkill2Fill();
                });
        }

        private void ResetKillFeedback()
        {
            SetKillText(KillCounterMgr.Instance.KillCount);
            _killShowing = false;
            KillKillTween();
            KillKillIconPunchTween();
            ApplyKillIconBaseScale();
            _killAlpha = 0f;
            ApplyKillAlpha();
        }

        private void SetKillText(int count)
        {
            if (killNum != null)
            {
                killNum.text = _killPrefix + count;
            }
        }

        private void StartKillVisibility(float target)
        {
            KillKillTween();
            target = Mathf.Clamp01(target);
            var duration = ContentLoader.Current.ui.panelFadeDuration;

            if (duration <= 0f || Mathf.Approximately(_killAlpha, target))
            {
                _killAlpha = target;
                ApplyKillAlpha();
                return;
            }

            _killTween = DOTween.To(
                    () => _killAlpha,
                    value =>
                    {
                        _killAlpha = value;
                        ApplyKillAlpha();
                    },
                    target,
                    duration)
                .SetEase(Ease.Linear)
                .SetUpdate(true)
                .OnComplete(() =>
                {
                    _killTween = null;
                    _killAlpha = target;
                    ApplyKillAlpha();
                });
        }

        private void ApplyKillAlpha()
        {
            if (killIcon != null)
            {
                var color = _killIconBaseColor;
                color.a *= _killAlpha;
                killIcon.color = color;
            }

            if (killNum != null)
            {
                var color = _killNumBaseColor;
                color.a *= _killAlpha;
                killNum.color = color;
            }
        }

        private void KillKillTween()
        {
            if (_killTween != null && _killTween.IsActive())
            {
                _killTween.Kill(false);
            }

            _killTween = null;
        }

        /// <summary>
        /// 每次击杀时把 Kill_Icon 从预制体原大小放大到峰值，再迅速恢复原大小。
        /// 用 Sequence 保证“放大 → 恢复”是一段连续动画；重复击杀先杀掉上一段，
        /// 从当前缓存的原始缩放重新开始，避免缩放值越叠越大。
        /// </summary>
        private void PlayKillIconPunch()
        {
            if (killIcon == null)
            {
                return;
            }

            var tuning = ContentLoader.Current.ui;
            KillKillIconPunchTween();

            var rect = killIcon.rectTransform;
            rect.localScale = _killIconBaseScale;
            var peak = _killIconBaseScale * tuning.hudKillIconPunchScale;

            var sequence = DOTween.Sequence();
            sequence.Append(rect.DOScale(peak, tuning.hudKillIconPunchUpDuration).SetEase(Ease.OutQuad));
            sequence.Append(rect.DOScale(_killIconBaseScale, tuning.hudKillIconPunchDownDuration).SetEase(Ease.OutQuad));
            sequence.SetUpdate(true)
                .OnComplete(() =>
                {
                    _killIconPunchTween = null;
                    rect.localScale = _killIconBaseScale;
                });
            _killIconPunchTween = sequence;
        }

        private void ApplyKillIconBaseScale()
        {
            if (killIcon != null)
            {
                killIcon.rectTransform.localScale = _killIconBaseScale;
            }
        }

        private void KillKillIconPunchTween()
        {
            if (_killIconPunchTween != null && _killIconPunchTween.IsActive())
            {
                _killIconPunchTween.Kill(false);
            }

            _killIconPunchTween = null;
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

        private void ApplySkill1Fill()
        {
            if (skill1Mask != null)
            {
                skill1Mask.fillAmount = _skill1Fill;
            }
        }

        private void ApplySkill2Fill()
        {
            if (skill2Mask != null)
            {
                skill2Mask.fillAmount = _skill2Fill;
            }
        }

        private void KillSkill1Tween()
        {
            if (_skill1Tween != null && _skill1Tween.IsActive())
            {
                _skill1Tween.Kill(false);
            }

            _skill1Tween = null;
        }

        private void KillSkill2Tween()
        {
            if (_skill2Tween != null && _skill2Tween.IsActive())
            {
                _skill2Tween.Kill(false);
            }

            _skill2Tween = null;
        }
    }
}
