using System;
using DG.Tweening;
using UnityEngine;
using ZeroWalker.Framework.Content;

namespace ZeroWalker.UI
{
    /// <summary>
    /// 所有面板的基类：只负责根节点 CanvasGroup 的淡入淡出与交互开关。
    /// 生命周期由 UI_Manager 驱动：Init 只执行一次，之后每次显示都会走 ShowMe。
    /// </summary>
    public abstract class BasePanel : MonoBehaviour
    {
        private CanvasGroup _canvasGroup;
        private Tween _fadeTween;

        /// <summary>由 UI_Manager 调用，保证 Init 只执行一次。</summary>
        public void InitPanel()
        {
            if (_canvasGroup != null)
            {
                return;
            }

            _canvasGroup = GetComponent<CanvasGroup>();
            if (_canvasGroup == null)
            {
                Debug.LogError("[UI] " + name + " 根节点缺少 CanvasGroup，淡入淡出不可用。");
            }

            Init();
        }

        /// <summary>一次性初始化：绑定控件、注册事件。子类覆写时不需要调用 base。</summary>
        protected virtual void Init()
        {
        }

        /// <summary>显示并刷新数据。子类必须先调用 base.ShowMe() 再刷新自己的显示。</summary>
        public virtual void ShowMe()
        {
            gameObject.SetActive(true);
            KillFade();

            var group = ResolveCanvasGroup();
            if (group == null)
            {
                return;
            }

            group.interactable = true;
            group.blocksRaycasts = true;

            var duration = ContentLoader.Current.ui.panelFadeDuration;
            if (duration <= 0f || group.alpha >= 1f)
            {
                group.alpha = 1f;
                return;
            }

            _fadeTween = DOTween.To(
                    () => group.alpha,
                    value => group.alpha = value,
                    1f,
                    duration)
                .SetUpdate(true)
                .OnComplete(() => _fadeTween = null);
        }

        /// <summary>隐藏并在淡出结束后回调。只由 UI_Manager 调用，回调只会执行一次。</summary>
        public void HideMe(Action onComplete)
        {
            var group = ResolveCanvasGroup();
            KillFade();

            if (group != null)
            {
                group.interactable = false;
                group.blocksRaycasts = false;
            }

            var duration = group != null ? ContentLoader.Current.ui.panelFadeDuration : 0f;
            if (group == null || duration <= 0f)
            {
                if (group != null)
                {
                    group.alpha = 0f;
                }

                onComplete?.Invoke();
                return;
            }

            _fadeTween = DOTween.To(
                    () => group.alpha,
                    value => group.alpha = value,
                    0f,
                    duration)
                .SetUpdate(true)
                .OnComplete(() =>
                {
                    _fadeTween = null;
                    onComplete?.Invoke();
                });
        }

        protected virtual void OnDestroy()
        {
            KillFade();
        }

        private CanvasGroup ResolveCanvasGroup()
        {
            if (_canvasGroup == null)
            {
                _canvasGroup = GetComponent<CanvasGroup>();
            }

            return _canvasGroup;
        }

        private void KillFade()
        {
            if (_fadeTween != null && _fadeTween.IsActive())
            {
                _fadeTween.Kill(false);
            }

            _fadeTween = null;
        }
    }
}
