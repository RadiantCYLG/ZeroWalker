using System.Collections.Generic;
using Spine.Unity;
using UnityEngine;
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
    public abstract class EnemyAgent : MonoBehaviour
    {
        [Tooltip("用于左右翻面的视觉节点；留空则翻自身")]
        [SerializeField] private Transform visual;

        private static readonly List<EnemyAgent> Active = new List<EnemyAgent>();

        private Rigidbody2D _body;
        private EnemyHealth _health;
        private PlayerController _player;
        private float _reviveRemaining;

        protected Rigidbody2D Body => _body;
        protected EnemyHealth Health => _health;
        protected PlayerController Player => _player;

        /// <summary>场景里所有还活着的敌人（死亡会关闭组件，这里仍保留引用直到销毁）。</summary>
        protected static IReadOnlyList<EnemyAgent> ActiveAgents => Active;

        /// <summary>刚刷新出来的敌人还在播复活动画时返回 true，期间不跑 AI、不移动。</summary>
        public bool IsReviving { get; private set; }

        /// <summary>子类从内容表取出自己的复活动画名。</summary>
        protected abstract string ReviveAnimationName { get; }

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

            Active.Add(this);
        }

        private void OnDestroy()
        {
            Active.Remove(this);
        }

        protected virtual void Start()
        {
            _player = FindObjectOfType<PlayerController>();
            _reviveRemaining = ResolveReviveDuration();
            if (_reviveRemaining <= 0f)
                IsReviving = false;
        }

        private void Update()
        {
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

        private void HandleDied()
        {
            _body.velocity = Vector2.zero;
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
            var player = Object.FindObjectOfType<PlayerController>();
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
