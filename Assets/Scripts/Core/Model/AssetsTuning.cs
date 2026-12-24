using System.Collections.Generic;

namespace ZeroWalker.Core.Model
{
    /// <summary>
    /// 资源 key 登记表。对应 Content/data/assets.json。
    /// 「用名字去找资源」的 key（动画名、骨骼名、将来的音效/特效 key）只写在这里，
    /// 代码里不裸写字符串，换资源只改这张表。
    /// </summary>
    public sealed class AssetsTuning
    {
        /// <summary>Spine 运行时资源（骨骼动画）的 key。</summary>
        public SpineAssets spine = new SpineAssets();

        /// <summary>近战敌人的 Spine 动画 key。</summary>
        public EnemySpineAssets meleeEnemy = new EnemySpineAssets();

        /// <summary>远程敌人的 Spine 动画与枪口骨骼 key。</summary>
        public RangedEnemySpineAssets rangedEnemy = new RangedEnemySpineAssets();

        public void Validate(List<string> problems)
        {
            spine.Validate(problems);
            meleeEnemy.Validate(problems);
            rangedEnemy.Validate(problems);
        }
    }

    /// <summary>Spine 骨架内可直接用名字定位的东西。</summary>
    public sealed class SpineAssets
    {
        /// <summary>动画名表。</summary>
        public SpineAnimations animations = new SpineAnimations();

        /// <summary>枪口骨骼名；骨架里找不到就退回 muzzle.json 的 fallbackOffset。</summary>
        public string muzzleBone = "F_Muzzle";

        /// <summary>
        /// 瞄准时用来带枪的那根骨骼（枪口绕它转）。默认是持枪的手腕：手与枪一起转，
        /// 枪柄不会离开手。改成枪的根骨骼（F_Gun_05）就只有枪身转、手不动。
        /// </summary>
        public string aimBone = "F_R_Hand_01";

        public void Validate(List<string> problems)
        {
            if (string.IsNullOrEmpty(muzzleBone))
            {
                problems.Add("assets.spine.muzzleBone 不能为空");
            }

            if (string.IsNullOrEmpty(aimBone))
            {
                problems.Add("assets.spine.aimBone 不能为空");
            }

            animations.Validate(problems);
        }
    }

    /// <summary>Blitz 用到的 Spine 动画名与事件名。</summary>
    public sealed class SpineAnimations
    {
        public string idle = "Idle";
        public string move = "Move";
        public string attackBegin = "Attack_Begin";
        public string attackLoop = "Attack_Loop";
        public string attackEnd = "Attack_End";

        /// <summary>Attack_Loop 中标记「枪口开火」的 Spine 事件名。</summary>
        public string attackEvent = "OnAttack";

        public string die = "Die";
        public string start = "Start";
        public string skill01 = "Skill_01";
        public string skill02 = "Skill_02";

        public void Validate(List<string> problems)
        {
            RequireName(problems, "idle", idle);
            RequireName(problems, "move", move);
            RequireName(problems, "attackBegin", attackBegin);
            RequireName(problems, "attackLoop", attackLoop);
            RequireName(problems, "attackEnd", attackEnd);
            RequireName(problems, "attackEvent", attackEvent);
            RequireName(problems, "die", die);
            RequireName(problems, "start", start);
            RequireName(problems, "skill01", skill01);
            RequireName(problems, "skill02", skill02);
        }

        private static void RequireName(List<string> problems, string field, string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                problems.Add("assets.spine.animations." + field + " 不能为空");
            }
        }
    }

    /// <summary>近战敌人用到的 Spine 动画名（骨架是 ClanMelee）。</summary>
    public sealed class EnemySpineAssets
    {
        /// <summary>近战敌人预制体相对 Resources 的路径（不带扩展名），运行时用 ContentLoader.LoadPrefab 加载。</summary>
        public string prefab = "Prefabs/Enemies/MeleeEnemy";

        public EnemySpineAnimations animations = new EnemySpineAnimations();

        public void Validate(List<string> problems)
        {
            if (string.IsNullOrEmpty(prefab))
            {
                problems.Add("assets.meleeEnemy.prefab 不能为空");
            }

            animations.Validate(problems);
        }
    }

    /// <summary>近战敌人各状态对应的动画名。</summary>
    public sealed class EnemySpineAnimations
    {
        public string idle = "Idle";

        /// <summary>移动用 Run（素材里没有单独的 Move 动画），播放速度由 animation.json 的 meleeMoveTimeScale 压低。</summary>
        public string move = "Run";

        public string attack = "Attack_1";
        public string die = "Death";

        /// <summary>刚刷新时播放的复活动画。</summary>
        public string revive = "Revive";

        public void Validate(List<string> problems)
        {
            RequireName(problems, "idle", idle);
            RequireName(problems, "move", move);
            RequireName(problems, "attack", attack);
            RequireName(problems, "die", die);
            RequireName(problems, "revive", revive);
        }

        private static void RequireName(List<string> problems, string field, string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                problems.Add("assets.meleeEnemy.animations." + field + " 不能为空");
            }
        }
    }

    /// <summary>远程敌人用到的 Spine 资源 key（骨架是 ClanRanged）。</summary>
    public sealed class RangedEnemySpineAssets
    {
        /// <summary>远程敌人预制体相对 Resources 的路径（不带扩展名），运行时用 ContentLoader.LoadPrefab 加载。</summary>
        public string prefab = "Prefabs/Enemies/RangedEnemy";

        /// <summary>枪口骨骼名；骨架里找不到就退回敌人根节点位置。</summary>
        public string muzzleBone = "Gun_Muzzel";

        public RangedEnemySpineAnimations animations = new RangedEnemySpineAnimations();

        public void Validate(List<string> problems)
        {
            if (string.IsNullOrEmpty(prefab))
            {
                problems.Add("assets.rangedEnemy.prefab 不能为空");
            }

            if (string.IsNullOrEmpty(muzzleBone))
            {
                problems.Add("assets.rangedEnemy.muzzleBone 不能为空");
            }

            animations.Validate(problems);
        }
    }

    /// <summary>远程敌人各状态对应的动画名。</summary>
    public sealed class RangedEnemySpineAnimations
    {
        public string idle = "Idle";
        public string shootUp = "Attack_Shoot_1";
        public string shootSide = "Attack_Shoot_2";
        public string shootDown = "Attack_Shoot_3";
        public string die = "Death";

        /// <summary>刚刷新时播放的复活动画。</summary>
        public string revive = "Revive";

        public void Validate(List<string> problems)
        {
            RequireName(problems, "idle", idle);
            RequireName(problems, "shootUp", shootUp);
            RequireName(problems, "shootSide", shootSide);
            RequireName(problems, "shootDown", shootDown);
            RequireName(problems, "die", die);
            RequireName(problems, "revive", revive);
        }

        private static void RequireName(List<string> problems, string field, string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                problems.Add("assets.rangedEnemy.animations." + field + " 不能为空");
            }
        }
    }
}
