using UnityEngine;

namespace ZeroWalker.UI
{
    /// <summary>
    /// 场景入口脚本：在 Canvas 与 UI_Manager 就绪后打开战斗 HUD 与敌人头顶血条层。
    /// 面板只通过 UI_Manager 创建，场景里不预摆面板实例。
    /// </summary>
    [DisallowMultipleComponent]
    public class GameHudBootstrap : MonoBehaviour
    {
        private void Start()
        {
            if (UI_Manager.Instance == null)
            {
                Debug.LogError("[UI] 场景缺少 UI_Manager，无法显示战斗 HUD。");
                return;
            }

            UI_Manager.Instance.ShowPanel<GameHudPanel>();
            UI_Manager.Instance.ShowPanel<EnemyHealthBarPanel>();
        }
    }
}
