using UnityEngine;
using ZeroWalker.Framework.Content;

namespace ZeroWalker.Player.States
{
    /// <summary>
    /// 1 技能状态：进入时向准星方向发射一束贯穿激光，并播放一次 Spine 的 Skill_01 动画，动画期间原地不动。
    /// 动画按 animation.json 的 skill1MaxDuration 限时加速播完（默认 0.5 秒），随后立刻恢复行动。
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

            // 数学保护：配置异常或动画缺失时仍保留 0.1 秒，避免同一帧内反复进出状态。
            var maxDuration = ContentLoader.Current.animation.skill1MaxDuration;
            if (maxDuration < 0.1f) maxDuration = 0.1f;

            var naturalDuration = Mathf.Max(Player.Animation.GetDuration(PlayerAnimations.Skill01), 0.1f);
            var playTimeScale = naturalDuration > maxDuration ? naturalDuration / maxDuration : 1f;
            Player.Animation.Play(PlayerAnimations.Skill01, false, -1f, playTimeScale);
            _duration = Mathf.Min(naturalDuration, maxDuration);
            _elapsed = 0f;
        }

        public override void Tick()
        {
            _elapsed += Time.deltaTime;
            if (_elapsed < _duration) return;

            // 技能结束后扳机仍在按住时直接回到射击，不用玩家松手再按一次；
            // 松开扳机则照常回到移动或待机。
            if (Player.Inputs.AttackHeld)
            {
                Machine.ChangeState(Player.AttackState);
                return;
            }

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
