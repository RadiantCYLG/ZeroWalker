using UnityEngine;
using UnityEngine.UI;

namespace ZeroWalker.UI
{
    /// <summary>
    /// 单个敌人头顶迷你血条。由 <see cref="EnemyHealthBarPanel"/> 创建、刷新和回收，
    /// 自身不查询敌人数据。
    /// </summary>
    public sealed class EnemyHealthBarItem : MonoBehaviour
    {
        [SerializeField] private Image fillImage;

        /// <summary>血条根节点的矩形，用于定位到敌人头顶。</summary>
        public RectTransform RectTransform
        {
            get { return (RectTransform)transform; }
        }

        /// <summary>设置血量填充比例。</summary>
        public void SetFill(float normalized)
        {
            if (fillImage != null)
            {
                fillImage.fillAmount = Mathf.Clamp01(normalized);
            }
        }

        /// <summary>设置屏幕空间锚点位置。</summary>
        public void SetPosition(Vector2 anchoredPosition)
        {
            RectTransform.anchoredPosition = anchoredPosition;
        }

        /// <summary>显隐血条；隐藏后仍留在面板对象池中。</summary>
        public void SetVisible(bool visible)
        {
            if (gameObject.activeSelf != visible)
            {
                gameObject.SetActive(visible);
            }
        }
    }
}
