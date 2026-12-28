using System.Collections.Generic;
using UnityEngine;
using ZeroWalker.Enemies;

namespace ZeroWalker.UI
{
    /// <summary>
    /// 敌人头顶迷你血条层：只读查询 <see cref="EnemyHealth"/>，敌人被玩家子弹命中掉血后显示，
    /// 血量归零或对象失活时回收血条；血条对象由本面板池化复用。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemyHealthBarPanel : BasePanel
    {
        [SerializeField] private RectTransform barRoot;
        [SerializeField] private EnemyHealthBarItem barTemplate;

        private readonly Dictionary<EnemyHealth, TrackedBar> _tracked = new Dictionary<EnemyHealth, TrackedBar>();
        private readonly Stack<EnemyHealthBarItem> _pool = new Stack<EnemyHealthBarItem>();
        private readonly List<EnemyHealth> _stale = new List<EnemyHealth>();

        private Canvas _canvas;
        private Camera _worldCamera;

        private sealed class TrackedBar
        {
            public EnemyHealthBarItem Item;
            public float HeadOffsetY;
            public int MaxHealth;
        }

        protected override void Init()
        {
            _canvas = GetComponentInParent<Canvas>();
            _worldCamera = Camera.main;

            if (barRoot == null || barTemplate == null)
            {
                Debug.LogError("[UI] " + name + " 缺少 barRoot 或 barTemplate 引用，敌人血条不可用。");
            }
        }

        private void LateUpdate()
        {
            if (barRoot == null || barTemplate == null)
            {
                return;
            }

            PruneBars();
            CreateMissingBars();
            PlaceBars();
        }

        private void PruneBars()
        {
            _stale.Clear();

            foreach (var pair in _tracked)
            {
                var enemy = pair.Key;
                if (enemy == null || !enemy.isActiveAndEnabled || enemy.IsDead || !enemy.WasHitByPlayerBullet ||
                    enemy.Current <= 0 || enemy.Current >= pair.Value.MaxHealth)
                {
                    _stale.Add(enemy);
                    continue;
                }

                pair.Value.Item.SetFill((float)enemy.Current / pair.Value.MaxHealth);
            }

            for (var i = 0; i < _stale.Count; i++)
            {
                Release(_stale[i]);
            }
        }

        private void CreateMissingBars()
        {
            var enemies = EnemyHealth.ActiveEnemies;
            for (var i = 0; i < enemies.Count; i++)
            {
                var enemy = enemies[i];
                if (enemy == null || _tracked.ContainsKey(enemy) || enemy.IsDead || !enemy.WasHitByPlayerBullet)
                {
                    continue;
                }

                var maxHealth = enemy.Max;
                var current = enemy.Current;
                if (maxHealth <= 0 || current <= 0 || current >= maxHealth)
                {
                    continue;
                }

                var item = Rent();
                item.SetFill((float)current / maxHealth);

                _tracked.Add(enemy, new TrackedBar
                {
                    Item = item,
                    HeadOffsetY = MeasureHeadOffset(enemy),
                    MaxHealth = maxHealth
                });
            }
        }

        private void PlaceBars()
        {
            if (_tracked.Count == 0)
            {
                return;
            }

            if (_worldCamera == null)
            {
                _worldCamera = Camera.main;
            }

            if (_worldCamera == null)
            {
                HideAllBars();
                return;
            }

            var canvasCamera = _canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? _canvas.worldCamera
                : null;

            foreach (var pair in _tracked)
            {
                var enemy = pair.Key;
                var bar = pair.Value;
                var worldAnchor = enemy.transform.position + Vector3.up * bar.HeadOffsetY;
                var screenPoint = _worldCamera.WorldToScreenPoint(worldAnchor);
                var onScreen = screenPoint.z > 0f
                    && screenPoint.x >= 0f && screenPoint.x <= Screen.width
                    && screenPoint.y >= 0f && screenPoint.y <= Screen.height;

                if (!onScreen || !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                        barRoot, screenPoint, canvasCamera, out var localPoint))
                {
                    bar.Item.SetVisible(false);
                    continue;
                }

                bar.Item.SetPosition(localPoint);
                bar.Item.SetVisible(true);
            }
        }

        private void HideAllBars()
        {
            foreach (var pair in _tracked)
            {
                pair.Value.Item.SetVisible(false);
            }
        }

        private EnemyHealthBarItem Rent()
        {
            var item = _pool.Count > 0 ? _pool.Pop() : Instantiate(barTemplate, barRoot);
            item.transform.SetParent(barRoot, false);
            item.SetVisible(true);
            return item;
        }

        private void Release(EnemyHealth enemy)
        {
            if (!_tracked.TryGetValue(enemy, out var bar))
            {
                return;
            }

            _tracked.Remove(enemy);
            if (bar.Item == null)
            {
                return;
            }

            bar.Item.SetVisible(false);
            _pool.Push(bar.Item);
        }

        /// <summary>
        /// 血条在首次受击时按当前画面中角色的渲染包围盒顶部定位，并缓存相对脚底的偏移，
        /// 避免动画导致血条逐帧上下跳动。
        /// </summary>
        private static float MeasureHeadOffset(EnemyHealth enemy)
        {
            var origin = enemy.transform.position;
            var top = origin.y;

            var renderers = enemy.GetComponentsInChildren<Renderer>();
            for (var i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null)
                {
                    top = Mathf.Max(top, renderers[i].bounds.max.y);
                }
            }

            if (top <= origin.y)
            {
                var colliders = enemy.GetComponentsInChildren<Collider2D>();
                for (var i = 0; i < colliders.Length; i++)
                {
                    if (colliders[i] != null)
                    {
                        top = Mathf.Max(top, colliders[i].bounds.max.y);
                    }
                }
            }

            return Mathf.Max(0f, top - origin.y);
        }
    }
}
