using System.Collections.Generic;

namespace ZeroWalker.Core.Model
{
    /// <summary>
    /// 区域刷怪规则。对应 Content/data/spawn.json。
    /// 把整张地图横向等分成若干区域，玩家进入某个区域并连续停留够久后刷一波敌人。
    /// </summary>
    public sealed class SpawnTuning
    {
        /// <summary>整张地图横向等分成多少个区域（至少 1 个）。</summary>
        public int regionCount = 4;

        /// <summary>进入一个区域后需要连续停留多久才触发一波（秒）。</summary>
        public float enterDelay = 0.6f;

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
            if (enterDelay < 0f) problems.Add("spawn.enterDelay 不能为负数");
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
