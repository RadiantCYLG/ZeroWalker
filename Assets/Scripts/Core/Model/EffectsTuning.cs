using System.Collections.Generic;

namespace ZeroWalker.Core.Model
{
    /// <summary>一次「闪光/缩放」特效的时长与缩放区间。</summary>
    public sealed class FlashTuning
    {
        /// <summary>特效持续时间（秒）。</summary>
        public float duration = 0.06f;

        /// <summary>起始缩放。</summary>
        public float startScale = 0.9f;

        /// <summary>结束缩放。</summary>
        public float endScale = 1.35f;
    }

    /// <summary>玩家脚底阴影的表现参数。对应 Content/data/effects.json 的 playerShadow。</summary>
    public sealed class ShadowTuning
    {
        /// <summary>阴影颜色（RGBA）。</summary>
        public RgbaColor color = new RgbaColor(0.02f, 0.03f, 0.05f, 0.5f);

        /// <summary>阴影相对贴图原始尺寸的缩放（x 横向拉宽、y 纵向压扁）。</summary>
        public Vec3 scale = new Vec3(1.6f, 0.85f, 1f);
    }

    /// <summary>子弹飞行时的光晕与拖尾表现参数。对应 Content/data/effects.json 的 bulletFx。</summary>
    public sealed class BulletFxTuning
    {
        /// <summary>光晕相对子弹局部坐标的缩放。</summary>
        public Vec3 glowScale = new Vec3(2.2f, 2f, 1f);

        /// <summary>光晕的不透明度（0–1）。</summary>
        public float glowAlpha = 0.55f;

        /// <summary>拖尾相对子弹局部坐标的缩放（x 为长度）。</summary>
        public Vec3 trailScale = new Vec3(3.2f, 0.9f, 1f);

        /// <summary>拖尾中心相对子弹的局部偏移（x 负值表示拖在身后）。</summary>
        public Vec3 trailOffset = new Vec3(-0.7f, 0f, 0f);

        /// <summary>拖尾的不透明度（0–1）。</summary>
        public float trailAlpha = 0.5f;

        /// <summary>敌方子弹光晕相对子弹局部坐标的缩放；可用非等比缩放把软椭圆压成圆形光晕。</summary>
        public Vec3 enemyGlowScale = new Vec3(0.85f, 2.55f, 1f);

        /// <summary>敌方子弹光晕的不透明度（0–1）。</summary>
        public float enemyGlowAlpha = 0.35f;

        /// <summary>敌方子弹拖尾的不透明度（0–1）。</summary>
        public float enemyTrailAlpha = 0.35f;
    }

    /// <summary>
    /// 纯表现类特效数值（不含玩法判定）。对应 Content/data/effects.json。
    /// SpriteFlash 默认使用 muzzleFlash 档；命中特效由 HitEffect 指定 hitFlash / hitGlowFlash 档。
    /// </summary>
    public sealed class EffectsTuning
    {
        /// <summary>枪口火光（星芒层）。</summary>
        public FlashTuning muzzleFlash = new FlashTuning { duration = 0.09f, startScale = 1.1f, endScale = 1.8f };

        /// <summary>枪口火光（光晕层）。</summary>
        public FlashTuning muzzleGlowFlash = new FlashTuning { duration = 0.08f, startScale = 1.2f, endScale = 2.1f };

        /// <summary>命中闪光（星芒层）。</summary>
        public FlashTuning hitFlash = new FlashTuning { duration = 0.22f, startScale = 0.8f, endScale = 2f };

        /// <summary>命中闪光（光晕层）。</summary>
        public FlashTuning hitGlowFlash = new FlashTuning { duration = 0.22f, startScale = 0.9f, endScale = 2.2f };

        /// <summary>命中特效的默认叠加色。</summary>
        public RgbaColor hitEffectTint = new RgbaColor(0.35f, 0.95f, 1f, 1f);

        /// <summary>命中特效在闪光结束后的额外保留时间（秒）。</summary>
        public float hitEffectDestroyDelay = 0.02f;

        /// <summary>子弹飞行光效（光晕与拖尾）。</summary>
        public BulletFxTuning bulletFx = new BulletFxTuning();

        /// <summary>玩家脚底阴影。</summary>
        public ShadowTuning playerShadow = new ShadowTuning();

        public void Validate(List<string> problems)
        {
            ValidateFlash("effects.muzzleFlash", muzzleFlash, problems);
            ValidateFlash("effects.muzzleGlowFlash", muzzleGlowFlash, problems);
            ValidateFlash("effects.hitFlash", hitFlash, problems);
            ValidateFlash("effects.hitGlowFlash", hitGlowFlash, problems);
            ValidateColor("effects.hitEffectTint", hitEffectTint, problems);

            if (hitEffectDestroyDelay < 0f || hitEffectDestroyDelay > 5f)
            {
                problems.Add("effects.hitEffectDestroyDelay 超出范围 [0, 5]");
            }

            if (bulletFx == null)
            {
                problems.Add("effects.bulletFx 缺失");
            }
            else
            {
                ValidateScale("effects.bulletFx.glowScale", bulletFx.glowScale, problems);
                ValidateScale("effects.bulletFx.trailScale", bulletFx.trailScale, problems);
                ValidateOffset("effects.bulletFx.trailOffset", bulletFx.trailOffset, problems);
                ValidateScale("effects.bulletFx.enemyGlowScale", bulletFx.enemyGlowScale, problems);

                if (bulletFx.glowAlpha < 0f || bulletFx.glowAlpha > 1f)
                {
                    problems.Add("effects.bulletFx.glowAlpha 超出范围 [0, 1]");
                }

                if (bulletFx.trailAlpha < 0f || bulletFx.trailAlpha > 1f)
                {
                    problems.Add("effects.bulletFx.trailAlpha 超出范围 [0, 1]");
                }

                if (bulletFx.enemyGlowAlpha < 0f || bulletFx.enemyGlowAlpha > 1f)
                {
                    problems.Add("effects.bulletFx.enemyGlowAlpha 超出范围 [0, 1]");
                }

                if (bulletFx.enemyTrailAlpha < 0f || bulletFx.enemyTrailAlpha > 1f)
                {
                    problems.Add("effects.bulletFx.enemyTrailAlpha 超出范围 [0, 1]");
                }
            }

            if (playerShadow == null)
            {
                problems.Add("effects.playerShadow 缺失");
            }
            else
            {
                ValidateColor("effects.playerShadow.color", playerShadow.color, problems);
                ValidateScale("effects.playerShadow.scale", playerShadow.scale, problems);
            }
        }

