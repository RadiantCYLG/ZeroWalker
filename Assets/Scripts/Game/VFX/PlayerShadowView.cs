using UnityEngine;
using ZeroWalker.Framework.Content;

namespace ZeroWalker.VFX
{
    /// <summary>
    /// 玩家脚底阴影：读取 Content/data/effects.json 的 playerShadow 参数，
    /// 把颜色与缩放应用到自身的 SpriteRenderer。阴影挂在 Player 根节点下（Visual 之外），
    /// 因此玩家左右翻转与八向位移时都贴着脚底。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class PlayerShadowView : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer shadow;

        private void Awake()
        {
            if (shadow == null) shadow = GetComponent<SpriteRenderer>();
        }

        private void Start()
        {
            if (shadow == null) return;

            var tuning = ContentLoader.Current.effects.playerShadow;
            shadow.color = tuning.color.ToColor();
            shadow.transform.localScale = tuning.scale.ToVector3();
        }
    }
}
