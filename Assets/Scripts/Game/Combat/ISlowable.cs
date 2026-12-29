namespace ZeroWalker.Combat
{
    /// <summary>
    /// 能被减速的目标（目前由敌人实现）。
    /// 激光命中后只通过这个接口结算减速，不直接依赖具体敌人组件；
    /// 后续新增可减速目标只要实现它即可。
    /// </summary>
    public interface ISlowable
    {
        /// <summary>
        /// 施加/刷新减速：speedMultiplier 为行动速度倍率（0~1，越小越慢），duration 为持续秒数。
        /// 重复命中时取更慢的倍率与更长的剩余时间。
        /// </summary>
        void ApplySlow(float speedMultiplier, float duration);
    }
}
