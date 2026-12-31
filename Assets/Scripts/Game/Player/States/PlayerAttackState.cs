using UnityEngine;

namespace ZeroWalker.Player.States
{
    /// <summary>
    /// 攻击/射击状态（按住连射，射速由动画事件决定）。
    /// 动画流程：Attack_Begin（抬枪）→ Attack_Loop（循环）→ 松开扳机后 Attack_End（收枪）。
    /// 按住扳机时只在 Attack_Loop 的 OnAttack 事件处出弹：每个循环射出一次，间隔等于动画循环时长（约 1.2 秒），
    /// 不会按帧或无间隔开火。松开扳机后收枪；射击期间角色保持原地不动，只允许原地转身。
    /// </summary>
    public class PlayerAttackState : PlayerState
    {
        private float _finishTimer;
        private bool _hasFired;
        private bool _finishing;
        private bool _subscribed;

        public PlayerAttackState(PlayerController player, StateMachine machine) : base(player, machine) { }

        public override void Enter()
        {
            if (!_subscribed)
            {
                Player.Animation.SpineEvent += OnSpineEvent;
                _subscribed = true;
            }

            Player.StopMovement();

            Player.Animation.Play(PlayerAnimations.AttackBegin, false);
            Player.Animation.Queue(PlayerAnimations.AttackLoop, true);

            _finishTimer = 0f;
            _hasFired = false;
            _finishing = false;
        }

        public override void Exit()
        {
            // 离开射击状态：枪口恢复由动画决定
            if (Player.Muzzle != null) Player.Muzzle.ClearAim();

            if (_subscribed)
            {
                Player.Animation.SpineEvent -= OnSpineEvent;
                _subscribed = false;
            }
        }

        public override void Tick()
        {
            var inputs = Player.Inputs;
            var deltaTime = Time.deltaTime;

            // 瞄准时朝向只由准星决定（靠近玩家中心轴先朝右），移动键不再和瞄准抢朝向；
            // 非瞄准时保留「射击过程中也能按 A/D 转身」。收枪期间恢复由移动键控制。
            var aiming = inputs.AimActive && !_finishing;
            if (aiming)
                Player.FaceAim();
            else
                Player.FaceTo(inputs.MoveAxis);

            // 枪口朝向跟随准星：射击中把枪管转到瞄准方向，收枪（Attack_End）时放回动画摆的姿势。
            // 先更新朝向再算偏转，避免朝向切换后枪口按旧朝向算错边。
            if (_finishing)
                Player.Muzzle.ClearAim();
            else
                Player.Muzzle.SetAim(Player.AimDirection);

            if (_finishing)
            {
                // 收枪期间再次按下扳机：重新进入攻击，保证连点手感
                if (inputs.AttackPressed)
                {
                    Machine.ChangeState(Player.AttackState, true);
                    return;
                }

                _finishTimer -= deltaTime;
                if (_finishTimer <= 0f)
                    ExitToLocomotion();
                return;
            }

            // 松开扳机：已经出过弹就收枪；若还没出过弹（极短点击），等第一次 OnAttack 出弹后再收枪
            if (_hasFired && !inputs.AttackHeld)
                StartFinishing();
        }

        public override void FixedTick()
        {
            // 射击时静止：每帧把水平速度清零，避免惯性滑动
            Player.StopMovement();
        }

        /// <summary>
        /// Spine 动画事件：Attack_Loop 每循环一次都会触发 OnAttack，每次触发都射出一发。
        /// 射速因此由动画事件间隔决定，而不是固定时间间隔或每帧开火。
        /// </summary>
        private void OnSpineEvent(string animationName, string eventName)
        {
            if (_finishing) return;
            if (animationName != PlayerAnimations.AttackLoop) return;
            if (eventName != PlayerAnimations.AttackEvent) return;

            _hasFired = true;
            Player.FireSpecial();
        }

        private void StartFinishing()
        {
            _finishing = true;
            Player.Animation.Play(PlayerAnimations.AttackEnd, false);
            _finishTimer = Mathf.Max(Player.Animation.GetDuration(PlayerAnimations.AttackEnd), 0.05f);
        }

        private void ExitToLocomotion()
        {
            var hasMoveInput = Player.HasMoveInput;
            Machine.ChangeState(hasMoveInput ? Player.MoveState : Player.IdleState);
        }
    }
}
