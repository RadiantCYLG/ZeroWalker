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

            _activeVfx = EnemySlowVfxPool.Rent(slowVfxPrefab, transform);
            if (_activeVfx == null)
                return;

            _activeAnimator = _activeVfx.GetComponentInChildren<Animator>(true);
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
