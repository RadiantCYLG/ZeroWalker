using Spine;
using Spine.Unity;
using UnityEngine;
using ZeroWalker.Core.Ai;
using ZeroWalker.Core.Model;
using ZeroWalker.Framework.Content;

namespace ZeroWalker.Enemies
{
    /// <summary>
    /// 近战敌人的 Spine 表现（视图层）：订阅 <see cref="MeleeEnemy.StateChanged"/> 切换动画，
    /// 订阅 <see cref="EnemyHealth"/> 的受击/死亡事件做闪色与死亡动作。
    /// 逻辑层只广播事件，动画名与播放速度倍率都从内容表取。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MeleeEnemyView : MonoBehaviour
    {
        [Tooltip("近战敌人骨架上的 Spine 动画组件；留空则取子物体上的 SkeletonAnimation")]
        [SerializeField] private SkeletonAnimation skeletonAnimation;

        private MeleeEnemy _enemy;
        private EnemyHealth _health;

        private EnemySpineAnimations _animations;
        private float _defaultMix;
        private float _moveTimeScale;
        private Color _hitColor;
        private float _hitFlashDuration;
        private float _deathDelay;

        private Spine.AnimationState _subscribedState;
        private Color _baseColor = Color.white;
        private float _flashTimer;
        private float _deathTimer;
        private bool _dead;
        private bool _returnToIdle;
        private string _currentAnimation;
        private bool _currentLoop;
        private float _currentBaseTimeScale = 1f;
        private bool _currentAffectedBySlow;

        private void Awake()
        {
            _enemy = GetComponent<MeleeEnemy>();
            _health = GetComponent<EnemyHealth>();

            if (skeletonAnimation == null)
                skeletonAnimation = GetComponentInChildren<SkeletonAnimation>();
        }

        private void Start()
        {
            var content = ContentLoader.Current;
            _animations = content.assets.meleeEnemy.animations;
            _defaultMix = content.animation.defaultMix;
            _moveTimeScale = content.animation.meleeMoveTimeScale;
            _hitColor = content.enemies.hitColor.ToColor();
            _hitFlashDuration = content.enemies.hitFlashDuration;
            _deathDelay = content.enemies.deathDelay;

            if (skeletonAnimation != null)
            {
                var state = skeletonAnimation.AnimationState;
                if (state != null)
                {
                    state.Complete += HandleComplete;
                    _subscribedState = state;
                }

                var skeleton = skeletonAnimation.Skeleton;
                if (skeleton != null)
                    _baseColor = skeleton.GetColor();
            }

            if (_enemy != null && _enemy.IsReviving)
                Play(_animations.revive, false, 1f);
            else
                ApplyState(_enemy != null ? _enemy.State : MeleeEnemyState.Patrol);
        }

        private void OnEnable()
        {
            if (_enemy != null)
            {
                _enemy.StateChanged += HandleStateChanged;
                _enemy.Reused += HandleReused;
                _enemy.SlowChanged += HandleSlowChanged;
            }

            if (_health != null)
            {
                _health.Damaged += HandleDamaged;
                _health.Died += HandleDied;
            }
        }

        private void OnDisable()
        {
            if (_enemy != null)
            {
                _enemy.StateChanged -= HandleStateChanged;
                _enemy.Reused -= HandleReused;
                _enemy.SlowChanged -= HandleSlowChanged;
            }

            if (_health != null)
            {
                _health.Damaged -= HandleDamaged;
                _health.Died -= HandleDied;
            }
        }

        private void OnDestroy()
        {
            if (_subscribedState != null)
            {
                _subscribedState.Complete -= HandleComplete;
                _subscribedState = null;
            }
        }

        private void Update()
        {
            if (_dead)
            {
                // 死亡动画 + deathDelay 播完后通知对象池回收，不再销毁物体
                if (_deathTimer <= 0f)
                    return;

                _deathTimer -= Time.deltaTime;
                if (_deathTimer > 0f)
                    return;

                _deathTimer = 0f;
                if (_enemy != null)
                    _enemy.NotifyDeathFinished();
                return;
            }

            if (_returnToIdle)
            {
                _returnToIdle = false;
                if (_enemy != null && _enemy.State == MeleeEnemyState.Recover)
                    Play(_animations.idle, true, 1f);
            }

            if (_flashTimer <= 0f)
                return;

            _flashTimer -= Time.deltaTime;
            if (_flashTimer > 0f)
                return;

            RestoreColor();
        }

        /// <summary>对象池复用：清掉上一轮的死亡/闪色/动画状态，按复活动画重新开始这一段生命周期。</summary>
        private void HandleReused()
        {
            _dead = false;
            _flashTimer = 0f;
            _deathTimer = 0f;
            _returnToIdle = false;
            _currentAnimation = null;
            _currentLoop = false;
            _currentBaseTimeScale = 1f;
            _currentAffectedBySlow = false;

            if (skeletonAnimation != null)
            {
                var state = skeletonAnimation.AnimationState;
                if (state != null)
                    state.ClearTracks();

                var skeleton = skeletonAnimation.Skeleton;
                if (skeleton != null)
                    skeleton.SetToSetupPose();
            }

            RestoreColor();

            if (_enemy != null && _enemy.IsReviving)
                Play(_animations.revive, false, 1f);
            else
                ApplyState(_enemy != null ? _enemy.State : MeleeEnemyState.Patrol);
        }

        private void HandleStateChanged(MeleeEnemyState state)
        {
            if (_dead || (_enemy != null && _enemy.IsReviving))
                return;

            ApplyState(state);
        }

        private void ApplyState(MeleeEnemyState state)
        {
            if (_animations == null)
                return;

            switch (state)
            {
                case MeleeEnemyState.Patrol:
                case MeleeEnemyState.Chase:
                    Play(_animations.move, true, _moveTimeScale, true);
                    break;

                case MeleeEnemyState.Windup:
                    Play(_animations.attack, false, 1f, true);
                    break;

                case MeleeEnemyState.Lunge:
                case MeleeEnemyState.Recover:
                    // 扑击与硬直沿用 Attack_1，不重新切动画；播完由 HandleComplete 接回 Idle
                    break;
            }
        }

        private void HandleComplete(TrackEntry trackEntry)
        {
            if (_dead || trackEntry == null || trackEntry.Animation == null || _animations == null)
                return;

            if (trackEntry.Animation.Name != _animations.attack)
                return;

            _returnToIdle = true;
        }

        private void HandleDamaged()
        {
            if (_dead || skeletonAnimation == null)
                return;

            var skeleton = skeletonAnimation.Skeleton;
            if (skeleton == null)
                return;

            skeleton.SetColor(_hitColor);
            _flashTimer = _hitFlashDuration;
        }

        private void HandleDied()
        {
            _dead = true;
            _flashTimer = 0f;
            _returnToIdle = false;

            var duration = 0f;

            if (skeletonAnimation != null)
            {
                RestoreColor();

                var state = skeletonAnimation.AnimationState;
                var skeleton = skeletonAnimation.Skeleton;
                if (state != null && skeleton != null && _animations != null)
                {
                    var animation = skeleton.Data.FindAnimation(_animations.die);
                    if (animation != null)
                    {
                        var entry = state.SetAnimation(0, animation.Name, false);
                        if (entry != null)
                        {
                            entry.MixDuration = _defaultMix;
                            entry.TimeScale = 1f;
                        }

                        duration = animation.Duration;
                    }
                }
            }

            // 物体不销毁：等死亡动画和延迟播完后由 Update 通知对象池回收
            _deathTimer = duration + _deathDelay;
        }

        /// <summary>减速开始/刷新/到期时只改当前动画播放速度，不重置动作进度。</summary>
        private void HandleSlowChanged()
        {
            if (_dead || (_enemy != null && _enemy.IsReviving))
                return;

            ApplyCurrentTimeScale();
        }

        private void Play(string animationName, bool loop, float timeScale, bool affectedBySlow = false)
        {
            if (string.IsNullOrEmpty(animationName) || skeletonAnimation == null)
                return;

            _currentBaseTimeScale = timeScale;
            _currentAffectedBySlow = affectedBySlow;

            if (_currentAnimation == animationName && _currentLoop == loop)
            {
                // 同一动画只更新速度（减速变化时也能即时生效），不从头重播
                ApplyCurrentTimeScale();
                return;
            }

            var state = skeletonAnimation.AnimationState;
            if (state == null)
                return;

            var entry = state.SetAnimation(0, animationName, loop);
            if (entry == null)
                return;

            entry.MixDuration = _defaultMix;
            _currentAnimation = animationName;
            _currentLoop = loop;
            ApplyCurrentTimeScale(entry);
        }

        /// <summary>按当前基础倍率叠加敌人减速倍率；Revive / 死亡 / Idle 不受减速影响。</summary>
        private void ApplyCurrentTimeScale(TrackEntry entry = null)
        {
            if (skeletonAnimation == null)
                return;

            if (entry == null)
            {
                var state = skeletonAnimation.AnimationState;
                if (state == null)
                    return;

                entry = state.GetCurrent(0);
            }

            if (entry == null)
                return;

            var slow = _currentAffectedBySlow && _enemy != null && !_dead && !_enemy.IsReviving
                ? _enemy.ActionSpeedMultiplier
                : 1f;
            entry.TimeScale = _currentBaseTimeScale * slow;
        }

        private void RestoreColor()
        {
            if (skeletonAnimation == null)
                return;

            var skeleton = skeletonAnimation.Skeleton;
            if (skeleton != null)
                skeleton.SetColor(_baseColor);
        }
    }
}
