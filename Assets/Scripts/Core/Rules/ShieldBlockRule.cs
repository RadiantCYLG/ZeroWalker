using System;

namespace ZeroWalker.Core.Rules
{
    /// <summary>
    /// 2 技能护罩的阻挡规则：计算敌人碰撞盒的推出量，供近战与远程敌人在护罩期间逐帧挤出与沿边滑动使用。
    /// 纯几何，不依赖 UnityEngine，可单独测试。
    /// 护罩圆的半径与圆心高度来自 player.json，与 PlayerShieldView 的画面共用同一组值。
    /// </summary>
    public static class ShieldBlockRule
    {
        /// <summary>
        /// 计算把轴对齐盒子完全推到圆外所需的最小平移量（把平移量加到盒心/敌人根节点上即可）。
        /// 盒与圆本来就不相交（相切也算不相交）时输出 (0, 0)。
        /// </summary>
        public static void ResolveBoxOutsideCircle(
            float circleX, float circleY, float radius,
            float boxCenterX, float boxCenterY, float halfWidth, float halfHeight,
            out float pushX, out float pushY)
        {
            pushX = 0f;
            pushY = 0f;

            if (radius <= 0f)
            {
                return;
            }

            var halfW = halfWidth < 0f ? 0f : halfWidth;
            var halfH = halfHeight < 0f ? 0f : halfHeight;

            var minX = boxCenterX - halfW;
            var maxX = boxCenterX + halfW;
            var minY = boxCenterY - halfH;
            var maxY = boxCenterY + halfH;

            // 圆心在盒内：把盒整体推到圆的某一侧，取四个方向里平移量最小的那个
            if (circleX >= minX && circleX <= maxX && circleY >= minY && circleY <= maxY)
            {
                var left = (circleX - radius) - maxX;
                var right = (circleX + radius) - minX;
                var down = (circleY - radius) - maxY;
                var up = (circleY + radius) - minY;

                var absLeft = left < 0f ? -left : left;
                var absRight = right < 0f ? -right : right;
                var absDown = down < 0f ? -down : down;
                var absUp = up < 0f ? -up : up;

                if (absLeft <= absRight && absLeft <= absDown && absLeft <= absUp)
                {
                    pushX = left;
                }
                else if (absRight <= absDown && absRight <= absUp)
                {
                    pushX = right;
                }
                else if (absDown <= absUp)
                {
                    pushY = down;
                }
                else
                {
                    pushY = up;
                }

                return;
            }

            // 圆心在盒外：找盒上离圆心最近的点，沿「圆心 → 最近点」方向把盒推出圆外
            var nearestX = circleX < minX ? minX : (circleX > maxX ? maxX : circleX);
            var nearestY = circleY < minY ? minY : (circleY > maxY ? maxY : circleY);
            var dx = nearestX - circleX;
            var dy = nearestY - circleY;
            var distance = (float)Math.Sqrt(dx * dx + dy * dy);

            if (distance >= radius)
            {
                return;
            }

            var push = radius - distance;
            if (distance <= 0.000001f)
            {
                // 圆心恰好贴在盒边上：按最近的面水平推出去，避免除以 0
                pushX = (boxCenterX >= circleX ? 1f : -1f) * push;
                return;
            }

            pushX = dx / distance * push;
            pushY = dy / distance * push;
        }
    }
}
