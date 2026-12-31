using System.Collections.Generic;

namespace ZeroWalker.Core.Model
{
    /// <summary>
    /// 区域刷怪规则。对应 Content/data/spawn.json。
    /// 把整张地图横向等分成若干区域：部分区域开局就有敌人，其余区域在玩家进入并连续停留够久后刷一波；
    /// 每个区域一局只刷一次，刷新过的区域再次经过不会重复刷。
    /// 除 followUpExcludedRegions 里的区域外，每个区域的第一波被清空后，
    /// 隔 nextWaveDelay 在玩家当时所在区域追加 followUpWaveCount 波；
    /// 追加波刷在玩家周围（距玩家不超过 followUpSpawnRadius）且保证落在相机画面窗口内。
    /// 默认 followUpExcludedRegions = [0]：第 1 区的第一波清空后不再追加敌人。
    /// </summary>
    public sealed class SpawnTuning
    {
        /// <summary>整张地图横向等分成多少个区域（至少 1 个）。</summary>
        public int regionCount = 4;

        /// <summary>
        /// 开局就存在敌人的区域下标（0 开始，从左到右）。
        /// 默认 [1, 3]：第 2、4 区开局各刷一波初始敌人；
        /// 未列入的区域（默认第 1、3 区）由玩家进入并连续停留够久后触发。
        /// 空列表表示开局没有初始敌人。
        /// </summary>
        public List<int> initialEnemyRegions = new List<int> { 1, 3 };

        /// <summary>
        /// 清空后不再追加后续波次的区域下标（0 开始，从左到右）。
        /// 默认 [0]：第 1 区的第一波清空后不再排追加倒计时；
        /// 空列表表示所有区域都按 followUpWaveCount 追加。
        /// </summary>
        public List<int> followUpExcludedRegions = new List<int> { 0 };

        /// <summary>进入一个区域后需要连续停留多久才触发一波（秒）。</summary>
        public float enterDelay = 0.6f;

        /// <summary>一波敌人被全部消灭后，隔多久在玩家当时所在区域刷下一波（秒）。</summary>
        public float nextWaveDelay = 1.5f;

        /// <summary>除 followUpExcludedRegions 外，每个区域的第一波被消灭后最多再追加多少波（0 表示第一波清完就结束）。</summary>
        public int followUpWaveCount = 2;

        /// <summary>追加波的刷怪点距玩家的最大距离（世界单位，0 表示不限制；第一波不受此限制）。</summary>
        public float followUpSpawnRadius = 5f;

        /// <summary>追加波的刷怪点离相机画面左右边缘的最小距离（世界单位，0 表示可以贴边）。</summary>
        public float viewportPaddingX = 0.8f;

        /// <summary>追加波的刷怪点离相机画面上下边缘的最小距离（世界单位，0 表示可以贴边）。</summary>
        public float viewportPaddingY = 1f;

        /// <summary>一波里的近战敌人数量下限。</summary>
        public int meleeMin = 2;

        /// <summary>一波里的近战敌人数量上限（含）。</summary>
        public int meleeMax = 3;

        /// <summary>一波里的远程敌人数量下限。</summary>
        public int rangedMin = 1;

        /// <summary>一波里的远程敌人数量上限（含）。</summary>
        public int rangedMax = 2;

        /// <summary>刷怪点离所在区域左右边界的最小距离（世界单位）。</summary>
        public float spawnPaddingX = 0.5f;

        /// <summary>刷怪点离活动范围上下边界的最小距离（世界单位）。</summary>
        public float spawnPaddingY = 0.3f;

        /// <summary>同一波内两个刷怪点之间的最小距离（世界单位），0 表示不要求。</summary>
        public float minSpawnSpacing = 1.5f;

        /// <summary>刷怪点与玩家的最小距离（世界单位），0 表示不要求。</summary>
        public float playerSafeRadius = 1.5f;

        public void Validate(List<string> problems)
        {
            if (regionCount < 1) problems.Add("spawn.regionCount 必须至少为 1");
            if (initialEnemyRegions == null)
            {
                problems.Add("spawn.initialEnemyRegions 不能为空，没有初始敌人请填 []");
            }
            else
            {
                var seen = new HashSet<int>();
                for (var i = 0; i < initialEnemyRegions.Count; i++)
                {
                    var region = initialEnemyRegions[i];
                    if (region < 0 || region >= regionCount)
                        problems.Add("spawn.initialEnemyRegions 里的区域下标无效：" + region + "（需要在 0 到 regionCount-1 之间）");
                    else if (!seen.Add(region))
                        problems.Add("spawn.initialEnemyRegions 里的区域下标重复：" + region);
                }
            }
            if (followUpExcludedRegions == null)
            {
                problems.Add("spawn.followUpExcludedRegions 不能为空，所有区域都追加请填 []");
            }
            else
            {
                var seen = new HashSet<int>();
                for (var i = 0; i < followUpExcludedRegions.Count; i++)
                {
                    var region = followUpExcludedRegions[i];
                    if (region < 0 || region >= regionCount)
                        problems.Add("spawn.followUpExcludedRegions 里的区域下标无效：" + region + "（需要在 0 到 regionCount-1 之间）");
                    else if (!seen.Add(region))
                        problems.Add("spawn.followUpExcludedRegions 里的区域下标重复：" + region);
                }
            }
            if (enterDelay < 0f) problems.Add("spawn.enterDelay 不能为负数");
            if (nextWaveDelay < 0f) problems.Add("spawn.nextWaveDelay 不能为负数");
            if (followUpWaveCount < 0) problems.Add("spawn.followUpWaveCount 不能为负数");
            if (followUpSpawnRadius < 0f) problems.Add("spawn.followUpSpawnRadius 不能为负数");
            else if (followUpSpawnRadius > 0f && followUpSpawnRadius < playerSafeRadius)
                problems.Add("spawn.followUpSpawnRadius 为 0 表示不限制；大于 0 时不能小于 playerSafeRadius");
            if (viewportPaddingX < 0f) problems.Add("spawn.viewportPaddingX 不能为负数");
            if (viewportPaddingY < 0f) problems.Add("spawn.viewportPaddingY 不能为负数");
            if (meleeMin < 0) problems.Add("spawn.meleeMin 不能为负数");
            if (meleeMax < meleeMin) problems.Add("spawn.meleeMax 不能小于 meleeMin");
            if (rangedMin < 0) problems.Add("spawn.rangedMin 不能为负数");
            if (rangedMax < rangedMin) problems.Add("spawn.rangedMax 不能小于 rangedMin");
            if (spawnPaddingX < 0f) problems.Add("spawn.spawnPaddingX 不能为负数");
            if (spawnPaddingY < 0f) problems.Add("spawn.spawnPaddingY 不能为负数");
            if (minSpawnSpacing < 0f) problems.Add("spawn.minSpawnSpacing 不能为负数");
            if (playerSafeRadius < 0f) problems.Add("spawn.playerSafeRadius 不能为负数");
        }
    }
}
