using System;
using System.Collections.Generic;
using UnityEngine;
using ZeroWalker.Framework.Content;

namespace ZeroWalker.UI
{
    /// <summary>
    /// 面板对象的唯一入口：负责加载、缓存、显示、隐藏和销毁面板。
    /// 只认识 Canvas 和 BasePanel，不引用任何业务管理器。
    /// </summary>
    [DisallowMultipleComponent]
    public class UI_Manager : MonoBehaviour
    {
        public static UI_Manager Instance { get; private set; }

        private readonly Dictionary<Type, BasePanel> _panels = new Dictionary<Type, BasePanel>();
        private readonly HashSet<Type> _hiding = new HashSet<Type>();
        private Canvas _canvas;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogError("[UI] 场景里存在多个 UI_Manager，保留第一个并销毁重复对象。");
                Destroy(gameObject);
                return;
            }

            Instance = this;
            _canvas = GetComponent<Canvas>();
            if (_canvas == null)
            {
                _canvas = GetComponentInParent<Canvas>();
            }

            if (_canvas == null)
            {
                Debug.LogError("[UI] UI_Manager 所在对象没有 Canvas，无法显示面板。");
            }

            DontDestroyOnLoad(gameObject);
        }

        /// <summary>没有则按类名加载 Resources/UI/&lt;T&gt; 并缓存，然后每次显示都刷新。</summary>
        public T ShowPanel<T>() where T : BasePanel
        {
            var type = typeof(T);
            if (_canvas == null)
            {
                Debug.LogError("[UI] 没有绑定 Canvas，无法显示 " + type.Name);
                return null;
            }

            if (!_panels.TryGetValue(type, out var panel) || panel == null)
            {
                panel = CreatePanel<T>(type);
                if (panel == null)
                {
                    return null;
                }

                _panels[type] = panel;
                panel.InitPanel();
            }

            // 如果之前正处在淡出过程中，ShowMe 会杀掉淡出动画；这里同步撤销"正在隐藏"标记。
            _hiding.Remove(type);
            panel.transform.SetAsLastSibling();
            panel.ShowMe();
            return (T)panel;
        }

        /// <summary>淡出后销毁并移除缓存；useFade 为 false 时立即隐藏销毁。</summary>
        public void HidePanel<T>(bool useFade = true) where T : BasePanel
        {
            var type = typeof(T);
            if (!_panels.TryGetValue(type, out var panel) || panel == null)
            {
                _panels.Remove(type);
                _hiding.Remove(type);
                return;
            }

            if (!useFade)
            {
                panel.HideMe(null);
                _panels.Remove(type);
                _hiding.Remove(type);
                Destroy(panel.gameObject);
                return;
            }

            if (!_hiding.Add(type))
            {
                return;
            }

            panel.HideMe(() =>
            {
                _hiding.Remove(type);
                _panels.Remove(type);
                if (panel != null)
                {
                    Destroy(panel.gameObject);
                }
            });
        }

        /// <summary>只查询缓存，不创建面板。</summary>
        public T GetPanel<T>() where T : BasePanel
        {
            return _panels.TryGetValue(typeof(T), out var panel) ? panel as T : null;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private T CreatePanel<T>(Type type) where T : BasePanel
        {
            var prefab = ContentLoader.LoadPanelPrefab(type.Name);
            if (prefab == null)
            {
                return null;
            }

            var instance = Instantiate(prefab);
            instance.transform.SetParent(_canvas.transform, false);

            var panel = instance.GetComponent<T>();
            if (panel == null)
            {
                Debug.LogError("[UI] " + type.Name + ".prefab 根节点没有挂 " + type.Name + " 组件。");
                Destroy(instance);
                return null;
            }

            return panel;
        }
    }
}
