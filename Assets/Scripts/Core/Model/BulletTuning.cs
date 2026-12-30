using System.Collections.Generic;

namespace ZeroWalker.Core.Model
{
    /// <summary>子弹的外观与运动数值。对应 Content/data/bullet.json。</summary>
    public sealed class BulletTuning
    {
        /// <summary>飞行速度（米/秒）。</summary>
        public float speed = 22f;

        /// <summary>存活时间（秒），到时自动销毁。</summary>
        public float lifeTime = 2f;

        /// <summary>命中伤害。</summary>
        public int damage = 1;

        /// <summary>普通弹颜色。</summary>
        public RgbaColor normalColor = RgbaColor.White();

        /// <summary>特殊弹（攻击连射的蓄力弹）颜色。</summary>
        public RgbaColor specialColor = new RgbaColor(0.35f, 0.95f, 1f, 1f);

        /// <summary>特殊弹的缩放倍数。</summary>
        public float specialScale = 1.2f;

        /// <summary>敌方子弹颜色。</summary>
        public RgbaColor enemyColor = new RgbaColor(1f, 0.16f, 0.16f, 1f);

        /// <summary>敌方子弹的缩放倍数。</summary>
        public float enemyScale = 1.5f;

        /// <summary>1 技能激光飞行速度（米/秒）。</summary>
        public float laserSpeed = 40f;

        /// <summary>1 技能激光存活时间（秒），到时结束飞行并回池。</summary>
        public float laserLifeTime = 1.5f;

        /// <summary>1 技能激光对每个穿过敌人的伤害。</summary>
        public int laserDamage = 1;

        /// <summary>激光命中后的行动速度倍率（0~1，越小越慢）。</summary>
        public float laserSlowFactor = 0.35f;

        /// <summary>激光减速持续时间（秒）。</summary>
        public float laserSlowDuration = 3f;

        /// <summary>激光整体染色；默认白色以保持独立激光贴图的原有色彩。</summary>
        public RgbaColor laserColor = RgbaColor.White();

        /// <summary>激光沿飞行方向的长度缩放倍数。</summary>
        public float laserScaleX = 1f;

        /// <summary>激光垂直于飞行方向的粗细缩放倍数。</summary>
        public float laserScaleY = 1f;

        public void Validate(List<string> problems)
        {
            if (speed <= 0f)
            {
                problems.Add("bullet.speed 必须大于 0");
            }

            if (lifeTime <= 0f)
            {
                problems.Add("bullet.lifeTime 必须大于 0");
            }

            if (damage <= 0)
            {
                problems.Add("bullet.damage 必须大于 0");
            }

            if (specialScale <= 0f)
            {
                problems.Add("bullet.specialScale 必须大于 0");
            }

            if (enemyScale <= 0f)
            {
                problems.Add("bullet.enemyScale 必须大于 0");
            }

            if (laserSpeed <= 0f)
            {
                problems.Add("bullet.laserSpeed 必须大于 0");
            }

            if (laserLifeTime <= 0f)
            {
                problems.Add("bullet.laserLifeTime 必须大于 0");
            }

            if (laserDamage <= 0)
            {
                problems.Add("bullet.laserDamage 必须大于 0");
            }

            if (laserSlowFactor < 0.05f || laserSlowFactor > 1f)
            {
                problems.Add("bullet.laserSlowFactor 必须在 0.05~1 之间");
            }

            if (laserSlowDuration <= 0f)
            {
                problems.Add("bullet.laserSlowDuration 必须大于 0");
            }

            if (laserScaleX <= 0f)
            {
                problems.Add("bullet.laserScaleX 必须大于 0");
            }

            if (laserScaleY <= 0f)
            {
                problems.Add("bullet.laserScaleY 必须大于 0");
            }
        }
    }
}
