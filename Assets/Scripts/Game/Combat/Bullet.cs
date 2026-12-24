using System;
using UnityEngine;
using ZeroWalker.Core.Model;
using ZeroWalker.Framework.Content;
using ZeroWalker.VFX;

namespace ZeroWalker.Combat
{
    /// <summary>
    /// 直线飞行的子弹。
    /// 使用 Trigger 触发器 + 连续碰撞检测，命中「这一发该打的标签」后立即销毁（玩家子弹打 Enemy、敌人子弹打 Player），其它一律穿过。
    /// 支持三种外观：普通子弹（保持原画颜色）、特殊子弹（OnAttack 事件射出，换用白色弹体并染成高亮色）与敌方子弹（圆形白色弹体染成红色）。
    /// 速度/存活时间/伤害/颜色等数值来自 Content/data/bullet.json。
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(Collider2D))]
    public class Bullet : MonoBehaviour
    {
        [Header("资源引用")]
        [Tooltip("特殊子弹使用的白色弹体贴图，配合 specialColor 染成高亮颜色")]
        [SerializeField] private Sprite specialSprite;

        [Tooltip("敌方子弹使用的圆形白色弹体贴图，配合 enemyColor 染成红色")]
        [SerializeField] private Sprite enemySprite;

        [Tooltip("命中目标时在命中点生成的特效预制体（播放结束后自行销毁）")]
        [SerializeField] private HitEffect hitEffectPrefab;

        private Rigidbody2D _body;
        private SpriteRenderer _renderer;
        private Sprite _normalSprite;
        private Vector3 _baseScale;
        private Vector2 _direction;
        private float _speed;
        private bool _launched;
        private string _targetTag = GameTags.Enemy;
        private BulletSide _side = BulletSide.Player;

        /// <summary>本发子弹实际使用的着色。</summary>
        public Color ShotColor { get; private set; } = Color.white;

        /// <summary>本发子弹的阵营；飞行光效据此选择光晕参数。</summary>
        public BulletSide Side => _side;

        /// <summary>发射后广播本发子弹的着色；飞行光效、音效等表现订阅。</summary>
        public event Action<Color> Launched;

        /// <summary>子弹可调数值（来自 Content/data/bullet.json）。</summary>
        private BulletTuning Tuning
        {
            get { return ContentLoader.Current.bullet; }
        }

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            _renderer = GetComponent<SpriteRenderer>();

            if (_renderer != null)
                _normalSprite = _renderer.sprite;

            _baseScale = transform.localScale;
        }

        /// <summary>
        /// 发射子弹。special 为 true 时使用特殊颜色/弹体；
        /// side 决定这一发能打谁（玩家子弹打 Enemy 标签，敌人子弹打 Player 标签）。
        /// </summary>
        public void Launch(Vector2 direction, BulletSide side = BulletSide.Player, bool special = false, float speedOverride = -1f)
        {
            if (direction.sqrMagnitude < 0.0001f) direction = Vector2.right;

            _targetTag = side == BulletSide.Player ? GameTags.Enemy : GameTags.Player;
            _side = side;
            _direction = direction.normalized;
            _launched = true;

            // 单发覆盖只影响这一发，不回写共享的内容表
            _speed = speedOverride > 0f ? speedOverride : Tuning.speed;

            ApplyVisual(special);

            // 绕 Z 轴旋转朝向（2D 中不要用 transform.right，会绕 Y 轴翻转）
            var angle = Mathf.Atan2(_direction.y, _direction.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);

            _body.velocity = _direction * _speed;

            Launched?.Invoke(ShotColor);
            Destroy(gameObject, Tuning.lifeTime);
        }

        private void ApplyVisual(bool special)
        {
            if (_side == BulletSide.Enemy)
            {
                ShotColor = Tuning.enemyColor.ToColor();
                // 敌方子弹固定使用圆形白色弹体；贴图缺失时退回普通子弹外观
                ApplyRenderer(enemySprite != null ? enemySprite : _normalSprite, Tuning.enemyScale);
                return;
            }

            ShotColor = special ? Tuning.specialColor.ToColor() : Tuning.normalColor.ToColor();

            // 特殊子弹换用白色弹体贴图，染色后颜色才干净（橙色贴图直接染蓝会发绿）
            ApplyRenderer(special && specialSprite != null ? specialSprite : _normalSprite,
                special ? Tuning.specialScale : 1f);
        }

        private void ApplyRenderer(Sprite sprite, float scale)
        {
            if (_renderer == null) return;

            _renderer.sprite = sprite;
            _renderer.color = ShotColor;
            transform.localScale = new Vector3(_baseScale.x * scale, _baseScale.y * scale, _baseScale.z);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!_launched) return;

            // 只认这一发该打的标签：玩家子弹打 Enemy，敌人子弹打 Player。
            // 相机边界（CinemachineConfiner）、地形、同阵营一律穿过。
            if (other.tag != _targetTag) return;

            // 命中特效对所有目标都播，扣血则交给目标自己实现 IDamageable
            SpawnHitEffect(other);

            var damageable = other.GetComponentInParent<IDamageable>();
            if (damageable != null) damageable.TakeDamage(Tuning.damage);

            Destroy(gameObject);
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
