using System;
using ZeroWalker.Core.Rules;

namespace ZeroWalker.Player
{
    /// <summary>
    /// 玩家战斗状态的业务管理器：血量与冲刺气力恢复。
    /// HUD 只读这份数据，不直接持有 PlayerController；
    /// PlayerController 负责执行规则，再把结果和事件同步到这里。
    /// </summary>
    public sealed class PlayerStatusMgr
    {
        public static PlayerStatusMgr Instance { get; } = new PlayerStatusMgr();

        private Health _health;
        private float _dashCooldownDuration;
        private float _dashCooldownRemaining;

        private PlayerStatusMgr()
        {
        }

        public int MaxHealth => _health != null ? _health.Max : 0;

        public int Health => _health != null ? _health.Current : 0;

        /// <summary>冲刺冷却剩余时间（秒），供面板重新显示时对齐。</summary>
        public float DashCooldownRemaining => _dashCooldownRemaining;

        /// <summary>冲刺气力恢复进度：0 = 刚触发冲刺，1 = 冷却结束、气力回满。</summary>
        public float DashRecovery01
        {
            get
            {
                if (_dashCooldownDuration <= 0f || _dashCooldownRemaining <= 0f)
                {
                    return 1f;
                }

                var progress = 1f - _dashCooldownRemaining / _dashCooldownDuration;
                return progress < 0f ? 0f : (progress > 1f ? 1f : progress);
            }
        }

        /// <summary>当前血量 / 上限变化时广播。</summary>
        public event Action<int, int> HealthChanged;

        /// <summary>冲刺触发时广播，参数是这次冷却的总时长（秒）。</summary>
        public event Action<float> DashStarted;

        /// <summary>一局开始或重置时把血量回满。</summary>
        public void ResetHealth(int maxHealth)
        {
            _health = new Health(maxHealth);
            HealthChanged?.Invoke(Health, MaxHealth);
        }

        /// <summary>结算一次伤害，返回实际扣除量。</summary>
        public int ApplyDamage(int amount)
        {
            if (_health == null)
            {
                return 0;
            }

            var actual = _health.ApplyDamage(amount);
            if (actual > 0)
            {
                HealthChanged?.Invoke(Health, MaxHealth);
            }

            return actual;
        }

        /// <summary>冲刺开始时调用：气力清零，并在冷却时长内恢复。</summary>
        public void NotifyDashStarted(float cooldownDuration)
        {
            _dashCooldownDuration = cooldownDuration < 0f ? 0f : cooldownDuration;
            _dashCooldownRemaining = _dashCooldownDuration;
            DashStarted?.Invoke(_dashCooldownDuration);
        }

        /// <summary>每帧同步冷却剩余时间，供 HUD 重新显示时恢复正确进度。</summary>
        public void SetDashRecovery(float remaining, float duration)
        {
            _dashCooldownDuration = duration < 0f ? 0f : duration;
            _dashCooldownRemaining = remaining < 0f ? 0f : remaining;
        }
    }
}
