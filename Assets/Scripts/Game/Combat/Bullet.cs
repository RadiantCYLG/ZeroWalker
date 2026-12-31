using System;
using System.Collections.Generic;
using UnityEngine;
using ZeroWalker.Core.Model;
using ZeroWalker.Framework.Content;
using ZeroWalker.VFX;

namespace ZeroWalker.Combat
{
    /// <summary>
    /// 直线飞行的子弹。
    /// 使用 Trigger 触发器 + 连续碰撞检测，命中「这一发该打的标签」或寿命耗尽后结束（玩家子弹打 Enemy、敌人子弹打 Player），其它一律穿过。
    /// 支持三种外观：普通子弹（保持原画颜色）、特殊子弹（OnAttack 事件射出，换用白色弹体并染成高亮色）与敌方子弹（圆形白色弹体染成红色）。
    /// 另有 1 技能激光模式：把白色弹体沿飞行方向拉长，命中每个敌人只结算一次（伤害 + 减速），但不会停下，寿命耗尽才结束。
    /// 激光除触发器回调外，每个物理帧还对上一帧到当前帧的位移做包含触发器的圆形扫掠，避免高速越过窄碰撞体漏判。
    /// 玩家子弹由 <see cref="BulletPool"/> 复用：结束时广播 <see cref="Finished"/> 交给池回收，未订阅者（如敌方子弹）仍直接销毁。
    /// 速度/存活时间/伤害/颜色等数值来自 Content/data/bullet.json。
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(Collider2D))]
    public class Bullet : MonoBehaviour
    {
        [Header("资源引用")]
        [Tooltip("特殊子弹使用的白色弹体贴图，配合 specialColor 染成高亮颜色")]
        [SerializeField] private Sprite specialSprite;

        [Tooltip("1 技能激光使用的横向光束贴图；使用激光时隐藏普通子弹的附加光晕与拖尾")]
        [SerializeField] private Sprite laserSprite;

        [Tooltip("敌方子弹使用的圆形白色弹体贴图，配合 enemyColor 染成红色")]
        [SerializeField] private Sprite enemySprite;

        [Tooltip("命中目标时在命中点生成的特效预制体（播放结束后自行销毁）")]
        [SerializeField] private HitEffect hitEffectPrefab;

        private Rigidbody2D _body;
        private Collider2D _collider;
        private SpriteRenderer _renderer;
        private Sprite _normalSprite;
        private Color _baseColor = Color.white;
        private Vector3 _baseScale;
        private Vector2 _direction;
        private float _speed;
        private int _damage;
        private float _remainingLife;
        private bool _launched;
        private bool _isLaser;
        private string _targetTag = GameTags.Enemy;
        private BulletSide _side = BulletSide.Player;

        // 激光每穿过一个目标只结算一次；复用前清空，避免同一目标在多个碰撞体间重复受伤
        private HashSet<IDamageable> _piercedTargets;
        // 激光物理扫掠：固定复用一个命中缓冲与带触发器过滤，避免每个物理帧分配。
        private ContactFilter2D _laserFilter;
        private RaycastHit2D[] _laserHits;
        private Vector2 _laserSweepFrom;

        /// <summary>本发子弹实际使用的着色。</summary>
        public Color ShotColor { get; private set; } = Color.white;

        /// <summary>本发子弹的阵营；飞行光效据此选择光晕参数。</summary>
        public BulletSide Side => _side;

        /// <summary>发射后广播本发子弹的着色；飞行光效、音效等表现订阅。</summary>
        public event Action<Color> Launched;

        /// <summary>
        /// 子弹寿命耗尽或命中目标、结束飞行时广播。
        /// 对象池订阅后把子弹失活入队复用；没有订阅者时（如敌方子弹）在 <see cref="Finish"/> 中直接销毁。
        /// </summary>
        public event Action<Bullet> Finished;

        /// <summary>子弹可调数值（来自 Content/data/bullet.json）。</summary>
        private BulletTuning Tuning
        {
            get { return ContentLoader.Current.bullet; }
        }

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            _collider = GetComponent<Collider2D>();
            _renderer = GetComponent<SpriteRenderer>();
            _laserFilter = new ContactFilter2D { useTriggers = true };
            _laserHits = new RaycastHit2D[32];

            if (_renderer != null)
            {
                _normalSprite = _renderer.sprite;
                _baseColor = _renderer.color;
            }

            _baseScale = transform.localScale;
        }

        /// <summary>是否为 1 技能激光（贯穿多个目标，不因命中而结束）。</summary>
        public bool IsLaser => _isLaser;

        /// <summary>
        /// 清空上一发留下的运行状态，供对象池复用前调用。
        /// 调用后子弹处于未发射状态：速度归零、外观恢复预制体原始贴图/颜色/缩放，等待下一次 Launch 或 LaunchLaser。
        /// </summary>
        public void ResetForReuse()
        {
            _launched = false;
            _isLaser = false;
            _remainingLife = 0f;
            _direction = Vector2.zero;
            _speed = 0f;
            _damage = 0;
            _side = BulletSide.Player;
            _targetTag = GameTags.Enemy;
            ShotColor = Color.white;
            _laserSweepFrom = Vector2.zero;
            if (_piercedTargets != null)
                _piercedTargets.Clear();

            if (_body != null)
            {
                _body.velocity = Vector2.zero;
                _body.angularVelocity = 0f;
            }

            if (_renderer != null)
            {
                if (_normalSprite != null) _renderer.sprite = _normalSprite;
                _renderer.color = _baseColor;
            }

            transform.localScale = _baseScale;
        }

        /// <summary>
        /// 发射子弹。special 为 true 时使用特殊颜色/弹体；
        /// side 决定这一发能打谁（玩家子弹打 Enemy 标签，敌人子弹打 Player 标签）。
        /// damageOverride 大于 0 时只覆盖这一发的命中伤害（远程敌人传入自身 damage），否则使用 bullet.json 的默认伤害。
        /// </summary>
        public void Launch(Vector2 direction, BulletSide side = BulletSide.Player, bool special = false, float speedOverride = -1f, int damageOverride = -1)
        {
            if (direction.sqrMagnitude < 0.0001f) direction = Vector2.right;

            _isLaser = false;
            _targetTag = side == BulletSide.Player ? GameTags.Enemy : GameTags.Player;
            _side = side;
            _direction = direction.normalized;
            _launched = true;

            // 单发覆盖只影响这一发，不回写共享的内容表
            _speed = speedOverride > 0f ? speedOverride : Tuning.speed;
            _damage = damageOverride > 0 ? damageOverride : Tuning.damage;
            _remainingLife = Tuning.lifeTime;

            ApplyVisual(special);

            // 绕 Z 轴旋转朝向（2D 中不要用 transform.right，会绕 Y 轴翻转）
            var angle = Mathf.Atan2(_direction.y, _direction.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);

            _body.velocity = _direction * _speed;

            Launched?.Invoke(ShotColor);
        }

        /// <summary>
        /// 发射 1 技能激光：方向沿用准星方向，外观使用独立激光贴图（缺失时退回特殊弹体），
        /// 颜色/缩放/速度/寿命/伤害/减速均来自 bullet.json。
        /// 激光命中目标不调用 Finish，会继续飞行直到寿命耗尽，再由对象池回收。
        /// </summary>
        public void LaunchLaser(Vector2 direction)
        {
            if (direction.sqrMagnitude < 0.0001f) direction = Vector2.right;

            _isLaser = true;
            _targetTag = GameTags.Enemy;
            _side = BulletSide.Player;
            _direction = direction.normalized;
            _launched = true;
            _speed = Tuning.laserSpeed;
            _remainingLife = Tuning.laserLifeTime;
            if (_piercedTargets != null)
                _piercedTargets.Clear();

            ShotColor = Tuning.laserColor.ToColor();
            var laserArt = laserSprite != null ? laserSprite : (specialSprite != null ? specialSprite : _normalSprite);
            ApplyRenderer(laserArt,
                Tuning.laserScaleX, Tuning.laserScaleY);

            var angle = Mathf.Atan2(_direction.y, _direction.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);

            // 池给出的位置是枪口，但弹体以中心为枢轴；把中心沿飞行方向前移半个弹体长度，
            // 让激光尾部正好贴着枪口出现，而不是以枪口为中心向后穿回角色。
            var halfLength = _renderer != null && _renderer.sprite != null
                ? _renderer.sprite.bounds.extents.x * Mathf.Abs(transform.lossyScale.x)
                : 0f;
            var launchPosition = transform.position + (Vector3)(_direction * halfLength);
            transform.position = launchPosition;
            if (_body != null) _body.position = launchPosition;
            _laserSweepFrom = launchPosition;

            _body.velocity = _direction * _speed;

            Launched?.Invoke(ShotColor);
        }

        /// <summary>激光碰撞体随缩放变化后的世界半径，供扫掠查询使用。</summary>
        private float LaserSweepRadius
        {
            get
            {
                if (_collider is CircleCollider2D circle)
                {
                    var scale = transform.lossyScale;
                    return circle.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y));
                }

                if (_collider != null)
                {
                    var extents = _collider.bounds.extents;
                    return Mathf.Max(extents.x, extents.y);
                }

                return 0f;
            }
        }

        /// <summary>
        /// 激光每个物理帧沿实际位移扫掠一次：高速飞行时即使触发器回调没覆盖到，
        /// 路径线段上的每个敌人碰撞体也都会被收集并逐个结算（同一目标由 _piercedTargets 去重）。
        /// </summary>
        private void FixedUpdate()
        {
            if (!_launched || !_isLaser || _body == null || _laserHits == null)
                return;

            SweepLaser(_body.position);
        }

        /// <summary>从上次扫掠位置到 current 做一次圆扫掠并结算命中的敌人。</summary>
        private void SweepLaser(Vector2 current)
        {
            var delta = current - _laserSweepFrom;
            var distance = delta.magnitude;
            if (distance > 0.0001f)
            {
                var count = Physics2D.CircleCast(
                    _laserSweepFrom,
                    LaserSweepRadius,
                    delta / distance,
                    _laserFilter,
                    _laserHits,
                    distance);

                for (var i = 0; i < count; i++)
                {
                    var hitCollider = _laserHits[i].collider;
                    if (hitCollider == null || hitCollider == _collider) continue;
                    if (!hitCollider.CompareTag(_targetTag)) continue;
                    HandleLaserHit(hitCollider);
                }
            }

            _laserSweepFrom = current;
        }

        private void Update()
        {
            if (!_launched) return;

            // 补上最后一个物理步之后到寿命结束前可能还没扫到的位移。
            if (_isLaser && _body != null && _laserHits != null)
                SweepLaser(_body.position);

            _remainingLife -= Time.deltaTime;
            if (_remainingLife <= 0f) Finish();
        }

        /// <summary>
        /// 结束这一发：先停住并置为未发射，再交给对象池回收；没有回收订阅者时销毁物体。
        /// </summary>
        private void Finish()
        {
            if (!_launched) return;

            _launched = false;
            _remainingLife = 0f;
            if (_body != null) _body.velocity = Vector2.zero;

            var handler = Finished;
            if (handler != null)
            {
                handler(this);
                return;
            }

            Destroy(gameObject);
        }

        private void ApplyVisual(bool special)
        {
            if (_side == BulletSide.Enemy)
            {
                ShotColor = Tuning.enemyColor.ToColor();
                // 敌方子弹固定使用圆形白色弹体；贴图缺失时退回普通子弹外观
                ApplyRenderer(enemySprite != null ? enemySprite : _normalSprite,
                    Tuning.enemyScale, Tuning.enemyScale);
                return;
            }

            ShotColor = special ? Tuning.specialColor.ToColor() : Tuning.normalColor.ToColor();

            // 特殊子弹换用白色弹体贴图，染色后颜色才干净（橙色贴图直接染蓝会发绿）
            var scale = special ? Tuning.specialScale : 1f;
            ApplyRenderer(special && specialSprite != null ? specialSprite : _normalSprite,
                scale, scale);
        }

        private void ApplyRenderer(Sprite sprite, float scaleX, float scaleY)
        {
            if (_renderer == null) return;

            _renderer.sprite = sprite;
            _renderer.color = ShotColor;
            transform.localScale = new Vector3(
                _baseScale.x * scaleX,
                _baseScale.y * scaleY,
                _baseScale.z);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!_launched) return;

            // 只认这一发该打的标签：玩家子弹打 Enemy，敌人子弹打 Player。
            // 相机边界（CinemachineConfiner）、地形、同阵营一律穿过。
            if (other.tag != _targetTag) return;

            if (_isLaser)
            {
                HandleLaserHit(other);
                return;
            }

            // 命中特效对所有目标都播，扣血则交给目标自己实现 IDamageable
            SpawnHitEffect(other);

            var damageable = other.GetComponentInParent<IDamageable>();
            if (damageable != null) damageable.TakeDamage(_damage);

            Finish();
        }

        /// <summary>
        /// 激光贯穿命中：同一目标只结算一次（命中特效 + 减速 + 伤害），不结束飞行。
        /// 先减速再扣血——若这一发把目标打死，死亡处理会把减速状态清掉，避免复活/回池后残留。
        /// </summary>
        private void HandleLaserHit(Collider2D other)
        {
            var damageable = other.GetComponentInParent<IDamageable>();
            if (damageable == null) return;

            if (_piercedTargets == null)
                _piercedTargets = new HashSet<IDamageable>();

            if (!_piercedTargets.Add(damageable)) return;

            SpawnHitEffect(other);

            var slowable = other.GetComponentInParent<ISlowable>();
            if (slowable != null)
                slowable.ApplySlow(Tuning.laserSlowFactor, Tuning.laserSlowDuration);

            damageable.TakeDamage(Tuning.laserDamage);
        }

        /// <summary>在命中点生成击中特效（只对可击中的目标生效）。</summary>
        private void SpawnHitEffect(Collider2D other)
        {
            if (hitEffectPrefab == null) return;

            var point = other.ClosestPoint(transform.position);
            var effect = Instantiate(hitEffectPrefab, new Vector3(point.x, point.y, 0f), Quaternion.identity);

            // 特效颜色跟随子弹，保证命中特效与射出的子弹视觉一致
            effect.SetTint(ShotColor);
        }
    }
}
