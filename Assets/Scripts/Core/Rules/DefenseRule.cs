namespace ZeroWalker.Core.Rules
{
    /// <summary>
    /// 玩家防御减伤规则：原始伤害减去当前防御力，最低保留 1 点。
    /// 纯逻辑，不依赖 UnityEngine，可单独测试。
    /// </summary>
    public static class DefenseRule
    {
        /// <summary>
        /// 计算经过防御力减免后的实际伤害。
        /// 原始伤害不大于 0 时仍返回 0；否则至少造成 1 点伤害。
        /// </summary>
        public static int Apply(int rawDamage, int defense)
        {
            if (rawDamage <= 0)
            {
                return 0;
            }

            var reduced = rawDamage - (defense < 0 ? 0 : defense);
            return reduced < 1 ? 1 : reduced;
        }
    }
}
