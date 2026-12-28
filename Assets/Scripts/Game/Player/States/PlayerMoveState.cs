using UnityEngine;
using ZeroWalker.Framework.Content;

namespace ZeroWalker.Player.States
{
    /// <summary>
    /// 移动：按住 A / D / W / S 时播放 Move 动画并八向移动。
    /// Move 动画的播放速度由 animation.json 的 moveTimeScale 控制（只改动画，不改位移速度）。
    /// </summary>
    public class PlayerMoveState : PlayerState
    {
        public PlayerMoveState(PlayerController player, StateMachine machine) : base(player, machine) { }

        public override void Enter()
        {
            Player.Animation.Play(PlayerAnimations.Move, true, -1f, ContentLoader.Current.animation.moveTimeScale);
        }

        public override void Tick()
        {
            var inputs = Player.Inputs;

            if (inputs.DashPressed && Player.CanDash)
            {
                Machine.ChangeState(Player.DashState);
                return;
            }

            if (inputs.Skill1Pressed && Player.CanUseSkill1)
            {
                Machine.ChangeState(Player.Skill1State);
                return;
            }

            if (inputs.Skill2Pressed && Player.CanUseSkill2)
            {
                Machine.ChangeState(Player.MeleeState);
                return;
            }

            if (inputs.AttackPressed)
            {
                Machine.ChangeState(Player.AttackState);
                return;
            }

            if (!Player.HasMoveInput)
            {
                Machine.ChangeState(Player.IdleState);
                return;
            }

            Player.FaceTo(inputs.MoveAxis);
        }

        public override void FixedTick()
        {
            Player.Move(Player.Inputs.Axis2D, 1f);
        }
    }
}
