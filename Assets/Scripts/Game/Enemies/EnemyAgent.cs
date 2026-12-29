using System;
using System.Collections.Generic;
using Spine.Unity;
using UnityEngine;
using ZeroWalker.Combat;
using ZeroWalker.Core.Ai;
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
        private Vector3 _initialVisualScale;
        private float _reviveDuration;
        private float _reviveRemaining;
        private float _slowRemaining;
        private float _slowMultiplier = 1f;

        protected Rigidbody2D Body => _body;
        protected EnemyHealth Health => _health;
        protected PlayerController Player => _player;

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
            enabled = false;
        }

        /// <summary>采集本帧感知。玩家不在场景里时返回 false。</summary>
        protected bool TryGetSenses(out EnemySenses senses)
        {
            senses = default;

            if (_player == null)
                return false;

            var self = (Vector2)transform.position;
            var other = (Vector2)_player.transform.position;

            senses = new EnemySenses
            {
                HasPlayer = true,
                SelfX = self.x,
                SelfY = self.y,
                PlayerX = other.x,
                PlayerY = other.y,
                PlayerDistance = Vector2.Distance(self, other)
            };
            return true;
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
