using System;
using System.Collections.Generic;
using Spine.Unity;
using UnityEngine;
using ZeroWalker.Combat;
using ZeroWalker.Core.Ai;
using ZeroWalker.Core.Rules;
using ZeroWalker.Player;

namespace ZeroWalker.Enemies
{
    /// <summary>
    /// 敌人基类：负责「把大脑的意图接到刚体和朝向上」。
    /// 具体是巡逻还是定点射击交给子类里的状态机（都在 ZeroWalker.Core.Ai，纯 C#）。
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(EnemyHealth))]
    public abstract class EnemyAgent : MonoBehaviour, ISlowable
    {
        [Tooltip("用于左右翻面的视觉节点；留空则翻自身")]
        [SerializeField] private Transform visual;

        private static readonly List<EnemyAgent> Active = new List<EnemyAgent>();

        private Rigidbody2D _body;
        private EnemyHealth _health;
        private PlayerController _player;
        private Vector2 _bodyHalfExtents;
        private Vector2 _bodyCenterOffset;
        private Vector3 _initialVisualScale;
        private bool _playerDeathHandled;
        private float _reviveDuration;
        private float _reviveRemaining;
        private float _slowRemaining;
        private float _slowMultiplier = 1f;

        protected Rigidbody2D Body => _body;
        protected EnemyHealth Health => _health;
        protected PlayerController Player => _player;
        /// <summary>本实例最近一次刷新时的出生位置；玩家死亡脱战后近战据此回到原巡逻区域。</summary>
        protected Vector2 SpawnPosition { get; private set; }

        /// <summary>场景里所有敌人（含已死与对象池里未激活的实例；遍历时按 isActiveAndEnabled 过滤）。</summary>
        protected static IReadOnlyList<EnemyAgent> ActiveAgents => Active;

        /// <summary>刚刷新出来或从对象池复用时还在播复活动画，期间不跑 AI、不移动。</summary>
        public bool IsReviving { get; private set; }

        /// <summary>是否处于减速状态（受到激光等命中后）。</summary>
        public bool IsSlowed => _slowRemaining > 0f;

        /// <summary>
        /// 当前行动速度倍率（1 = 正常，越小越慢）。
        /// 同时作用于移动速度与 AI 攻击节奏（前摇、瞄准、开火冷却等），动画表现由视图读取它做同步。
        /// </summary>
        public float ActionSpeedMultiplier => _slowRemaining > 0f ? _slowMultiplier : 1f;

        /// <summary>减速开始/刷新/到期时触发；视图订阅后同步调整当前动画播放速度。</summary>
        public event Action SlowChanged;

        /// <summary>子类从内容表取出自己的复活动画名。</summary>
        protected abstract string ReviveAnimationName { get; }

        /// <summary>对象池复用完成、所有逻辑状态已重置后触发；视图据此清掉旧表现并重播 Revive。</summary>
        public event Action Reused;

        /// <summary>死亡动作与延迟播放完毕，对象池可把该敌人回收时触发。</summary>
        public event Action<EnemyAgent> DeathFinished;

        /// <summary>子类重建自己的大脑并清空上一轮运行期状态；首次 Start 与对象池复用时都会调用。</summary>
        protected abstract void ResetBehavior();

        protected virtual void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            _health = GetComponent<EnemyHealth>();

            // 护罩挤出/阻挡用身体碰撞盒近似敌人的占位，避免视觉/身体压进护罩里。
            // 近战与远程预制体的碰撞体都挂在根节点上，量一次即可。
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

            // 先按复活动画处理，Start 里拿到动画时长后再开始倒计时
            IsReviving = true;

            // 平面走位：敌人也不吃重力，位置只由速度决定
            _body.gravityScale = 0f;
            _body.freezeRotation = true;
            _body.interpolation = RigidbodyInterpolation2D.Interpolate;

            if (visual == null)
                visual = transform;

            _initialVisualScale = visual.localScale;
            Active.Add(this);
        }

        private void OnDestroy()
        {
            Active.Remove(this);
        }

        protected virtual void Start()
        {
            _player = FindObjectOfType<PlayerController>();
            SpawnPosition = transform.position;
            _playerDeathHandled = _player != null && _player.IsDead;
            _reviveDuration = ResolveReviveDuration();
            _reviveRemaining = _reviveDuration;
            IsReviving = _reviveRemaining > 0f;
            ResetBehavior();
        }

        /// <summary>
        /// 把对象池里取出的旧实例恢复到新刷出时的逻辑状态：补满血、恢复碰撞、重置刚体与朝向、
        /// 重建大脑并重新开始复活等待。调用前物体须已激活且坐标已放到新落点。
        /// </summary>
        public void ResetForReuse()
        {
            _health.ResetForPool();

            _body.velocity = Vector2.zero;
            _body.angularVelocity = 0f;
            SpawnPosition = transform.position;
            _playerDeathHandled = _player != null && _player.IsDead;
            if (visual != null)
                visual.localScale = _initialVisualScale;

            _slowRemaining = 0f;
            _slowMultiplier = 1f;

            _reviveRemaining = _reviveDuration;
            IsReviving = _reviveRemaining > 0f;
            ResetBehavior();

            // 死亡时 HandleDied 关掉了本组件，重新启用后 OnEnable 会重新订阅血量事件
            enabled = true;
            Reused?.Invoke();
        }

        /// <summary>由视图在死亡动画与延迟结束后调用，通知对象池回收。</summary>
        public void NotifyDeathFinished()
        {
            DeathFinished?.Invoke(this);
        }

        /// <summary>激光等减速效果：按倍率放慢行动，持续时间内重复命中会取更慢倍率并刷新时长。</summary>
        public void ApplySlow(float speedMultiplier, float duration)
        {
            if (duration <= 0f || speedMultiplier >= 1f)
                return;

            var multiplier = Mathf.Clamp(speedMultiplier, 0.01f, 1f);
            if (_slowRemaining > 0f)
            {
                _slowMultiplier = Mathf.Min(_slowMultiplier, multiplier);
                _slowRemaining = Mathf.Max(_slowRemaining, duration);
            }
            else
            {
                _slowMultiplier = multiplier;
                _slowRemaining = duration;
            }

            SlowChanged?.Invoke();
        }

        private void Update()
        {
            TickSlow();

            if (!IsReviving)
                return;

            _reviveRemaining -= Time.deltaTime;
            if (_reviveRemaining > 0f)
                return;

            IsReviving = false;
            OnReviveFinished();
        }

        /// <summary>复活等待结束，子类广播一次状态事件让视图从 Revive 切到正常动画。</summary>
        protected virtual void OnReviveFinished()
        {
        }

        /// <summary>从骨架里找复活动画并返回时长；找不到时报错并返回 0（直接进入正常状态）。</summary>
        private float ResolveReviveDuration()
        {
            var animationName = ReviveAnimationName;
            var skeletonAnimation = GetComponentInChildren<SkeletonAnimation>();
            var data = skeletonAnimation != null && skeletonAnimation.Skeleton != null
                ? skeletonAnimation.Skeleton.Data
                : null;
            var animation = data != null && !string.IsNullOrEmpty(animationName)
                ? data.FindAnimation(animationName)
                : null;

            if (animation == null)
            {
                Debug.LogError("[Enemy] 找不到复活动画 \"" + animationName + "\"，敌人将直接进入正常状态。", this);
                return 0f;
            }

            return animation.Duration;
        }

        private void OnEnable()
        {
            if (_health != null)
                _health.Died += HandleDied;
        }

        private void OnDisable()
        {
            if (_health != null)
                _health.Died -= HandleDied;
        }

        private void TickSlow()
        {
            if (_slowRemaining <= 0f)
                return;

            _slowRemaining -= Time.deltaTime;
            if (_slowRemaining > 0f)
                return;

            _slowRemaining = 0f;
            _slowMultiplier = 1f;
            SlowChanged?.Invoke();
        }

        private void HandleDied()
        {
            _body.velocity = Vector2.zero;
            _slowRemaining = 0f;
            _slowMultiplier = 1f;
            // 死亡也意味着减速结束，通知减速相关视图（如闪电特效）收起表现。
            SlowChanged?.Invoke();
            enabled = false;
        }

        /// <summary>采集本帧感知。玩家不在场景里时返回 false。</summary>
        protected bool TryGetSenses(out EnemySenses senses)
        {
            senses = default;

            if (_player == null)
                return false;

            var playerDead = _player.IsDead;
            if (playerDead && !_playerDeathHandled)
            {
                // 玩家刚进入死亡状态：解除目标锁定，清空前摇/连发/扑击计时并回到初始 AI 状态。
                // 之后仍按常规 Tick 行动，但 HasPlayer 为 false，近战继续巡逻、远程停在待机，
                // 不会再次发现或攻击已死亡的玩家。
                _playerDeathHandled = true;
                _body.velocity = Vector2.zero;
                ResetBehavior();
                OnPlayerDied();
            }
            else if (!playerDead)
            {
                // 同一场景未来若支持玩家复活，允许敌人重新正常感知与索敌。
                _playerDeathHandled = false;
            }

            var self = (Vector2)transform.position;
            var other = (Vector2)_player.transform.position;

            senses = new EnemySenses
            {
                HasPlayer = !playerDead,
                SelfX = self.x,
                SelfY = self.y,
                PlayerX = other.x,
                PlayerY = other.y,
                PlayerDistance = Vector2.Distance(self, other)
            };
            return true;
        }

        /// <summary>玩家进入死亡状态、脱战重置刚完成后调用；子类广播一次状态让视图立即回到初始动画。</summary>
        protected virtual void OnPlayerDied()
        {
        }

        /// <summary>把大脑给出的意图落实成速度与朝向。</summary>
        protected void ApplyIntent(in EnemyIntent intent)
        {
            _body.velocity = new Vector2(intent.MoveX, intent.MoveY);

            if (intent.Facing == 0 || visual == null)
                return;

            var scale = visual.localScale;
            visual.localScale = new Vector3(Mathf.Abs(scale.x) * intent.Facing, scale.y, scale.z);
        }

        /// <summary>
        /// 2 技能护罩期间，把本敌人的身体碰撞盒限制在护罩圆外。
        /// 已经和圆相交的（护罩刚开启、玩家走进、对象池复用）不瞬移：本帧放弃 AI 速度，
        /// 按 skill2ShieldPushSpeed 逐物理帧向圆外挤出，直到完全离开护罩；
        /// 本来在圆外、但本帧移动会压进圆内的，则沿护罩边缘滑动。
        /// 近战与远程敌人都在 ApplyIntent 前调用，护罩期间对两种敌人都生效。
        /// </summary>
        protected void KeepOutsideShield(ref EnemyIntent intent, float dt)
        {
            if (_player == null || !_player.IsCounterDefenseActive || dt <= 0f)
                return;

            var playerTuning = _player.Tuning;
            var radius = playerTuning.skill2ShieldRadius;
            if (radius <= 0f)
                return;

            var shieldCenter = (Vector2)_player.transform.position + new Vector2(0f, playerTuning.skill2ShieldCenterY);
            var position = _body.position;

            ShieldBlockRule.ResolveBoxOutsideCircle(
                shieldCenter.x, shieldCenter.y, radius,
                position.x + _bodyCenterOffset.x, position.y + _bodyCenterOffset.y,
                _bodyHalfExtents.x, _bodyHalfExtents.y,
                out var pushX, out var pushY);
            if (pushX != 0f || pushY != 0f)
            {
                // 仍在圆内：本帧只沿推出方向走最多 pushSpeed * dt 的距离；
                // 剩余距离不足一步时按剩余距离减速，刚好停在圆外，避免冲过头。
                var pushDistance = Mathf.Sqrt(pushX * pushX + pushY * pushY);
                var step = Mathf.Min(pushDistance, playerTuning.skill2ShieldPushSpeed * dt);
                intent.MoveX = pushX / pushDistance * (step / dt);
                intent.MoveY = pushY / pushDistance * (step / dt);
                return;
            }

            var velocity = new Vector2(intent.MoveX, intent.MoveY);
            if (velocity.x == 0f && velocity.y == 0f)
                return;

            // 已经在外侧：预测本帧位移，若会压进圆内则抵消法向分量、保留切线方向，沿边滑动。
            var stepCenter = position + _bodyCenterOffset + velocity * dt;
            ShieldBlockRule.ResolveBoxOutsideCircle(
                shieldCenter.x, shieldCenter.y, radius,
                stepCenter.x, stepCenter.y,
                _bodyHalfExtents.x, _bodyHalfExtents.y,
                out pushX, out pushY);
            if (pushX != 0f || pushY != 0f)
            {
                velocity = (velocity * dt + new Vector2(pushX, pushY)) / dt;
                intent.MoveX = velocity.x;
                intent.MoveY = velocity.y;
            }
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>场景视图调试：在 XY 平面画一个范围圆（与 2D 走位同一平面）。</summary>
        protected static void DrawDebugCircle(Vector3 center, float radius, Color color)
        {
            const int segments = 48;
            Gizmos.color = color;
            var previous = center + new Vector3(radius, 0f, 0f);
            for (var i = 1; i <= segments; i++)
            {
                var angle = i * Mathf.PI * 2f / segments;
                var point = center + new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f);
                Gizmos.DrawLine(previous, point);
                previous = point;
            }
        }

        /// <summary>场景视图调试：画「敌人→玩家」的检测射线，颜色区分是否在发现半径内。</summary>
        protected static void DrawDebugDetectionRay(Vector3 origin, float detectRadius, Color inRangeColor, Color outOfRangeColor)
        {
            var player = UnityEngine.Object.FindObjectOfType<PlayerController>();
            if (player == null)
                return;

            var target = player.transform.position;
            var inRange = Vector2.Distance(origin, target) <= detectRadius;
            Gizmos.color = inRange ? inRangeColor : outOfRangeColor;
            Gizmos.DrawLine(origin, target);
        }
#endif
    }
}
