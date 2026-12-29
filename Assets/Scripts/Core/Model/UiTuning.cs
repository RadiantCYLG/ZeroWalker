using System.Collections.Generic;

namespace ZeroWalker.Core.Model
{
    /// <summary>
    /// 屏幕 UI 的尺寸与过渡时间。对应 Content/data/ui.json。
    /// 只放「尺寸/间距/时长」这类可调数，颜色与图片在编辑器里配。
    /// </summary>
    public sealed class UiTuning
    {
        /// <summary>瞄准准星外圈圆环的直径（像素，按 Canvas 参考分辨率）。</summary>
        public float aimRingSize = 64f;

        /// <summary>准星中心圆点的直径（像素）。</summary>
        public float aimDotSize = 6f;

        /// <summary>面板显示/隐藏的淡入淡出时长（秒，0 表示立即切换）。</summary>
        public float panelFadeDuration = 0.15f;

        /// <summary>战斗 HUD 血量条的分段数。</summary>
        public int hudHealthSegments = 3;

        /// <summary>生成 HUD 预制体时每段血量条的宽度初值（像素）；之后以预制体为准。</summary>
        public float hudHealthSegmentWidth = 160f;

        /// <summary>战斗 HUD 每段血量条的高度（像素）。</summary>
        public float hudHealthSegmentHeight = 26f;

        /// <summary>生成 HUD 预制体时相邻血量段之间的间隙初值（像素）；之后以预制体为准。</summary>
        public float hudHealthSegmentGap = 6f;

        /// <summary>战斗 HUD 冲刺气力条的宽度（像素）。</summary>
        public float hudStaminaBarWidth = 492f;

        /// <summary>战斗 HUD 冲刺气力条的高度（像素）。</summary>
        public float hudStaminaBarHeight = 14f;

        /// <summary>击杀图标/计数显示后，多久没有新击杀就开始淡出（秒）。</summary>
        public float hudKillHoldDuration = 2f;

        /// <summary>击杀图标每次击杀时放大的峰值倍数（1 表示不放大）。</summary>
        public float hudKillIconPunchScale = 1.25f;

        /// <summary>击杀图标放大到峰值所用时长（秒）。</summary>
        public float hudKillIconPunchUpDuration = 0.08f;

        /// <summary>击杀图标从峰值恢复到原大小所用时长（秒）。</summary>
        public float hudKillIconPunchDownDuration = 0.12f;

        public void Validate(List<string> problems)
        {
            if (aimRingSize <= 0f) problems.Add("ui.aimRingSize 必须大于 0");
            if (aimDotSize <= 0f) problems.Add("ui.aimDotSize 必须大于 0");
            if (aimDotSize > aimRingSize) problems.Add("ui.aimDotSize 不能大于 ui.aimRingSize");

            if (panelFadeDuration < 0f) problems.Add("ui.panelFadeDuration 不能为负数");
            if (hudHealthSegments < 1) problems.Add("ui.hudHealthSegments 至少为 1");

            if (hudHealthSegmentWidth <= 0f) problems.Add("ui.hudHealthSegmentWidth 必须大于 0");
            if (hudHealthSegmentHeight <= 0f) problems.Add("ui.hudHealthSegmentHeight 必须大于 0");
            if (hudHealthSegmentGap < 0f) problems.Add("ui.hudHealthSegmentGap 不能为负数");

            if (hudStaminaBarWidth <= 0f) problems.Add("ui.hudStaminaBarWidth 必须大于 0");
            if (hudStaminaBarHeight <= 0f) problems.Add("ui.hudStaminaBarHeight 必须大于 0");
            if (hudKillHoldDuration < 0f) problems.Add("ui.hudKillHoldDuration 不能为负数");
            if (hudKillIconPunchScale < 1f) problems.Add("ui.hudKillIconPunchScale 不能小于 1");
            if (hudKillIconPunchUpDuration < 0f) problems.Add("ui.hudKillIconPunchUpDuration 不能为负数");
            if (hudKillIconPunchDownDuration < 0f) problems.Add("ui.hudKillIconPunchDownDuration 不能为负数");
        }
    }
}
