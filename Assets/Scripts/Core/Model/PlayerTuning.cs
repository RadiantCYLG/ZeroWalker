using System.Collections.Generic;

namespace ZeroWalker.Core.Model
{
    /// <summary>
    /// 玩家移动、冲刺的可调数值。对应 Content/data/player.json。
    /// 角色在桥面这条「带子」上做八向移动：A/D 左右（X），W/S 纵深（Y）。
    /// 字段默认值与 JSON 保持一致，仅作「文件缺失/字段缺失」时的兜底，运行时以 JSON 为准。
    /// </summary>
    public sealed class PlayerTuning
    {
        /// <summary>左右移动速度（米/秒）。</summary>
        public float moveSpeed = 5f;

        /// <summary>纵深（上下）移动速度（米/秒）。斜视角下比左右慢一些更自然。</summary>
        public float moveSpeedY = 3.5f;

        /// <summary>一次冲刺的总位移（米）。</summary>
        public float dashDistance = 4f;

        /// <summary>冲刺持续时间（秒）。</summary>
        public float dashDuration = 0.2f;

        /// <summary>冲刺冷却时间（秒）。</summary>
        public float dashCooldown = 0.7f;

        /// <summary>移动输入死区：轴向量的长度不超过它视为「没有移动输入」。</summary>
        public float moveDeadzone = 0.01f;

        /// <summary>玩家生命值上限；一局开始时血量回满。</summary>
        public int maxHealth = 300;

        /// <summary>玩家基础防御力；受到的伤害先按 DefenseRule 减去防御力，最低保留 1 点。</summary>
        public int defense = 10;

        /// <summary>近战每次命中造成的伤害。</summary>
        public int meleeDamage = 1;

        /// <summary>近战判定盒的长度（米，朝角色正面伸出）。盒子的高度由它推导，不再单独开参数。</summary>
        public float meleeRange = 1.4f;

        /// <summary>1 技能冷却时间（秒），从按下 Q 释放技能时开始计时。</summary>
        public float skill1Cooldown = 6f;

        /// <summary>2 技能冷却时间（秒），从按下 F 进入反击防御时开始计时。</summary>
        public float skill2Cooldown = 12f;

        /// <summary>2 技能防护罩与反击防御状态的持续时间（秒）。</summary>
        public float skill2DefenseDuration = 6f;

        /// <summary>2 技能防护罩期间临时增加的防御力。</summary>
        public int skill2DefenseBonus = 30;

        /// <summary>
        /// 2 技能防护罩的可见半径（米）。护罩画面按这个半径绘制，
        /// 护罩持续期间近战/远程敌人的碰撞盒都不能进入这个圆内。
        /// </summary>
        public float skill2ShieldRadius = 1.3f;

        /// <summary>防护罩圆心相对玩家根节点的高度偏移（米）。</summary>
        public float skill2ShieldCenterY = 0.9f;

        /// <summary>
        /// 护罩挤出速度（米/秒）：护罩与近战/远程敌人的碰撞盒相交时，
        /// 敌人每个物理帧最多向外移动这么多，逐帧离开护罩而不是一帧瞬移。
        /// </summary>
        public float skill2ShieldPushSpeed = 3f;

        /// <summary>
        /// 是否启用瞄准角度限制。
        /// false（默认）：不限制，子弹直接朝准星指的方向飞（可朝正上方/正下方）；
        /// true：按 aimMaxAngle 把方向收进面向一侧的扇形。
        /// </summary>
        public bool limitAimAngle;

        /// <summary>
        /// 启用 limitAimAngle 时的最大仰角/俯角（度，相对水平方向，取绝对值）。
        /// 准星越过头顶时仰角会趋近 90°，这里把它夹到上限，子弹打不出「垂直朝天」。
        /// 必须小于 90（等于 90 就会有朝正上方的一发）。
        /// </summary>
        public float aimMaxAngle = 55f;

        /// <summary>
        /// 瞄准时准星相对玩家中心轴的横向死区半宽（米）。
        /// 准星落在中心轴线 ±该值以内时一律优先朝右，超出后才按准星在左/右侧转身；
        /// 判定基准是玩家中心而不是枪口，避免枪口随朝向换边导致中心附近来回抽搐。
        /// </summary>
        public float aimFacingDeadzone = 0.25f;

        /// <summary>冲刺速度（米/秒），由「距离 ÷ 时长」推导，保证总位移等于 dashDistance。</summary>
        public float DashSpeed
        {
            get { return dashDistance / (dashDuration > 0.01f ? dashDuration : 0.01f); }
        }

        public void Validate(List<string> problems)
        {
            if (moveSpeed <= 0f)
            {
                problems.Add("player.moveSpeed 必须大于 0");
            }

            if (moveSpeedY <= 0f)
            {
                problems.Add("player.moveSpeedY 必须大于 0");
            }

            if (dashDistance <= 0f)
            {
                problems.Add("player.dashDistance 必须大于 0");
            }

            if (dashDuration <= 0f)
            {
                problems.Add("player.dashDuration 必须大于 0");
            }

            if (dashCooldown < 0f)
            {
                problems.Add("player.dashCooldown 不能为负数");
            }

            if (moveDeadzone < 0f || moveDeadzone >= 1f)
            {
                problems.Add("player.moveDeadzone 必须在 [0, 1) 之间");
            }

            if (maxHealth < 1)
            {
                problems.Add("player.maxHealth 至少为 1");
            }

            if (defense < 0)
            {
                problems.Add("player.defense 不能为负数");
            }

            if (meleeDamage < 1)
            {
                problems.Add("player.meleeDamage 至少为 1");
            }

            if (meleeRange <= 0f)
            {
                problems.Add("player.meleeRange 必须大于 0");
            }

            if (skill1Cooldown < 0f)
            {
                problems.Add("player.skill1Cooldown 不能为负数");
            }

            if (skill2Cooldown < 0f)
            {
                problems.Add("player.skill2Cooldown 不能为负数");
            }

            if (skill2DefenseDuration < 0f)
            {
                problems.Add("player.skill2DefenseDuration 不能为负数");
            }

            if (skill2DefenseBonus < 0)
            {
                problems.Add("player.skill2DefenseBonus 不能为负数");
            }

            if (skill2ShieldRadius <= 0f || skill2ShieldRadius > 20f)
            {
                problems.Add("player.skill2ShieldRadius 必须在 (0, 20] 之间");
            }

            if (skill2ShieldCenterY < -10f || skill2ShieldCenterY > 10f)
            {
                problems.Add("player.skill2ShieldCenterY 必须在 [-10, 10] 之间");
            }

            if (skill2ShieldPushSpeed <= 0f || skill2ShieldPushSpeed > 20f)
            {
                problems.Add("player.skill2ShieldPushSpeed 必须在 (0, 20] 之间");
            }

            if (aimMaxAngle <= 0f || aimMaxAngle >= 90f)
            {
                problems.Add("player.aimMaxAngle 必须在 (0, 90) 之间");
            }

            if (aimFacingDeadzone < 0f || aimFacingDeadzone > 5f)
            {
                problems.Add("player.aimFacingDeadzone 必须在 [0, 5] 之间");
            }
        }
    }
}
