using System;
using UnityEngine;
using ZeroWalker.Core.Ai;
using ZeroWalker.Core.Rules;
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
        private Vector2 _bodyHalfExtents;
        private Vector2 _bodyCenterOffset;

        /// <summary>当前 AI 状态（供视图初始化动画；大脑还没创建时按巡逻处理）。</summary>
        public MeleeEnemyState State => _brain != null ? _brain.State : MeleeEnemyState.Patrol;

        protected override string ReviveAnimationName => ContentLoader.Current.assets.meleeEnemy.animations.revive;

        protected override void Awake()
        {
            base.Awake();

            // 护罩阻挡用身体碰撞盒近似近战敌人的占位，避免敌人视觉/身体压进护罩里
            var bodyCollider = GetComponent<Collider2D>();
            if (bodyCollider != null)
            {
                var bounds = bodyCollider.bounds;
                _bodyHalfExtents = bounds.extents;
                _bodyCenterOffset = (Vector2)(bounds.center - transform.position);
            }
            else
            {
                _bodyHalfExtents = Vector2.zero;
                _bodyCenterOffset = Vector2.zero;
            }
        }

        protected override void OnReviveFinished()
        {
            StateChanged?.Invoke(State);
        }

        protected override void ResetBehavior()
        {
            // 巡逻路径以出生点为中心，所以把出生时的 x 当原点交给大脑
            _brain = new MeleeEnemyBrain(ContentLoader.Current.enemies.melee, transform.position.x);
            _lastState = _brain.State;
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
        /// 2 技能护罩期间，把本敌人的碰撞盒限制在护罩圆外：
        /// 已经进入圆内的（护罩刚开启、玩家走进、从池里复用）当帧直接推出；
        /// 本帧速度会让盒子压进圆内的，则沿护罩边缘滑动，不改变大脑的追击/扑击判定。
        /// </summary>
        private void KeepOutsideShield(ref EnemyIntent intent, float dt)
        {
            if (Player == null || !Player.IsCounterDefenseActive || dt <= 0f)
                return;

            var playerTuning = Player.Tuning;
            var radius = playerTuning.skill2ShieldRadius;
            if (radius <= 0f)
                return;

            var shieldCenter = (Vector2)Player.transform.position + new Vector2(0f, playerTuning.skill2ShieldCenterY);
            var velocity = new Vector2(intent.MoveX, intent.MoveY);
            var position = Body.position;

            ShieldBlockRule.ResolveBoxOutsideCircle(
                shieldCenter.x, shieldCenter.y, radius,
                position.x + _bodyCenterOffset.x, position.y + _bodyCenterOffset.y,
                _bodyHalfExtents.x, _bodyHalfExtents.y,
                out var pushX, out var pushY);
            if (pushX != 0f || pushY != 0f)
            {
                position += new Vector2(pushX, pushY);
                Body.position = position;
            }

            var stepCenter = position + _bodyCenterOffset + velocity * dt;
            ShieldBlockRule.ResolveBoxOutsideCircle(
                shieldCenter.x, shieldCenter.y, radius,
                stepCenter.x, stepCenter.y,
                _bodyHalfExtents.x, _bodyHalfExtents.y,
                out pushX, out pushY);
            if (pushX != 0f || pushY != 0f)
            {
                velocity = (velocity * dt + new Vector2(pushX, pushY)) / dt;
            }

            intent.MoveX = velocity.x;
            intent.MoveY = velocity.y;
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

        /// <summary>玩家还没有血量，命中只播特效。</summary>
        private void HitPlayer()
        {
            if (hitEffectPrefab == null || Player == null)
                return;

            var effect = Instantiate(hitEffectPrefab, Player.transform.position, Quaternion.identity);
            effect.SetTint(ContentLoader.Current.effects.hitEffectTint.ToColor());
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
