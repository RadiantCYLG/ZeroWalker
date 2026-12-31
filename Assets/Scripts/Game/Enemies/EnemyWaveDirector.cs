using System.Collections.Generic;
using UnityEngine;
using ZeroWalker.Core.Model;
using ZeroWalker.Framework.Content;
using ZeroWalker.Player;
using ZeroWalker.World;

namespace ZeroWalker.Enemies
{
    /// <summary>
    /// 区域刷怪导演：把整张地图横向等分为 spawn.json 配置的若干区域。
    /// 开局时，initialEnemyRegions 列表里的区域各刷一波初始敌人；
    /// 其余区域在玩家进入并连续停留达到 enterDelay 后，在该区域内随机位置刷一波敌人
    /// （近战 meleeMin~meleeMax 名、远程 rangedMin~rangedMax 名）。
    /// 每个区域一局只刷一次：无论初始敌人还是进区域触发，刷新过的区域再次经过都不会再刷。
    /// 除 followUpExcludedRegions 里的区域（默认第 1 区）外，每个区域的第一波被全部消灭后，
    /// 隔 nextWaveDelay 在玩家当时所在区域追加 followUpWaveCount 波；被排除区域里的波次清空后不再排追加倒计时；
    /// 追加波只落在当前相机画面窗口内、离玩家不超过 followUpSpawnRadius 的当前区域内，保证玩家能看到刷新；
    /// 每清空一波独立排一个倒计时，追加的最后一波清完后不再继续。
    /// 敌人预制体按 assets.json 登记的路径动态加载；刷怪走 EnemyPool 对象池，
    /// 死亡动画播完的敌人回收到池里失活，下一波优先复用并重置状态，避免反复 Instantiate 造成卡顿。
    /// 挂在场景的 Enemies 物体上，刷出的敌人作为它的子物体。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemyWaveDirector : MonoBehaviour
    {
        private const int MaxPlacementAttempts = 32;

        private readonly List<Vector2> _wavePoints = new List<Vector2>();
        private readonly List<Wave> _waves = new List<Wave>();
        private readonly List<PendingWave> _pendingWaves = new List<PendingWave>();

        private GameObject _meleePrefab;
        private GameObject _rangedPrefab;
        private EnemyPool _pool;
        private float[] _regionMinX;
        private float[] _regionMaxX;
        private bool[] _regionSpawned;
        private Bounds _bounds;
        private PlayerController _player;
        private bool _ready;
        private int _currentRegion = -1;
        private float _dwell;
        private int _waveCount;
        private int _spawnedEnemies;

        private sealed class Wave
        {
            public readonly List<EnemyHealth> Enemies = new List<EnemyHealth>();
            public int Region;
            public int FollowUpsRemaining;
        }

        private sealed class PendingWave
        {
            public float Remaining;
            public int FallbackRegion;
            public int FollowUpsRemaining;
        }

        /// <summary>地图被分成的区域数量（内容表没加载成功时为 0）。</summary>
        public int RegionCount => _regionMinX != null ? _regionMinX.Length : 0;

        /// <summary>玩家当前所在区域下标；不在活动范围内为 -1。</summary>
        public int CurrentRegion => _currentRegion;

        /// <summary>当前这次进入已经连续停留的时间（秒）。</summary>
        public float DwellTime => _dwell;

        /// <summary>本局已经刷出的波次数（含开局各区域的初始波次）。</summary>
        public int WaveCount => _waveCount;

        /// <summary>本局已经刷出的敌人数。</summary>
        public int SpawnedEnemies => _spawnedEnemies;

        /// <summary>还没被清空的波次数（含第一波和追加波）。</summary>
        public int ActiveWaveCount => _waves.Count;

        /// <summary>正在等待间隔倒计时、还没刷出的追加波次数。</summary>
        public int PendingWaveCount => _pendingWaves.Count;

        /// <summary>对象池里当前可复用的失活敌人数。</summary>
        public int PooledEnemies => _pool != null ? _pool.AvailableCount : 0;

        /// <summary>对象池实际创建过的敌人实例总数（含正在使用与池中的）。</summary>
        public int CreatedEnemies => _pool != null ? _pool.CreatedCount : 0;

        private void Start()
        {
            var arena = FindObjectOfType<ArenaBounds>();
            _player = FindObjectOfType<PlayerController>();

            if (arena == null || _player == null)
            {
                Debug.LogError("[EnemyWave] 场景里缺少 ArenaBounds 或 PlayerController，区域刷怪不会运行。");
                enabled = false;
                return;
            }

            if (!arena.TryGetBounds(out _bounds))
            {
                Debug.LogError("[EnemyWave] ArenaBounds 没有可用的背景块（名字以 BG 开头），区域刷怪不会运行。");
                enabled = false;
                return;
            }

            var content = ContentLoader.Current;
            var count = Mathf.Max(1, content.spawn.regionCount);
            _regionMinX = new float[count];
            _regionMaxX = new float[count];
            _regionSpawned = new bool[count];

            var width = _bounds.size.x / count;
            for (var i = 0; i < count; i++)
            {
                _regionMinX[i] = _bounds.min.x + width * i;
                _regionMaxX[i] = i == count - 1 ? _bounds.max.x : _bounds.min.x + width * (i + 1);
            }

            _meleePrefab = ContentLoader.LoadPrefab(content.assets.meleeEnemy.prefab);
            _rangedPrefab = ContentLoader.LoadPrefab(content.assets.rangedEnemy.prefab);
            if (_meleePrefab == null && _rangedPrefab == null)
            {
                Debug.LogError("[EnemyWave] 两种敌人的预制体都加载失败，区域刷怪不会运行。");
                enabled = false;
                return;
            }

            _pool = new EnemyPool(transform);
            _ready = true;

            var initialRegions = content.spawn.initialEnemyRegions;
            for (var i = 0; i < count; i++)
            {
                if (initialRegions == null || !initialRegions.Contains(i))
                    continue;

                _regionSpawned[i] = true;
                SpawnWave(i, content.spawn, content.spawn.followUpWaveCount, aroundPlayer: false);
            }
        }

        private void Update()
        {
            if (!_ready)
                return;

            var tuning = ContentLoader.Current.spawn;

            // 先结算已有倒计时，再检查本帧刚清空的波次：新排的倒计时从下一帧开始走
            UpdateEnterSpawn(tuning);
            UpdatePendingWaves(tuning);
            UpdateClearedWaves(tuning);
        }

        private void UpdateEnterSpawn(SpawnTuning tuning)
        {
            var region = RegionAt(_player.transform.position.x);

            if (region != _currentRegion)
            {
                _currentRegion = region;
                _dwell = 0f;
                return;
            }

            if (_currentRegion < 0 || _regionSpawned[_currentRegion])
                return;

            _dwell += Time.deltaTime;
            if (_dwell < tuning.enterDelay)
                return;

            _regionSpawned[_currentRegion] = true;
            SpawnWave(_currentRegion, tuning, tuning.followUpWaveCount, aroundPlayer: false);
        }

        private void UpdatePendingWaves(SpawnTuning tuning)
        {
            for (var i = _pendingWaves.Count - 1; i >= 0; i--)
            {
                var pending = _pendingWaves[i];
                pending.Remaining -= Time.deltaTime;
                if (pending.Remaining > 0f)
                    continue;

                _pendingWaves.RemoveAt(i);
                SpawnWave(ResolvePlayerRegion(pending.FallbackRegion), tuning, pending.FollowUpsRemaining, aroundPlayer: true);
            }
        }

        private void UpdateClearedWaves(SpawnTuning tuning)
        {
            for (var i = _waves.Count - 1; i >= 0; i--)
            {
                var wave = _waves[i];
                if (!IsCleared(wave))
                    continue;

                _waves.RemoveAt(i);
                if (wave.FollowUpsRemaining <= 0 || IsFollowUpExcluded(wave.Region, tuning))
                    continue;

                _pendingWaves.Add(new PendingWave
                {
                    Remaining = tuning.nextWaveDelay,
                    FallbackRegion = wave.Region,
                    FollowUpsRemaining = wave.FollowUpsRemaining - 1
                });
            }
        }

        /// <summary>清空这些区域里的波次后不再排追加倒计时（默认第 1 区，即下标 0）。</summary>
        private static bool IsFollowUpExcluded(int region, SpawnTuning tuning)
        {
            return tuning.followUpExcludedRegions != null
                && tuning.followUpExcludedRegions.Contains(region);
        }

        private static bool IsCleared(Wave wave)
        {
            for (var i = 0; i < wave.Enemies.Count; i++)
            {
                var enemy = wave.Enemies[i];
                if (enemy != null && !enemy.IsDead)
                    return false;
            }

            return true;
        }

        /// <summary>追加波刷新时取玩家当前所在区域；玩家不在活动范围内时退回清场波次原来所在的区域。</summary>
        private int ResolvePlayerRegion(int fallbackRegion)
        {
            if (_player != null)
            {
                var region = RegionAt(_player.transform.position.x);
                if (region >= 0)
                    return region;
            }

            return fallbackRegion;
        }

        /// <summary>把世界 x 映射到区域下标；不在活动范围内时返回 -1。</summary>
        public int RegionAt(float worldX)
        {
            if (_regionMinX == null || worldX < _bounds.min.x || worldX > _bounds.max.x)
                return -1;

            for (var i = 0; i < _regionMinX.Length; i++)
            {
                if (worldX <= _regionMaxX[i])
                    return i;
            }

            return _regionMinX.Length - 1;
        }

        private void SpawnWave(int region, SpawnTuning tuning, int followUpsRemaining, bool aroundPlayer)
        {
            _wavePoints.Clear();
            _waveCount++;

            var wave = new Wave
            {
                Region = region,
                FollowUpsRemaining = followUpsRemaining
            };

            // 追加波要保证落在相机画面内：这一帧只算一次画面矩形，整波共用
            Rect viewRect = default;
            var restrictToView = aroundPlayer && TryGetVisibleRect(tuning, out viewRect);

            var meleeCount = Random.Range(tuning.meleeMin, tuning.meleeMax + 1);
            var rangedCount = Random.Range(tuning.rangedMin, tuning.rangedMax + 1);

            for (var i = 0; i < meleeCount; i++)
                SpawnOne(_meleePrefab, region, tuning, wave.Enemies, aroundPlayer, restrictToView, viewRect);

            for (var i = 0; i < rangedCount; i++)
                SpawnOne(_rangedPrefab, region, tuning, wave.Enemies, aroundPlayer, restrictToView, viewRect);

            // 一个敌人都没刷出来的波次不算“待清空”，否则会立刻触发下一波倒计时
            if (wave.Enemies.Count > 0)
                _waves.Add(wave);
        }

        private void SpawnOne(
            GameObject prefab,
            int region,
            SpawnTuning tuning,
            List<EnemyHealth> enemies,
            bool aroundPlayer,
            bool restrictToView,
            Rect viewRect)
        {
            if (prefab == null)
                return;

            if (!TryPickPoint(region, tuning, aroundPlayer, restrictToView, viewRect, out var point))
                return;

            _wavePoints.Add(point);
            var position = new Vector3(point.x, point.y, transform.position.z);
            var enemy = _pool.Rent(prefab, position);
            if (enemy == null)
                return;

            var health = enemy.GetComponent<EnemyHealth>();
            if (health != null)
                enemies.Add(health);
            _spawnedEnemies++;
        }

        /// <summary>
        /// 在当前区域与活动范围的交集里随机取一个落点：
        /// 先保证离玩家够远，再尽量满足同一波敌人之间的最小间距。
        /// 追加波（aroundPlayer）还要限制在相机画面窗口内、离玩家不超过 followUpSpawnRadius。
        /// </summary>
        private bool TryPickPoint(
            int region,
            SpawnTuning tuning,
            bool aroundPlayer,
            bool restrictToView,
            Rect viewRect,
            out Vector2 point)
        {
            var rect = PaddedRegionRect(region, tuning);

            if (restrictToView)
            {
                var visible = Intersect(rect, viewRect);
                if (visible.width > 0f && visible.height > 0f)
                {
                    rect = visible;
                }
                else
                {
                    // 边距把可见部分挤没了（极端配置）：优先保证画面限制，去掉边距再和画面求交
                    var rawRegion = Rect.MinMaxRect(_regionMinX[region], _bounds.min.y, _regionMaxX[region], _bounds.max.y);
                    visible = Intersect(rawRegion, viewRect);
                    if (visible.width > 0f && visible.height > 0f)
                        rect = visible;
                    // 画面完全没覆盖到玩家区域时，退回区域落点，至少保证还会刷怪
                }
            }

            var playerPosition = (Vector2)_player.transform.position;
            var safeRadiusSqr = tuning.playerSafeRadius * tuning.playerSafeRadius;
            var maxRadiusSqr = aroundPlayer && tuning.followUpSpawnRadius > 0f
                ? tuning.followUpSpawnRadius * tuning.followUpSpawnRadius
                : 0f;
            var spacingSqr = tuning.minSpawnSpacing * tuning.minSpawnSpacing;

            // 所有随机点都不满足时退回当前可刷范围的中心，至少保证数量稳定
            point = rect.center;
            var hasFallback = false;
            var fallback = point;

            for (var attempt = 0; attempt < MaxPlacementAttempts; attempt++)
            {
                var candidate = new Vector2(Random.Range(rect.xMin, rect.xMax), Random.Range(rect.yMin, rect.yMax));
                var distanceSqr = (candidate - playerPosition).sqrMagnitude;
                if (safeRadiusSqr > 0f && distanceSqr < safeRadiusSqr)
                    continue;
                if (maxRadiusSqr > 0f && distanceSqr > maxRadiusSqr)
                    continue;

                if (!hasFallback)
                {
                    hasFallback = true;
                    fallback = candidate;
                }

                if (IsTooCloseToWavePoint(candidate, spacingSqr))
                    continue;

                point = candidate;
                return true;
            }

            if (hasFallback)
            {
                point = fallback;
            }
            else if (TryFindFallbackInRect(rect, playerPosition, safeRadiusSqr, maxRadiusSqr, out var deterministic))
            {
                point = deterministic;
            }

            return true;
        }

        /// <summary>区域加上落点边距后的矩形；边距大于区域尺寸时退到区域中心。</summary>
        private Rect PaddedRegionRect(int region, SpawnTuning tuning)
        {
            var minX = _regionMinX[region] + tuning.spawnPaddingX;
            var maxX = _regionMaxX[region] - tuning.spawnPaddingX;
            if (minX > maxX)
            {
                var centerX = (_regionMinX[region] + _regionMaxX[region]) * 0.5f;
                minX = centerX;
                maxX = centerX;
            }

            var minY = _bounds.min.y + tuning.spawnPaddingY;
            var maxY = _bounds.max.y - tuning.spawnPaddingY;
            if (minY > maxY)
            {
                var centerY = _bounds.center.y;
                minY = centerY;
                maxY = centerY;
            }

            return Rect.MinMaxRect(minX, minY, maxX, maxY);
        }

        private static Rect Intersect(Rect a, Rect b)
        {
            var minX = Mathf.Max(a.xMin, b.xMin);
            var maxX = Mathf.Min(a.xMax, b.xMax);
            var minY = Mathf.Max(a.yMin, b.yMin);
            var maxY = Mathf.Min(a.yMax, b.yMax);
            if (minX >= maxX || minY >= maxY)
                return new Rect(0f, 0f, 0f, 0f);

            return Rect.MinMaxRect(minX, minY, maxX, maxY);
        }

        /// <summary>没有随机候选满足硬约束时，在可刷范围里按 3×3 网格找一个满足安全距离/最大半径的点。</summary>
        private static bool TryFindFallbackInRect(
            Rect rect,
            Vector2 playerPosition,
            float safeRadiusSqr,
            float maxRadiusSqr,
            out Vector2 point)
        {
            for (var yi = 0; yi <= 2; yi++)
            {
                for (var xi = 0; xi <= 2; xi++)
                {
                    point = new Vector2(
                        Mathf.Lerp(rect.xMin, rect.xMax, xi * 0.5f),
                        Mathf.Lerp(rect.yMin, rect.yMax, yi * 0.5f));
                    var distanceSqr = (point - playerPosition).sqrMagnitude;
                    if (safeRadiusSqr > 0f && distanceSqr < safeRadiusSqr)
                        continue;
                    if (maxRadiusSqr > 0f && distanceSqr > maxRadiusSqr)
                        continue;

                    return true;
                }
            }

            point = rect.center;
            return false;
        }

        /// <summary>取当前相机可见的世界矩形（左右上下各缩 viewportPaddingX/Y）；找不到可用相机时返回 false。</summary>
        private bool TryGetVisibleRect(SpawnTuning tuning, out Rect rect)
        {
            rect = default;
            var camera = Camera.main;
            if (camera == null)
                camera = FindObjectOfType<Camera>();
            if (camera == null)
            {
                Debug.LogWarning("[EnemyWave] 找不到可用相机，追加波无法限制在画面窗口内，将按玩家周围与区域刷新。");
                return false;
            }

            var depth = transform.position.z - camera.transform.position.z;
            var cornerA = camera.ViewportToWorldPoint(new Vector3(0f, 0f, depth));
            var cornerB = camera.ViewportToWorldPoint(new Vector3(1f, 1f, depth));
            var rawMinX = Mathf.Min(cornerA.x, cornerB.x);
            var rawMaxX = Mathf.Max(cornerA.x, cornerB.x);
            var rawMinY = Mathf.Min(cornerA.y, cornerB.y);
            var rawMaxY = Mathf.Max(cornerA.y, cornerB.y);

            var minX = rawMinX + tuning.viewportPaddingX;
            var maxX = rawMaxX - tuning.viewportPaddingX;
            var minY = rawMinY + tuning.viewportPaddingY;
            var maxY = rawMaxY - tuning.viewportPaddingY;

            // 边距比画面还大时忽略边距，至少保留完整的可见画面
            if (minX >= maxX || minY >= maxY)
            {
                minX = rawMinX;
                maxX = rawMaxX;
                minY = rawMinY;
                maxY = rawMaxY;
            }

            if (minX >= maxX || minY >= maxY)
                return false;

            rect = Rect.MinMaxRect(minX, minY, maxX, maxY);
            return true;
        }

        private bool IsTooCloseToWavePoint(Vector2 candidate, float spacingSqr)
        {
            if (spacingSqr <= 0f)
                return false;

            for (var i = 0; i < _wavePoints.Count; i++)
            {
                if ((_wavePoints[i] - candidate).sqrMagnitude < spacingSqr)
                    return true;
            }

            return false;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private void OnDrawGizmosSelected()
        {
            var arena = FindObjectOfType<ArenaBounds>();
            if (arena == null || !arena.TryGetBounds(out var bounds))
                return;

            var count = Mathf.Max(1, ContentLoader.Current.spawn.regionCount);
            var width = bounds.size.x / count;
            Gizmos.color = new Color(0.3f, 0.85f, 1f, 0.85f);

            for (var i = 0; i < count; i++)
            {
                var minX = bounds.min.x + width * i;
                var maxX = i == count - 1 ? bounds.max.x : minX + width;
                var center = new Vector3((minX + maxX) * 0.5f, bounds.center.y, 0f);
                Gizmos.DrawWireCube(center, new Vector3(maxX - minX, bounds.size.y, 0f));
            }
        }
#endif
    }
}
