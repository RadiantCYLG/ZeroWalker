using UnityEngine;

namespace ZeroWalker.Enemies
{
    /// <summary>
    /// 敌人减速期间的闪电特效视图（只做表现）：订阅 EnemyAgent.SlowChanged / Reused 与 EnemyHealth.Died，
    /// 减速生效时从 EnemySlowVfxPool 借出闪电预制体挂在敌人根节点下循环播放；
    /// 减速到期、敌人死亡或对象池回收时立即归还并失活。重复命中只刷新减速，不会叠出第二份闪电。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemySlowVfxView : MonoBehaviour
    {
        // 闪电始终绘制在敌人最高排序渲染器之上；这是渲染层级偏移，不是可调玩法数值。
        private const int VfxSortingOffset = 1;

        [Tooltip("减速期间显示在敌人身上的闪电特效预制体；留空则不显示")]
        [SerializeField] private GameObject slowVfxPrefab;

        private EnemyAgent _enemy;
        private EnemyHealth _health;
        private GameObject _activeVfx;
        private Animator _activeAnimator;

        /// <summary>当前是否有闪电特效挂在敌人身上。</summary>
        public bool HasActiveVfx => _activeVfx != null;

        private void Awake()
        {
            _enemy = GetComponent<EnemyAgent>();
            _health = GetComponent<EnemyHealth>();
        }

        private void Start()
        {
            SyncWithSlow();
        }

        private void OnEnable()
        {
            if (_enemy != null)
            {
                _enemy.SlowChanged += HandleSlowChanged;
                _enemy.Reused += HandleReused;
            }

            if (_health != null)
                _health.Died += HandleDied;
        }

        private void OnDisable()
        {
            if (_enemy != null)
            {
                _enemy.SlowChanged -= HandleSlowChanged;
                _enemy.Reused -= HandleReused;
            }

            if (_health != null)
                _health.Died -= HandleDied;

            Hide();
        }

        private void Update()
        {
            if (_activeAnimator == null)
                return;

            var state = _activeAnimator.GetCurrentAnimatorStateInfo(0);
            if (state.fullPathHash == 0 || state.normalizedTime < 1f)
                return;

            // 预制体动画只播一次且短于默认减速时长；这里循环重播，保证整个减速期都有闪电。
            _activeAnimator.Play(state.fullPathHash, 0, 0f);
        }

        private void HandleSlowChanged()
        {
            SyncWithSlow();
        }

        private void HandleReused()
        {
            Hide();
        }

        private void HandleDied()
        {
            Hide();
        }

        private void SyncWithSlow()
        {
            if (_enemy != null && _enemy.IsSlowed)
                Show();
            else
                Hide();
        }

        private void Show()
        {
            if (_activeVfx != null || slowVfxPrefab == null)
                return;

            // 池租出的特效在挂到敌人之前先取敌人排序，避免把特效自己的渲染器算进去。
            var hasOwnerSorting = TryGetOwnerSorting(out var ownerLayerId, out var ownerOrder);
            _activeVfx = EnemySlowVfxPool.Rent(slowVfxPrefab, transform);
            if (_activeVfx == null)
                return;

            if (hasOwnerSorting)
                ApplySortingInFrontOfOwner(_activeVfx, ownerLayerId, ownerOrder);

            _activeAnimator = _activeVfx.GetComponentInChildren<Animator>(true);
        }

        /// <summary>取敌人当前启用的渲染器里最高的排序层与 sortingOrder。</summary>
        private bool TryGetOwnerSorting(out int layerId, out int sortingOrder)
        {
            layerId = 0;
            sortingOrder = int.MinValue;
            if (_enemy == null)
                return false;

            var renderers = _enemy.GetComponentsInChildren<Renderer>(false);
            var found = false;
            var bestLayerValue = int.MinValue;
            for (var i = 0; i < renderers.Length; i++)
            {
                var renderer = renderers[i];
                if (renderer == null) continue;
                var layerValue = SortingLayer.GetLayerValueFromID(renderer.sortingLayerID);
                if (found && (layerValue < bestLayerValue ||
                    (layerValue == bestLayerValue && renderer.sortingOrder <= sortingOrder)))
                    continue;

                sortingOrder = renderer.sortingOrder;
                layerId = renderer.sortingLayerID;
                bestLayerValue = layerValue;
                found = true;
            }

            return found;
        }

        /// <summary>把特效的所有子渲染器放到与敌人同一个排序层，并抬高一级 sortingOrder。</summary>
        private static void ApplySortingInFrontOfOwner(GameObject vfx, int layerId, int ownerOrder)
        {
            var renderers = vfx.GetComponentsInChildren<Renderer>(true);
            for (var i = 0; i < renderers.Length; i++)
            {
                var renderer = renderers[i];
                if (renderer == null) continue;
                renderer.sortingLayerID = layerId;
                renderer.sortingOrder = ownerOrder + VfxSortingOffset;
            }
        }

        private void Hide()
        {
            _activeAnimator = null;
            if (_activeVfx == null)
                return;

            EnemySlowVfxPool.Return(_activeVfx);
            _activeVfx = null;
        }
    }
}
