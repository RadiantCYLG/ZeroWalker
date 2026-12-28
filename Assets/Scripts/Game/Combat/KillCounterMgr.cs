using System;
using ZeroWalker.Enemies;

namespace ZeroWalker.Combat
{
    /// <summary>
    /// 当前地图场景的击杀计数。
    /// 敌人死亡时累加并广播；场景开始时由 PlayerController 重置，HUD 只读计数并订阅变化。
    /// 当前敌人只会受到玩家的子弹或近战伤害，所以 EnemyHealth 死亡即视为玩家击杀。
    /// </summary>
    public sealed class KillCounterMgr
    {
        public static KillCounterMgr Instance { get; } = new KillCounterMgr();

        private KillCounterMgr()
        {
            EnemyHealth.AnyDied += HandleEnemyDied;
        }

        public int KillCount { get; private set; }

        public event Action<int> KillCountChanged;

        public void Reset()
        {
            if (KillCount == 0)
            {
                return;
            }

            KillCount = 0;
            KillCountChanged?.Invoke(0);
        }

        private void HandleEnemyDied(EnemyHealth enemy)
        {
            KillCount++;
            KillCountChanged?.Invoke(KillCount);
        }
    }
}