        private static void ValidateFlash(string label, FlashTuning flash, List<string> problems)
        {
            if (flash == null)
            {
                problems.Add(label + " 缺失");
                return;
            }

            if (flash.duration < 0.001f || flash.duration > 5f)
            {
                problems.Add(label + ".duration 超出范围 [0.001, 5]");
            }

            if (flash.startScale < 0.01f || flash.startScale > 20f)
            {
                problems.Add(label + ".startScale 超出范围 [0.01, 20]");
            }

            if (flash.endScale < 0.01f || flash.endScale > 20f)
            {
                problems.Add(label + ".endScale 超出范围 [0.01, 20]");
            }
        }

        private static void ValidateColor(string label, RgbaColor color, List<string> problems)
        {
            if (color == null)
            {
                problems.Add(label + " 缺失");
                return;
            }

            if (color.r < 0f || color.r > 1f) problems.Add(label + ".r 超出范围 [0, 1]");
            if (color.g < 0f || color.g > 1f) problems.Add(label + ".g 超出范围 [0, 1]");
            if (color.b < 0f || color.b > 1f) problems.Add(label + ".b 超出范围 [0, 1]");
            if (color.a < 0f || color.a > 1f) problems.Add(label + ".a 超出范围 [0, 1]");
        }

        private static void ValidateScale(string label, Vec3 scale, List<string> problems)
        {
            if (scale == null)
            {
                problems.Add(label + " 缺失");
                return;
            }

            if (scale.x < 0.01f || scale.x > 20f) problems.Add(label + ".x 超出范围 [0.01, 20]");
            if (scale.y < 0.01f || scale.y > 20f) problems.Add(label + ".y 超出范围 [0.01, 20]");
            if (scale.z < 0.01f || scale.z > 20f) problems.Add(label + ".z 超出范围 [0.01, 20]");
        }

        private static void ValidateOffset(string label, Vec3 offset, List<string> problems)
        {
            if (offset == null)
            {
                problems.Add(label + " 缺失");
                return;
            }

            if (offset.x < -10f || offset.x > 10f) problems.Add(label + ".x 超出范围 [-10, 10]");
            if (offset.y < -10f || offset.y > 10f) problems.Add(label + ".y 超出范围 [-10, 10]");
            if (offset.z < -10f || offset.z > 10f) problems.Add(label + ".z 超出范围 [-10, 10]");
        }
    }

    /// <summary>Spine 动画播放参数。对应 Content/data/animation.json。</summary>
    public sealed class AnimationTuning
    {
        /// <summary>动作之间的默认过渡时间（秒）。</summary>
        public float defaultMix = 0.08f;

        /// <summary>Move（移动）动画的播放速度倍率：1 = 原速，越大迈步越快。只改动画播放，不改位移速度。</summary>
        public float moveTimeScale = 1.5f;

        /// <summary>近战敌人 Run 动画当 Move 用时的播放速度倍率：1 = 原速，越小走得越慢。只改动画播放，不改位移速度。</summary>
        public float meleeMoveTimeScale = 0.6f;

        /// <summary>远程敌人攻击动画判定为「上/下」的扇形角度：相对正上/正下方多少度以内，默认 45 度。</summary>
        public float rangedVerticalAimAngle = 45f;

        /// <summary>1 技能 Skill_01 动画的最长播放时间（秒）：原动画更长时等比加速，玩家在此时长内恢复行动。</summary>
        public float skill1MaxDuration = 0.5f;

        public void Validate(List<string> problems)
        {
            if (defaultMix < 0f)
            {
                problems.Add("animation.defaultMix 不能为负数");
            }

            if (moveTimeScale <= 0f)
            {
                problems.Add("animation.moveTimeScale 必须大于 0");
            }

            if (meleeMoveTimeScale <= 0f)
            {
                problems.Add("animation.meleeMoveTimeScale 必须大于 0");
            }

            if (rangedVerticalAimAngle < 0f || rangedVerticalAimAngle > 90f)
            {
                problems.Add("animation.rangedVerticalAimAngle 必须在 0–90 之间");
            }

            if (skill1MaxDuration < 0.1f || skill1MaxDuration > 5f)
            {
                problems.Add("animation.skill1MaxDuration 必须在 [0.1, 5] 之间");
            }
        }
    }

    /// <summary>枪口位置参数。对应 Content/data/muzzle.json（骨骼名在 assets.json）。</summary>
    public sealed class MuzzleTuning
    {
        /// <summary>找不到骨骼时相对角色的局部偏移。</summary>
        public Vec3 fallbackOffset = new Vec3(0.85f, 1.05f, 0f);
    }
}
