using UnityEngine;
using ZeroWalker.Combat;
using ZeroWalker.Framework.Content;

namespace ZeroWalker.VFX
{
    /// <summary>
    /// 子弹飞行光效：订阅 Bullet.Launched 事件，把发光与拖尾子精灵点亮并染成这一发的颜色。
    /// 参数（缩放、偏移、不透明度）来自 Content/data/effects.json 的 bulletFx。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Bullet))]
    public sealed class BulletFxView : MonoBehaviour
    {
        [SerializeField] private Bullet bullet;
        [SerializeField] private SpriteRenderer glow;
        [SerializeField] private SpriteRenderer trail;

        private void Awake()
        {
            if (bullet == null) bullet = GetComponent<Bullet>();
            Hide();
        }

        private void OnEnable()
        {
            if (bullet != null) bullet.Launched += HandleLaunched;
        }

        private void OnDisable()
        {
            if (bullet != null) bullet.Launched -= HandleLaunched;
        }

        private void HandleLaunched(Color shotColor)
        {
            var tuning = ContentLoader.Current.effects.bulletFx;
            var enemy = bullet != null && bullet.Side == BulletSide.Enemy;

            if (glow != null)
            {
                var glowColor = shotColor;
                glowColor.a = enemy ? tuning.enemyGlowAlpha : tuning.glowAlpha;
                glow.color = glowColor;
                glow.transform.localScale = (enemy ? tuning.enemyGlowScale : tuning.glowScale).ToVector3();
                glow.enabled = true;
            }

            if (trail != null)
            {
                // 激光本体已经横向拉长，拖尾会从枪口延伸到角色身后，因此只给普通子弹显示拖尾。
                if (bullet != null && bullet.IsLaser)
                {
                    trail.enabled = false;
                }
                else
                {
                    var trailColor = shotColor;
                    trailColor.a = enemy ? tuning.enemyTrailAlpha : tuning.trailAlpha;
                    trail.color = trailColor;
                    trail.transform.localPosition = tuning.trailOffset.ToVector3();
                    trail.transform.localScale = tuning.trailScale.ToVector3();
                    trail.enabled = true;
                }
            }
        }

        private void Hide()
        {
            if (glow != null) glow.enabled = false;
            if (trail != null) trail.enabled = false;
        }
    }
}
