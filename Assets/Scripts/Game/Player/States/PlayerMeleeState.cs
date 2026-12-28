using UnityEngine;

namespace ZeroWalker.Player.States
{
    /// <summary>
    /// 2 技能（反击防御）的攻击状态。
    /// 播放 Spine 的 Skill_02 动画（单次），动画结束后回到 Idle / Move。
    /// 按 F 进入时由 PlayerController 启动 12 秒技能冷却与 6 秒反击防御状态；
    /// 近战期间角色原地不动、朝向锁定，不响应移动、冲刺和射击输入。
    ///
    /// 伤害不在按下那一刻结算，而是在 Skill_02 的 OnAttack 动画事件触发时
    /// 在身前判定一次盒子，让掉血与挥砍动作对齐；一次挥击只判定一次。
    /// </summary>
    public class PlayerMeleeState : PlayerState
    {
        private float _elapsed;
        private float _duration;
        private bool _struck;
        private bool _subscribed;

        public PlayerMeleeState(PlayerController player, StateMachine machine) : base(player, machine) { }

        public override void Enter()
        {
            if (!_subscribed)
            {
                Player.Animation.SpineEvent += OnSpineEvent;
                _subscribed = true;
            }

            Player.StopMovement();
            Player.BeginSkill2();
            Player.Animation.Play(PlayerAnimations.Skill02, false);
            _duration = Mathf.Max(Player.Animation.GetDuration(PlayerAnimations.Skill02), 0.1f);
            _elapsed = 0f;
            _struck = false;
        }

        public override void Exit()
        {
            if (!_subscribed) return;

            Player.Animation.SpineEvent -= OnSpineEvent;
            _subscribed = false;
        }

        public override void Tick()
        {
            _elapsed += Time.deltaTime;
            if (_elapsed < _duration) return;

            var hasMoveInput = Player.HasMoveInput;
            Machine.ChangeState(hasMoveInput ? Player.MoveState : Player.IdleState);
        }

        public override void FixedTick()
        {
            // 近战攻击期间保持原地
            Player.StopMovement();
        }

        /// <summary>
        /// Spine 动画事件：Skill_02 的 OnAttack 事件触发时在身前判定一次近战盒子。
        /// 判定时刻由动画事件决定；动画名与事件名登记在 assets.json。
        /// </summary>
        private void OnSpineEvent(string animationName, string eventName)
        {
            if (_struck) return;
            if (animationName != PlayerAnimations.Skill02) return;
            if (eventName != PlayerAnimations.AttackEvent) return;

            _struck = true;
            Player.MeleeStrike();
        }
    }
}
