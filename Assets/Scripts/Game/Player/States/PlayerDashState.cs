using UnityEngine;
using ZeroWalker.Framework.Content;

namespace ZeroWalker.Player.States
{
    /// <summary>
    /// 冲刺状态：朝当前朝向前进固定距离（只走水平方向，纵深位置不变）。
    /// 没有专用的冲刺动画，使用 Move 动画表现快速前冲（播放速度同样取 animation.json 的 moveTimeScale）。
    /// 冲刺期间锁定方向与输入，由 PlayerController 负责冷却计时。
    /// </summary>
    public class PlayerDashState : PlayerState
    {
        private float _elapsed;

        public PlayerDashState(PlayerController player, StateMachine machine) : base(player, machine) { }

        public override void Enter()
        {
            Player.Animation.Play(PlayerAnimations.Move, true, -1f, ContentLoader.Current.animation.moveTimeScale);
            Player.BeginDash();
            _elapsed = 0f;
        }

        public override void Tick()
        {
            _elapsed += Time.deltaTime;
            if (_elapsed < Player.DashDuration) return;

            var hasMoveInput = Player.HasMoveInput;
            Machine.ChangeState(hasMoveInput ? Player.MoveState : Player.IdleState);
        }

        public override void FixedTick()
        {
            // 每物理帧保持冲刺速度，避免被上一状态的速度/阻力影响
            Player.ApplyDashVelocity();
        }

        public override void Exit()
        {
            Player.StopMovement();
        }
    }
}
