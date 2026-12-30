using System;
using ZeroWalker.Core.Rules;

namespace ZeroWalker.Player
{
    /// <summary>
    /// 玩家战斗状态的业务管理器：血量、防御、冲刺气力恢复与技能冷却进度。
    /// HUD 只读这份数据，不直接持有 PlayerController；
    /// PlayerController 负责执行规则，再把结果和事件同步到这里。
    /// </summary>
    public sealed class PlayerStatusMgr
    {
        public static PlayerStatusMgr Instance { get; } = new PlayerStatusMgr();

        private Health _health;
        private float _dashCooldownDuration;
        private float _dashCooldownRemaining;
        private float _skill1CooldownDuration;
        private float _skill1CooldownRemaining;
        private float _skill2CooldownDuration;
        private float _skill2CooldownRemaining;
        private int _defense;
        private bool _counterDefenseActive;

        private PlayerStatusMgr()
        {
        }

        public int MaxHealth => _health != null ? _health.Max : 0;

        public int Health => _health != null ? _health.Current : 0;

        /// <summary>生命值是否已经小于等于 0（本局尚未重置时视为未死亡）。</summary>
        public bool IsDead => _health != null && _health.IsDead;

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

        /// <summary>1 技能触发时广播，参数是这次冷却的总时长（秒）。</summary>
        public event Action<float> Skill1Started;

        /// <summary>2 技能触发时广播，参数是这次冷却的总时长（秒）。</summary>
        public event Action<float> Skill2Started;

        /// <summary>反击防御状态开启/结束时广播。</summary>
        public event Action<bool> CounterDefenseChanged;

        /// <summary>1 技能冷却剩余时间（秒）。</summary>
        public float Skill1CooldownRemaining => _skill1CooldownRemaining;

        /// <summary>2 技能冷却剩余时间（秒）。</summary>
        public float Skill2CooldownRemaining => _skill2CooldownRemaining;

        /// <summary>1 技能冷却进度：0 = 刚释放，1 = 冷却结束。</summary>
        public float Skill1Recovery01
        {
            get { return Recovery01(_skill1CooldownRemaining, _skill1CooldownDuration); }
        }

        /// <summary>2 技能冷却进度：0 = 刚释放，1 = 冷却结束。</summary>
        public float Skill2Recovery01
        {
            get { return Recovery01(_skill2CooldownRemaining, _skill2CooldownDuration); }
        }

        /// <summary>玩家当前防御力（基础防御 + 反击防御临时加成）。</summary>
        public int Defense => _defense;

        /// <summary>是否处于反击防御状态。</summary>
        public bool CounterDefenseActive => _counterDefenseActive;

        /// <summary>一局开始或重置时把血量回满。</summary>
        public void ResetHealth(int maxHealth)
        {
            _health = new Health(maxHealth);
            HealthChanged?.Invoke(Health, MaxHealth);
        }

        /// <summary>结算一次伤害（先经防御减伤），返回实际扣除量。</summary>
        public int ApplyDamage(int amount)
        {
            if (_health == null)
            {
                return 0;
            }

            var actual = _health.ApplyDamage(DefenseRule.Apply(amount, _defense));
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

        /// <summary>一局开始或重置时恢复技能冷却和基础防御。</summary>
        public void ResetSkills(int baseDefense)
        {
            var wasActive = _counterDefenseActive;
            _defense = baseDefense < 0 ? 0 : baseDefense;
            _counterDefenseActive = false;
            _skill1CooldownDuration = 0f;
            _skill1CooldownRemaining = 0f;
            _skill2CooldownDuration = 0f;
            _skill2CooldownRemaining = 0f;

            if (wasActive)
            {
                CounterDefenseChanged?.Invoke(false);
            }
        }

        /// <summary>1 技能开始时调用：冷却清零，并在冷却时长内恢复。</summary>
        public void NotifySkill1Started(float cooldownDuration)
        {
            _skill1CooldownDuration = cooldownDuration < 0f ? 0f : cooldownDuration;
            _skill1CooldownRemaining = _skill1CooldownDuration;
            Skill1Started?.Invoke(_skill1CooldownDuration);
        }

        /// <summary>2 技能开始时调用：冷却清零，并在冷却时长内恢复。</summary>
        public void NotifySkill2Started(float cooldownDuration)
        {
            _skill2CooldownDuration = cooldownDuration < 0f ? 0f : cooldownDuration;
            _skill2CooldownRemaining = _skill2CooldownDuration;
            Skill2Started?.Invoke(_skill2CooldownDuration);
        }

        /// <summary>每帧同步技能冷却剩余时间，供 HUD 重新显示时恢复正确进度。</summary>
        public void SetSkillRecovery(
            float skill1Remaining,
            float skill1Duration,
            float skill2Remaining,
            float skill2Duration)
        {
            _skill1CooldownDuration = skill1Duration < 0f ? 0f : skill1Duration;
            _skill1CooldownRemaining = skill1Remaining < 0f ? 0f : skill1Remaining;
            _skill2CooldownDuration = skill2Duration < 0f ? 0f : skill2Duration;
            _skill2CooldownRemaining = skill2Remaining < 0f ? 0f : skill2Remaining;
        }

        /// <summary>每帧同步防御状态；状态切换时广播，供护罩表现订阅。</summary>
        public void SetDefenseState(bool counterDefenseActive, int defense)
        {
            _defense = defense < 0 ? 0 : defense;
            if (_counterDefenseActive == counterDefenseActive)
            {
                return;
            }

            _counterDefenseActive = counterDefenseActive;
            CounterDefenseChanged?.Invoke(_counterDefenseActive);
        }

        private static float Recovery01(float remaining, float duration)
        {
            if (duration <= 0f || remaining <= 0f)
            {
                return 1f;
            }

            var progress = 1f - remaining / duration;
            return progress < 0f ? 0f : (progress > 1f ? 1f : progress);
        }
    }
}
