using ZeroWalker.Player;

namespace ZeroWalker.Player.States
{
    /// <summary>
    /// 死亡状态：生命值归零后进入，停下角色并播放一次 Die 动画。
    /// 进入后不再响应移动、冲刺、瞄准、射击和技能输入，也不会自行切回其他状态；
    /// 重开一局由重新进入场景完成（Awake 会把血量与状态复位）。
    /// </summary>
    public class PlayerDeadState : PlayerState
    {
        public PlayerDeadState(PlayerController player, StateMachine machine) : base(player, machine) { }

        public override void Enter()
        {
            Player.StopMovement();
            Player.Muzzle.ClearAim();
            Player.Animation.Play(PlayerAnimations.Die, false);
        }

        public override void Tick()
        {
            // 死亡后不读取任何操作输入，也不切换到其他状态。
        }

        public override void FixedTick()
        {
            // 每个物理帧保持静止，避免残留的刚体速度让角色继续滑动。
            Player.StopMovement();
        }
    }
}
