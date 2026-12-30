using System;
using Spine;
using Spine.Unity;
using UnityEngine;
using ZeroWalker.Combat;
using ZeroWalker.Core.Ai;
using ZeroWalker.Framework.Content;

namespace ZeroWalker.Enemies
{
    /// <summary>
    /// 远程型敌人：固定不动，玩家进入视野后瞄准 → 开火 → 冷却。
    /// AI 决策全在 <see cref="RangedEnemyBrain"/>（纯 C#），这里只负责每次「该开枪了」生成一颗子弹。
    /// </summary>
    public sealed class RangedEnemy : EnemyAgent
    {
        [Tooltip("子弹预制体（与玩家共用，靠 BulletSide 区分阵营）")]
        [SerializeField] private Bullet bulletPrefab;

        [Tooltip("远程敌人骨架上的 Spine 动画组件；留空则取子物体上的 SkeletonAnimation")]
        [SerializeField] private SkeletonAnimation skeletonAnimation;

        private RangedEnemyBrain _brain;
        private Bone _muzzleBone;
        private bool _muzzleBoneChecked;

        /// <summary>状态变化时广播（Scan/Aim/Fire/Cooldown），表现层据此切动画。</summary>
        public event Action<RangedEnemyState> StateChanged;

        /// <summary>当前 AI 状态（只读，供表现层查询）。</summary>
        public RangedEnemyState State => _brain != null ? _brain.State : RangedEnemyState.Scan;

        protected override string ReviveAnimationName => ContentLoader.Current.assets.rangedEnemy.animations.revive;

        protected override void OnReviveFinished()
        {
            StateChanged?.Invoke(State);
        }

        /// <summary>玩家相对敌人的位置（只读，供表现层按方位选择攻击动画）。</summary>
        public Vector2 AimOffset
        {
            get
            {
                if (Player == null)
                    return Vector2.zero;

                return (Vector2)Player.transform.position - (Vector2)transform.position;
            }
        }

        protected override void Awake()
        {
            base.Awake();

            if (skeletonAnimation == null)
                skeletonAnimation = GetComponentInChildren<SkeletonAnimation>();
        }

        protected override void ResetBehavior()
        {
            _brain = new RangedEnemyBrain(ContentLoader.Current.enemies.ranged);
        }

        protected override void OnPlayerDied()
        {
            // 新大脑从 Scan 开始，立刻广播让表现退出瞄准/开火并回到 Idle。
            StateChanged?.Invoke(State);
        }

        private void FixedUpdate()
        {
            if (IsReviving || _brain == null || !TryGetSenses(out var senses))
                return;

            var previous = _brain.State;
            // 减速放慢瞄准与开火冷却节奏（远程敌人不移动，子弹飞行速度不变）
            var dt = Time.fixedDeltaTime;
            var intent = _brain.Tick(dt * ActionSpeedMultiplier, senses);
            // 远程敌人平时不动，但护罩会把它平滑挤出；挤出速度不受自身减速影响
            KeepOutsideShield(ref intent, dt);
            ApplyIntent(intent);

            if (_brain.State != previous)
                StateChanged?.Invoke(_brain.State);

            if (intent.Shoot)
                Shoot();
        }

        private void Shoot()
        {
            if (bulletPrefab == null || Player == null)
                return;

            var origin = GetMuzzlePosition();
            var direction = (Vector2)Player.transform.position - (Vector2)origin;
            if (direction.sqrMagnitude < 0.0001f)
                direction = Vector2.right;

            var tuning = ContentLoader.Current.enemies.ranged;
            var bullet = Instantiate(bulletPrefab, origin, Quaternion.identity);
            // 远程伤害只覆盖这一发，不修改共享的 bullet.json 或玩家子弹
            bullet.Launch(direction, BulletSide.Enemy, false, tuning.bulletSpeed, tuning.damage);
        }

        /// <summary>从骨架的枪口骨骼取世界坐标；找不到骨骼时退回根节点位置。</summary>
        private Vector3 GetMuzzlePosition()
        {
            if (skeletonAnimation != null)
            {
                if (!_muzzleBoneChecked)
                {
                    var skeleton = skeletonAnimation.Skeleton;
                    if (skeleton != null)
                    {
                        _muzzleBoneChecked = true;
                        var boneName = ContentLoader.Current.assets.rangedEnemy.muzzleBone;
                        _muzzleBone = skeleton.FindBone(boneName);
                        if (_muzzleBone == null)
                            Debug.LogError("[RangedEnemy] 骨架里找不到枪口骨骼 \"" + boneName + "\"（assets.json 的 rangedEnemy.muzzleBone）");
                    }
                }

                if (_muzzleBone != null)
                    return skeletonAnimation.transform.TransformPoint(new Vector3(_muzzleBone.WorldX, _muzzleBone.WorldY, 0f));
            }

            return transform.position;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private void OnDrawGizmos()
        {
            var ranged = ContentLoader.Current.enemies.ranged;
            var center = transform.position;
            DrawDebugCircle(center, ranged.detectRadius, new Color(1f, 0.9f, 0.3f, 0.9f));
            DrawDebugDetectionRay(
                center,
                ranged.detectRadius,
                new Color(1f, 0.2f, 0.2f, 1f),
                new Color(0.7f, 0.7f, 0.7f, 0.7f));
        }
#endif
    }
}
