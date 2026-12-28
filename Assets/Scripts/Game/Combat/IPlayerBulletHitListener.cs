namespace ZeroWalker.Combat
{
    /// <summary>
    /// 玩家子弹命中后的通知通道。子弹在伤害结算后调用，
    /// 供敌人血条等表现层区分「玩家开枪命中」与近战、环境伤害。
    /// </summary>
    public interface IPlayerBulletHitListener
    {
        /// <summary>玩家子弹命中并完成伤害结算后调用。</summary>
        void OnPlayerBulletHit();
    }
}
