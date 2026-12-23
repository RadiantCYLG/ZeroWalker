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

        protected override void Start()
        {
            base.Start();

            // 巡逻路径以出生点为中心，所以把出生时的 x 当原点交给大脑
            _brain = new MeleeEnemyBrain(ContentLoader.Current.enemies.melee, transform.position.x);
            _lastState = _brain.State;
        }

        private void FixedUpdate()
        {
            if (_brain == null || !TryGetSenses(out var senses))
                return;

            var intent = _brain.Tick(Time.fixedDeltaTime, senses);
            ApplyIntent(intent);

            if (_brain.State != _lastState)
            {
                _lastState = _brain.State;
                StateChanged?.Invoke(_lastState);
            }

            if (intent.Attack)
                HitPlayer();
        }

        /// <summary>玩家还没有血量，命中只播特效。</summary>
        private void HitPlayer()
        {
            if (hitEffectPrefab == null || Player == null)
                return;

            var effect = Instantiate(hitEffectPrefab, Player.transform.position, Quaternion.identity);
            effect.SetTint(ContentLoader.Current.effects.hitEffectTint.ToColor());
        }
    }
}
