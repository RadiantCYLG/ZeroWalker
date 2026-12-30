using System;
using UnityEngine;
using ZeroWalker.Core.Ai;
using ZeroWalker.Framework.Content;
using ZeroWalker.VFX;

namespace ZeroWalker.Enemies
{
    /// <summary>
    /// 近战型地面敌人：在出生点附近的固定路径巡逻，玩家进入发现半径后加速追击，
    /// 贴近到攻击距离时前摇 → 扑击。AI 决策全在 <see cref="MeleeEnemyBrain"/>（纯 C#）。
    /// 状态只通过 <see cref="StateChanged"/> 广播，动画表现由 <see cref="MeleeEnemyView"/> 订阅。
    /// </summary>
    public sealed class MeleeEnemy : EnemyAgent
    {
        [Tooltip("扑击命中玩家时播放的特效")]
        [SerializeField] private HitEffect hitEffectPrefab;

        /// <summary>大脑状态切换时触发（动画等表现层订阅）。</summary>
        public event Action<MeleeEnemyState> StateChanged;

        private MeleeEnemyBrain _brain;
        private MeleeEnemyState _lastState = MeleeEnemyState.Patrol;

        /// <summary>当前 AI 状态（供视图初始化动画；大脑还没创建时按巡逻处理）。</summary>
        public MeleeEnemyState State => _brain != null ? _brain.State : MeleeEnemyState.Patrol;

        protected override string ReviveAnimationName => ContentLoader.Current.assets.meleeEnemy.animations.revive;

        protected override void OnReviveFinished()
        {
            StateChanged?.Invoke(State);
        }

        protected override void ResetBehavior()
        {
            // 巡逻路径以出生点为中心；玩家死亡脱战也复用这里，保持原出生点而不是以当前位置为新巡逻中心
            _brain = new MeleeEnemyBrain(ContentLoader.Current.enemies.melee, SpawnPosition.x);
            _lastState = _brain.State;
        }

        protected override void OnPlayerDied()
        {
            // 新大脑从 Patrol 开始，立刻广播让表现从攻击/追击切回巡逻动画。
            StateChanged?.Invoke(State);
        }

        private void FixedUpdate()
        {
            if (IsReviving || _brain == null || !TryGetSenses(out var senses))
                return;

            // 减速同时放慢决策节奏（前摇/扑击/硬直计时）与实际位移（含相互推开的分离速度）
            var speedScale = ActionSpeedMultiplier;
            var dt = Time.fixedDeltaTime;
            var intent = _brain.Tick(dt * speedScale, senses);
            AddSeparation(ref intent);
            intent.MoveX *= speedScale;
            intent.MoveY *= speedScale;
            KeepOutsideShield(ref intent, dt);
            ApplyIntent(intent);

            if (_brain.State != _lastState)
            {
                _lastState = _brain.State;
                StateChanged?.Invoke(_lastState);
            }

            if (intent.Attack)
                HitPlayer();
        }

        /// <summary>
        /// 与其他敌人保持间距：进入 separationRadius 的邻居会按重叠程度把本敌人推开。
        /// 推力在 ApplyIntent 前叠加到意图速度上，不影响大脑自己的追/扑判定。
        /// </summary>
        private void AddSeparation(ref EnemyIntent intent)
        {
            var tuning = ContentLoader.Current.enemies.melee;
            var radius = tuning.separationRadius;
            var speed = tuning.separationSpeed;
            if (radius <= 0f || speed <= 0f)
                return;

            var self = (Vector2)transform.position;
            var push = Vector2.zero;
            var others = ActiveAgents;

            for (var i = 0; i < others.Count; i++)
            {
                var other = others[i];
                if (other == null || other == this || !other.isActiveAndEnabled)
                    continue;

                var offset = self - (Vector2)other.transform.position;
                var distance = offset.magnitude;
                if (distance >= radius)
                    continue;

                var direction = distance > 0.0001f ? offset / distance : FallbackDirection(other);
                var weight = 1f - distance / radius;
                push += direction * (weight * speed);
            }

            if (push.sqrMagnitude > speed * speed)
                push = push.normalized * speed;

            intent.MoveX += push.x;
            intent.MoveY += push.y;
        }

        /// <summary>两名敌人完全重合时按实例顺序固定分到左右两侧，避免除零和方向随帧翻转。</summary>
        private Vector2 FallbackDirection(EnemyAgent other)
        {
            var sign = GetInstanceID() < other.GetInstanceID() ? -1f : 1f;
            return new Vector2(sign, 0f);
        }

        /// <summary>扑击命中玩家：先播命中特效，再按 melee.damage 结算原始伤害。</summary>
        private void HitPlayer()
        {
            if (Player == null)
                return;

            if (hitEffectPrefab != null)
            {
                var effect = Instantiate(hitEffectPrefab, Player.transform.position, Quaternion.identity);
                effect.SetTint(ContentLoader.Current.effects.hitEffectTint.ToColor());
            }

            Player.TakeDamage(ContentLoader.Current.enemies.melee.damage);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private void OnDrawGizmos()
        {
            var melee = ContentLoader.Current.enemies.melee;
            var center = transform.position;

            // 感知/攻击范围（与逻辑判定用的距离一致）
            DrawDebugCircle(center, melee.detectRadius, new Color(1f, 0.9f, 0.3f, 0.9f));
            DrawDebugCircle(center, melee.loseRadius, new Color(1f, 0.9f, 0.3f, 0.35f));
            DrawDebugCircle(center, melee.attackRange, new Color(1f, 0.35f, 0.2f, 0.9f));
            DrawDebugCircle(center, melee.hitRadius, new Color(1f, 0.35f, 0.2f, 0.4f));

            // 检测射线：当前在发现半径内为红色，否则灰色
            DrawDebugDetectionRay(
                center,
                melee.detectRadius,
                new Color(1f, 0.2f, 0.2f, 1f),
                new Color(0.7f, 0.7f, 0.7f, 0.7f));
        }
#endif
    }
}
