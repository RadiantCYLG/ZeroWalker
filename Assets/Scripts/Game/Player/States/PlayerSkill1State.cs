using UnityEngine;

namespace ZeroWalker.Player.States
{
    /// <summary>
    /// 1 技能状态：进入时向准星方向发射一束贯穿激光，并播放一次 Spine 的 Skill_01 动画，动画期间原地不动。
    /// 技能冷却与 HUD 遮罩由 PlayerController.BeginSkill1 在进入状态时启动。
    /// </summary>
    public class PlayerSkill1State : PlayerState
    {
        private float _elapsed;
        private float _duration;

        public PlayerSkill1State(PlayerController player, StateMachine machine) : base(player, machine) { }

        public override void Enter()
        {
            Player.StopMovement();
            Player.BeginSkill1();
            Player.FireLaser();
            Player.Animation.Play(PlayerAnimations.Skill01, false);
            _duration = Mathf.Max(Player.Animation.GetDuration(PlayerAnimations.Skill01), 0.1f);
            _elapsed = 0f;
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
            // 技能释放期间保持原地
            Player.StopMovement();
        }
    }
}
