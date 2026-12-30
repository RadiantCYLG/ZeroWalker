# 战斗 HUD（UGUI）

> 本文只写**已经做出来的东西**：左下角战斗 HUD（生命、冲刺体力、Q/F 技能冷却遮罩、击杀图标与计数）与敌人头顶迷你血条长什么样、数据从哪来、为什么这样拆。
> 数值在 `Assets/Resources/Content/data/player.json` / `ui.json`，文案在 `Assets/Resources/Content/i18n/ui.csv`。
> 角色控制见 [玩家角色控制.md](玩家角色控制.md)，敌人受击与开火见 [敌人AI.md](敌人AI.md)。

## 1. 现在有什么

HUD 固定在画面左下角，分两行，背后有一块只向左侧保留可读性的暗色渐隐底板：

- **生命体征**：`生命体征` 标题 + 三段白色斜切血条 + `当前/上限` 数值（开局 `300/300`）。每段表示 100 点生命值，是独立的 `Image`；当前生命值不够一整段时该段从左向右部分填充，不是整段直接熄灭。
- **冲刺体力**：`冲刺体力` 标题 + 淡黄色斜切气力条。满体力表示可以冲刺；触发冲刺时立刻清空，随后在冲刺冷却时长内线性回满。
- **Q / F 技能冷却遮罩**：Q/F 图标下方各有一个遮罩 `Image`，节点名 `Skill01_Mask` / `Skill02_Mask`。可用时遮罩不覆盖图标（`fillAmount = 0`，图标显示预制体上的淡黄色原图）；释放技能时遮罩立即铺满（`1`），随后在对应冷却时长内线性回落到 `0`，图标重新完全露出。Q 技能冷却默认 6 秒，F 技能冷却默认 12 秒。
- **击杀反馈**：`Kill_Icon`（击杀图标）与 `KillNum`（击杀计数文本，内容为 `ui.csv` 的 `hud_kill_prefix` + 当前次数，即 `x0`/`x1`/`x2` …）默认完全透明（alpha = 0）。玩家击杀敌人时，两者从 alpha 0 淡入到 1 并显示当前累计击杀数；`hudKillHoldDuration`（默认 2 秒）内没有新的击杀则淡出回完全透明；期间再次击杀会刷新 2 秒计时并累加数字；击杀数在进入场景/重新 Play 时从 0 开始，在当前场景中累计。每次击杀时 `Kill_Icon` 还会从预制体原缩放短暂放大到 `hudKillIconPunchScale` 倍（默认 1.25），再按两段时长迅速恢复原大小；只缩放图标，`KillNum` 只参与淡入淡出。
- 整个 HUD 不接鼠标（控件 `raycastTarget = false`）；面板第一次打开时按 `panelFadeDuration` 淡入。
- 视觉参考用户提供截图的暗色科幻风格（`生命体征` / `冲刺体力` 标签、白色分段条、淡黄长条），只做左下角 HUD，不复制截图里的作战波次、小地图等元素。
- **敌人头顶血条**：是另一个屏幕面板 `EnemyHealthBarPanel`，不是左下角 HUD 的子物体；敌人受到伤害掉血后出现在对应敌人头顶，填充色 `#DB6D32`，填充量 = 当前血量 / 最大血量，血量归零即隐藏；详见第 6 节。

默认布局（1920×1080 参考分辨率）：每段 `160×26`、段间 `6`，三段总宽 `492`，与气力条 `492×14` 等长；面板距左 `64` / 距下 `48`；标题字号 18、血值字号 26。以上尺寸、位置、颜色和字号都保存在 `GameHudPanel.prefab` 中，`ui.json` 的 HUD 字段只是生成菜单的初始值；生成后直接改预制体即生效。Q/F 技能区的 Q 图标、F 图标、两个按键提示、两个遮罩，以及击杀区的 `Kill_Icon` / `KillNum` 也是用户在预制体里手工布局的，位置、大小、图标、字号与颜色同样以预制体为准。

## 2. 怎么搭出来的

### 生成菜单

菜单 **`ZeroWalker/生成战斗 HUD（UGUI）`**（`Assets/Editor/GameHudSetup.cs`）：

1. 生成（已存在则复用）`Assets/ArtRes/UI/HudHealthSegment.png`、`HudStaminaSegment.png`、`HudBackdrop.png`；
2. 生成（已存在则复用）`Assets/ArtRes/Fonts/SourceHanSansCN-Bold.otf`（SIL OFL，许可证在同目录的 `SourceHanSansCN-OFL.txt`）；
3. 按 `ui.json` 的当前值作为初始布局生成（重建并覆盖）`Assets/Resources/UI/GameHudPanel.prefab`，并填好 `GameHudPanel` 上的所有引用；**注意：生成器不包含也不绑定 Q/F 技能图标、遮罩、按键提示，以及击杀区的 `Kill_Icon` / `KillNum`**。当前 `GameHudPanel.prefab` 是手工布局并绑定了 `Skill01_Mask` / `Skill02_Mask` / `Kill_Icon` / `KillNum` 的，重跑菜单会覆盖整个预制体、清空这些引用，非必要不要重跑；
4. 给场景 HUD Canvas 补 `GraphicRaycaster`、`UI_Manager`、`GameHudBootstrap`，缺 `EventSystem` 就补一个，然后保存场景。

预制体路径和面板类名一一对应：`UI_Manager.ShowPanel<GameHudPanel>()` 会加载 `Resources/UI/GameHudPanel.prefab`。**场景里不预摆 `GameHudPanel`**，由 Canvas 上的 `GameHudBootstrap.Start()` 在进场景后请求显示。`GameHudSetup` 只接 `UI_Manager` 和入口；HUD 的父子物体都在预制体里。

### 面板层级

```
GameHudPanel（RectTransform + CanvasGroup + GameHudPanel）
├── Backdrop              暗色渐隐底板
├── HealthLabel           生命体征
├── HealthSegments        血条分段容器
│   ├── Segment_0         暗色轨道 Image
│   │   └── Fill          白色填充 Image（Filled / Horizontal / Left）
│   ├── …
│   └── Segment_2
├── HealthValue           当前/上限
├── StaminaLabel          冲刺体力
└── StaminaBar            暗色轨道 Image
    └── Fill              淡黄色填充 Image（Filled / Horizontal / Left）

技能区（用户在预制体里手工布局，层级以预制体为准）：
├── Skill01_Icon          Q 技能图标
├── Skill01_Mask          Q 技能冷却遮罩 Image（Filled）
├── Skill01_KeyTxt        按键提示 Q
├── Skill02_Icon          F 技能图标
├── Skill02_Mask          F 技能冷却遮罩 Image（Filled）
├── Skill02_KeyTxt        按键提示 F

击杀区（用户手工布局，层级以预制体为准）：
├── Kill_Icon             击杀图标 Image
└── KillNum               击杀计数 Text（显示 x0、x1、x2 …）
```

`GameHudPanel` 组件序列化引用 `Skill01_Mask` / `Skill02_Mask` 两个遮罩 `Image`，以及击杀区的 `Kill_Icon`（`Image`）和 `KillNum`（`Text`）；Q/F 图标、按键文字和击杀图标是静态展示。遮罩用 `fillAmount` 表达「剩余冷却比例」：刚释放 = 1（遮罩盖住图标），冷却结束 = 0（图标露出）。图标本身的淡黄色是预制体里 `Skill01_Icon` / `Skill02_Icon` 的 Sprite 颜色，遮罩的灰色与填充方式也在预制体里配置。击杀图标与计数的颜色由预制体决定，运行时只做 alpha 淡入淡出，不改变 RGB。

### UGUI 框架

- `Assets/Scripts/Game/UI/UI_Manager.cs`：面板的唯一入口，只认识 Canvas 和 `BasePanel`。首次 `ShowPanel<T>()` 时按类名从 `Resources/UI` 加载预制体、挂到 Canvas 下、调用一次 `InitPanel()`；之后每次显示走 `ShowMe()`。`HidePanel<T>()` 淡出后销毁并移除缓存；`GetPanel<T>()` 只查询不创建。它挂在场景 HUD Canvas 上，并 `DontDestroyOnLoad`。
- `Assets/Scripts/Game/UI/BasePanel.cs`：所有面板的基类，只管 CanvasGroup 淡入淡出与交互开关。`Init` 只执行一次，`ShowMe` 每次显示都会执行；淡入淡出时长读 `ui.json` 的 `panelFadeDuration`。
- `Assets/Scripts/Game/UI/GameHudBootstrap.cs`：进场景后先调用 `UI_Manager.Instance.ShowPanel<GameHudPanel>()`，再打开敌人血条层 `ShowPanel<EnemyHealthBarPanel>()`；Unity 事件函数 `Start` 在 `PlayerController.Awake` 之后运行，所以面板打开时已经能读到满血。
- `Assets/Scripts/Game/UI/GameHudPanel.cs`：只负责 HUD 的控件引用（含两个技能冷却遮罩、击杀图标与计数）、显示/隐藏后的刷新，并订阅 `PlayerStatusMgr` 与 `KillCounterMgr` 事件；运行时不覆盖控件尺寸、位置或颜色，布局与样式直接使用预制体。它不直接拿 `PlayerController`。

## 3. 数据从哪来

| 显示内容 | 数据来源 | 怎么到 HUD |
| --- | --- | --- |
| 当前生命 / 生命上限 | `Core/Rules/Health`，一局状态放在 `PlayerStatusMgr` | `PlayerController.Awake` 调 `PlayerStatusMgr.ResetHealth(Tuning.maxHealth)`；敌人命中经 `IDamageable` → `PlayerController.TakeDamage` → `PlayerStatusMgr.ApplyDamage` → 广播 `HealthChanged(current, max)` → `GameHudPanel.SetHealth` |
| 生命上限 | `player.json` 的 `maxHealth`（默认 300） | `ContentLoader` → `PlayerTuning.maxHealth` |
| 气力条位置 | `DashCooldown` 冷却剩余/总时长 | `PlayerController.BeginDash` 启动冷却并调 `PlayerStatusMgr.NotifyDashStarted(duration)` → 广播 `DashStarted(duration)` → 气力立刻置 0 并开始恢复；`PlayerController.Update` 每帧调 `SetDashRecovery(remaining, duration)` 保存进度 |
| Q/F 技能冷却遮罩 | `PlayerStatusMgr` 的 `Skill1Recovery01` / `Skill2Recovery01` 与 `Skill1Started` / `Skill2Started` 事件 | `PlayerController.BeginSkill1` / `BeginSkill2` 启动 `CooldownTimer` 并调 `PlayerStatusMgr.NotifySkill1Started(duration)` / `NotifySkill2Started(duration)` → `GameHudPanel` 把对应遮罩立即置 1，再用 DoTween 在冷却时长内线性降到 0；`PlayerController.Update` 每帧把剩余/总时长写回 `PlayerStatusMgr`，`ShowMe` 重新打开时按当前进度续接 |
| 击杀图标 / 击杀计数 | `KillCounterMgr.KillCount` 与 `KillCountChanged` 事件；文本前缀来自 `ui.csv` 的 `hud_kill_prefix` | `EnemyHealth.AnyDied` → `KillCounterMgr` 累加并广播 → `GameHudPanel.HandleKillCountChanged` 把 `KillNum` 更新为 `x{count}` 并启动/续期显示；`GameHudPanel.Update` 在 `hudKillHoldDuration` 内没有新击杀后启动淡出 |
| 文案 | `ui.csv` 的 `hud_health_label` / `hud_stamina_label` | `ContentLoader.GetText(key)`（当前只取中文列，`en` 列留给以后做语言切换） |
| 血条/气力条布局与样式 | `Assets/Resources/UI/GameHudPanel.prefab`；`ui.json` 的 `hudHealth*` / `hudStamina*` 只是生成初值 | `GameHudSetup` 生成预制体时读取 `ui.json`；运行时 `GameHudPanel` 保留预制体的尺寸/位置/颜色，只刷新分段填充量；`BasePanel` 的淡入淡出时长仍读 `ui.json` 的 `panelFadeDuration` |

### 分段血条公式

设当前生命 `current`、上限 `max`、分段数 `n`（默认 3，每段 100 点血）：第 `i` 段覆盖 `[max*i/n, max*(i+1)/n)`，填充量为
`Clamp01((current - 段起点) / 段长度)`。例如 `250/300` 时三段填充为 `1, 1, 0.5`；满血三段都是 `1`，0 血三段都是 `0`。

### 冲刺气力条

- 冲刺触发（`PlayerController.BeginDash`）时气力条**立即**变为 0，不先播消耗过渡；
- 然后 `GameHudPanel` 用 DoTween 核心库的 `DOTween.To` 在冷却时长内把 `0→1` 线性补满（`Ease.Linear`），用 `Image.fillAmount` 驱动填充（不是改缩放）；
- 气力条显示的其实就是「冲刺冷却进度」：`PlayerStatusMgr.DashRecovery01 = 1 - remaining / duration`，因此不需要新增第二套计时器；
- 面板重新显示（`ShowMe`）时按 `PlayerStatusMgr.DashRecovery01` 和剩余冷却时长续接：正在冷却就继续从当前进度恢复，冷却结束或未冷却就显示满格；
- 面板销毁（`OnDestroy`）会退订事件并 `Kill` 正在跑的 tween，复用/重建时不残留旧动画。

### 技能冷却遮罩

- 1 技能（Q）和 2 技能（F）的冷却在 `PlayerController` 里分别由 `CooldownTimer` 计时；Q 由 `PlayerController.Update` 在状态 Tick 前统一用 `CanUseSkill1` 判断（Idle/Move/Attack/Dash 中均可释放，F 的 `Skill_02` 挥击期间除外），F 仍由 `PlayerIdleState` / `PlayerMoveState` 入口用 `CanUseSkill2` 判断是否可释放。冷却中按键不会进入技能状态，因此也不会触发遮罩；
- 成功释放后 `BeginSkill1` / `BeginSkill2` 才通知 `PlayerStatusMgr` 广播 `Skill1Started` / `Skill2Started`，所以「遮罩开始回落」与「技能真正释放、进入冷却」是同一个事实；Q 的贯穿激光在同一帧经 `PlayerController.FireLaser` 发出，不改变 HUD 遮罩与冷却逻辑；
- `GameHudPanel` 收到事件后把对应遮罩 `fillAmount` 立刻设为 1，用 DoTween 核心库 `DOTween.To` 在冷却时长内把 `1→0` 线性补间（`Ease.Linear`）；填充值就是剩余冷却比例；
- 面板重新显示（`ShowMe`）时按 `1 - Skill1Recovery01` / `1 - Skill2Recovery01` 和剩余冷却时长续接；
- 图标与遮罩的颜色、位置、大小，以及按键提示文字都保存在预制体里；运行时不改图标颜色，只改两个遮罩的 `fillAmount`。重跑生成菜单会清空遮罩绑定，需要重新把 `Skill01_Mask` / `Skill02_Mask` 的 Image 拖回 `GameHudPanel`。

### 击杀图标与计数

- 两个控件在 `Init` 时保存预制体上的原始颜色并把 alpha 置 0，`KillNum.text` 先填 `x0`；开局不显示；`GameHudPanel` 只序列化 `killIcon`（`Kill_Icon` 的 `Image`）与 `killNum`（`KillNum` 的 `Text`）两个引用；
- 击杀事件链：`EnemyHealth.TakeDamage` 把血量打到 0 → 先广播 `Died`，再广播 `AnyDied` → `KillCounterMgr`（纯 C# 单例，由静态 `EnemyHealth.AnyDied` 驱动，不挂场景对象）把 `KillCount` 加一并广播 `KillCountChanged` → `GameHudPanel` 更新文本为 `hud_kill_prefix + KillCount`（当前前缀是 `x`）；
- 收到计数变化且 `count > 0` 时，把「隐藏计时」清零并启动显示：用 DoTween 核心库 `DOTween.To` 在 `panelFadeDuration`（默认 0.15 秒）内把图标与计数的 alpha 从当前值补到 1（`SetUpdate(true)`）；如果新击杀发生在淡出途中，就从当前 alpha 反向补回 1 并重新开始 2 秒保持；
- 每次 `count > 0` 的事件都会单独对 `Kill_Icon` 播一次放大回弹：用 DoTween `Sequence` 的 `DOScale` 从预制体原缩放放大到 `hudKillIconPunchScale` 倍（默认 1.25，`hudKillIconPunchUpDuration` 默认 0.08 秒、`Ease.OutQuad`），再恢复到原大小（`hudKillIconPunchDownDuration` 默认 0.12 秒、`Ease.OutQuad`），`SetUpdate(true)`；连续击杀会先杀掉上一段序列并从原缩放重新开始，重置/隐藏/销毁时恢复原大小并终止序列；只缩放 `Kill_Icon`，不缩放 `KillNum`；
- `Update` 仅在完全显示或淡入阶段累计无击杀时间；达到 `hudKillHoldDuration`（默认 2 秒）后用同样的 DoTween 时长把两者 alpha 补到 0，完成后停表；淡出途中再次击杀会重新开始保持计时；
- 计数在 `PlayerController.Awake` 调 `KillCounterMgr.Reset()` 归零（同一场景重新进 Play 也会重置）；当前地图场景内的多次击杀累加，不跨场景持久化；
- 初始 alpha、目标颜色与图标/文本位置由预制体决定；`GameHudPanel.Update` 每帧只改 alpha；文本使用 `ui.csv` 的 `hud_kill_prefix`，不写死在代码里。`KillCounterMgr.Reset()` 在 `KillCount` 非 0 时归零并广播 0，HUD 收到 0 立即隐藏并停表；`Init` / `ShowMe` 也会主动重置到隐藏态。保持计时使用 `unscaledTime`，暂停时仍会推进。

### 为什么这样做

| 决定 | 理由 |
| --- | --- |
| 加 `PlayerStatusMgr`，HUD 不直接碰 `PlayerController` | HUD 只需要「当前状态 + 变化事件」，不需要知道状态机、刚体、输入；将来加别的界面（结算、调试面板）也能订阅同一份数据。这也是 skill 要求的「Data / Manager / Object 分层」 |
| 血条用 `Image.fillAmount` 分段，不整段染色 | 一段 100 点血也能看出掉了多少；参考图的视觉语言是连续分段条，纯开关式会丢掉「边缘那一段还剩多少」的信息 |
| 气力条映射 `DashCooldown` 而不是独立计时 | 冷却已经在 `PlayerController` 里跨状态计真实时间了；独立计时会跟真正的可冲刺状态漂移（例如冷却 0.7 秒、冲刺动画 0.2 秒时不能对齐） |
| 用 DoTween 核心库，不依赖 DOTween UI 模块 | 项目里的 DoTween 是预编译 DLL，没有跟随 asmdef 引用模块源码；`DOTween.To` 已能完成填充值动画，不额外引第三方源码依赖 |
| 技能遮罩由 `PlayerStatusMgr` 的 Started 事件启动、`ShowMe` 按恢复进度续接 | 遮罩是冷却进度的表现，不应另存一份计时器。事件保证「真正释放」才启动；`ShowMe` 读取唯一数据源续接，避免面板重建/隐藏期间进度不同步 |
| 技能遮罩引用放预制体（`Skill01_Mask` / `Skill02_Mask`），不通过节点名查找 | 符合 UGUI skill 的 Inspector 引用约定；技能区的图标、位置、颜色由用户手工维护，运行时不覆盖。代价是重跑 `GameHudSetup` 会重建预制体并清空引用，因此文档与菜单必须明确提醒不要随意重跑 |
| 击杀计数用独立 `KillCounterMgr`，不让 HUD 自己遍历敌人 | 计数是玩法事实，不属于某个面板；通过 `EnemyHealth.AnyDied` 单点累加，HUD 只订阅变化。场景内的敌人死亡是唯一来源，后续结算/存档也能复用同一计数 |
| 击杀反馈用 `Kill_Icon` / `KillNum` 两个序列化引用 + alpha 动画 | 图标与文本分属 Image/Text，统一淡入淡出能一起隐藏；初始/目标颜色由预制体控制，运行时只改 alpha，不覆盖美术样式。2 秒保持时长放 `ui.json`，淡入淡出复用手感面板的 `panelFadeDuration`，避免新增第二套时长。击杀图标的放大回弹复用同一计数事件，但用独立的 `Sequence` + `DOScale`，峰值倍数与两段时长放 `ui.json`，只缩放 `Kill_Icon`，不影响计数文本 |
| 击杀图标放大回弹用 DoTween `Sequence`、基准取预制体原缩放 | 先放后缩是两段连续动画，`Sequence` 比两个独立 Tween 更不容易在快速连杀时留下半途状态；每次触发前杀掉上一段并恢复原缩放，避免缩放累乘；只改 `localScale`，与 alpha 淡入淡出走不同属性，互不覆盖 |
| 击杀图标放大动画可配置且允许关闭 | `hudKillIconPunchScale` 默认 1.25，`hudKillIconPunchUpDuration` / `hudKillIconPunchDownDuration` 默认 0.08/0.12 秒，均放 `ui.json`；峰值 1 或时长为 0 等价于关闭或缩短动画，无需改代码 |
| 面板实例按类名从 `Resources/UI` 加载 | skill 约定的「类名 = 脚本名 = 预制体名」；`UI_Manager` 不持有场景引用，生成脚本只负责接线，重跑即可复现 |
| 不用 TextMeshPro | 项目没有导入 TMP Essential Resources；引入会新增依赖资源。legacy UGUI `Text` 在 Unity 2022.3 + UGUI 1.0.0 中开箱可用，配思源黑体足以呈现参考图的字形 |

## 4. 想改的时候改哪里

| 想做的事 | 改哪里 | 要注意 |
| --- | --- | --- |
| 改血量上限 | `Content/data/player.json` 的 `maxHealth` | 重进 Play 生效，HUD 会显示 `maxHealth/maxHealth` 并重新按分段显示；若要保持每段 100 点，同时按 `maxHealth / 100` 改 `ui.json` 的 `hudHealthSegments` 并重跑生成菜单重建预制体 |
| 改 HUD 尺寸、段间距、气力条尺寸 | 直接改 `Assets/Resources/UI/GameHudPanel.prefab`；要改生成初值才改 `Content/data/ui.json` 的 `hudHealthSegmentWidth/Height/Gap`、`hudStaminaBarWidth/Height` 后重跑菜单 | 直接改预制体保存后重进 Play 即生效，运行时代码不再用表覆盖；重跑生成菜单会按表重建预制体并覆盖手工修改；`panelFadeDuration` 仍由 `ui.json` 运行时读取 |
| 改血条分段数 | `Content/data/ui.json` 的 `hudHealthSegments` 后重跑菜单 `ZeroWalker/生成战斗 HUD（UGUI）` | 分段数组长度在生成预制体时确定，只改表不重建预制体不会新增/删除分段；当前默认 3 段、每段 100 点；重跑菜单会重建 `GameHudPanel.prefab` 并覆盖预制体手工修改、保存场景 |
| 改 HUD 文案 | `Content/i18n/ui.csv` 的 `hud_health_label`、`hud_stamina_label` | 中英两列都填；重进 Play 生效 |
| 改面板淡入/淡出时长 | `Content/data/ui.json` 的 `panelFadeDuration` | 重进 Play 生效 |
| 改技能图标、遮罩位置/大小/颜色/填充方式 | 直接改 `Assets/Resources/UI/GameHudPanel.prefab` 的 `Skill01_Icon` / `Skill01_Mask` / `Skill01_KeyTxt` / `Skill02_Icon` / `Skill02_Mask` / `Skill02_KeyTxt` | 不要重跑 `GameHudSetup`（会重建整个 HUD 并清空 `Skill01_Mask` / `Skill02_Mask` 引用）；遮罩必须是 `Image` 且绑定到 `GameHudPanel` 的对应字段；图标、遮罩颜色与位置全部预制体生效 |
| 改技能冷却时长或防御/护罩数值 | `Content/data/player.json` 的 `skill1Cooldown`、`skill2Cooldown`、`skill2DefenseDuration`、`skill2DefenseBonus`、`defense` | 玩家角色规则见 [玩家角色控制.md](玩家角色控制.md)；HUD 遮罩会按 `PlayerStatusMgr` 的时长自动跟随，不用改预制体；改完重进 Play 生效 |
| 改击杀反馈保持时长 | `Content/data/ui.json` 的 `hudKillHoldDuration` | 保持完整显示的时长（秒，默认 2；0 合法但意味着无新击杀时立即淡出）；淡入淡出时长仍复用 `panelFadeDuration`；改完重进 Play 生效 |
| 改击杀图标放大回弹 | `Content/data/ui.json` 的 `hudKillIconPunchScale` / `hudKillIconPunchUpDuration` / `hudKillIconPunchDownDuration` | 峰值倍数（默认 1.25；1 表示不放大）、放大到峰值的时长（默认 0.08 秒）与恢复原大小的时长（默认 0.12 秒）；只作用于 `Kill_Icon`，`KillNum` 不缩放；改完重进 Play 生效 |
| 改击杀图标/计数的位置、字号、颜色或层级 | 直接改 `Assets/Resources/UI/GameHudPanel.prefab` 的 `Kill_Icon` / `KillNum` | 图标是 `Image`、计数是 `Text`；`GameHudPanel` 上的 `killIcon` / `killNum` 必须继续指向这两个节点；不要重跑 `GameHudSetup`，否则引用清空、布局被重建 |
| 改颜色、字号、斜切造型 | 直接改 `Assets/Resources/UI/GameHudPanel.prefab`；贴图形状与生成初值才改 `Assets/Editor/GameHudSetup.cs` 的 `BuildPrefab` / `CreateText` / 贴图生成函数后重跑菜单 | 直接改预制体保存后重进 Play 即生效；改生成脚本重跑会覆盖预制体手工修改 |
| 改敌人血条尺寸、颜色或贴图示 | 直接改 `Assets/Resources/UI/EnemyHealthBarPanel.prefab`；要改生成初值才改 `Assets/Editor/EnemyHealthBarSetup.cs` 后重跑菜单 `ZeroWalker/生成敌人血条（UGUI）` | 直接改预制体保存后重进 Play 即生效；重跑菜单会覆盖手工修改；所有敌人血条共用这个预制体 |
| 改敌人血条出现条件 | `Assets/Scripts/Game/UI/EnemyHealthBarPanel.cs` 的显示判断（`IsDead` / `Current` / `Max`） | 当前按“实际掉血”判定，不区分伤害来源；子弹、近战都会触发，脚本直接 `TakeDamage` 也会触发；显示条件在面板轮询中判断 |
| 重新接 HUD | 菜单 `ZeroWalker/生成战斗 HUD（UGUI）` | 幂等；先停止 Play；会保存当前场景。贴图/字体只在缺失时生成，不会覆盖已存在的文件；会按 `ui.json` 重建 `GameHudPanel.prefab`，覆盖预制体上的手工布局/颜色/技能区/击杀区，并清空 `Skill01_Mask` / `Skill02_Mask` / `Kill_Icon` / `KillNum` 绑定，重跑后必须手工恢复 |

## 5. 已知限制

- **有死亡状态但没有重开流程**：血量归零后 HUD 停在 `0/300`、血条全空，技能冷却遮罩也随玩家冷却计时一起冻结；玩家进入 `PlayerDeadState` 并停止操控。没有受击硬直、无敌帧、失败结算界面、复活或重新开始按钮（重开需重新进入 Play/场景）。
- **分段数不是纯运行时参数**：`hudHealthSegments` 只在生成预制体时决定分段数组长度，改完要重跑菜单；尺寸、位置与颜色保存在预制体里，运行时不再用 `ui.json` 覆盖。
- **表只提供生成初值**：`ui.json` 的 HUD 尺寸是生成菜单的初始值，重跑菜单会覆盖在预制体上的手工布局；`panelFadeDuration` 仍在运行时读表，文案仍在 `ui.csv`，数据仍由 `PlayerStatusMgr` 事件驱动。
- **只有中文**：`ContentLoader.GetText` 当前固定读 `ui.csv` 的 `zh` 列，`en` 列已预留但没有切换入口。
- **单个 HUD 面板**：`UI_Manager` 会跨场景保留 HUD Canvas（`DontDestroyOnLoad`），当前游戏只有一个场景；如果以后做多场景，需要重新规划哪些 Canvas 常驻。
- **布局按 1920×1080 设计**：Canvas 使用 `ScaleWithScreenSize`、`matchWidthOrHeight = 0.5`；超宽屏/移动端刘海等安全区适配还没做。
- **技能冷却遮罩依赖手工绑定**：`GameHudPanel` 的 `Skill01_Mask` / `Skill02_Mask` 是当前预制体里的手工引用；`GameHudSetup` 不生成技能区也不绑定它们，重跑生成菜单会清空引用，运行时不会报错但遮罩不再变化，必须重新绑定。
- **击杀反馈依赖手工绑定**：`Kill_Icon` / `KillNum` 同样是当前预制体上的手工引用；`GameHudSetup` 不生成击杀区，重跑后 `killIcon` / `killNum` 会为空，HUD 不会报错但击杀图标/计数不会显示，必须手工重绑。
- **击杀计数不区分来源**：`KillCounterMgr` 订阅 `EnemyHealth.AnyDied`，任何敌人血量归零都会加一（当前敌人只会被玩家子弹或近战打死）；靶子的 `ShootableTarget` 不计入。`PlayerController.Awake` 在每次进入场景/重新 Play 时把计数归零，不做跨场景持久化。
- **HUD 只表现技能冷却**：Q/F 的释放条件、动画、冷却计时、护罩、防御与伤害结算都在玩家侧；HUD 只订阅 `PlayerStatusMgr` 的冷却开始事件并刷新遮罩。当前技能图标与遮罩颜色为预制体静态配置，不随技能状态变色。
- **敌人命中反馈只有 HUD 数字和分段变化**：玩家没有受击闪红/停顿等表现。
- **敌人头顶血条按实际掉血触发**：不区分伤害来源；当前敌人只会受到玩家子弹与近战伤害。满血被一击必杀时不显示；血量归零即隐藏并回收 item，不等死亡动画或回池。面板逐帧轮询 `EnemyHealth.ActiveEnemies`，不是事件驱动，敌人数量很大时会有额外遍历开销。
- **血条依赖主相机**：屏幕位置用 `Camera.main` 换算，敌人出屏时隐藏；当前只支持默认相机下的显示。

## 6. 敌人头顶血条（UGUI）

### 生成与层级

菜单 **`ZeroWalker/生成敌人血条（UGUI）`**（`Assets/Editor/EnemyHealthBarSetup.cs`）只重建 `Assets/Resources/UI/EnemyHealthBarPanel.prefab`，不改场景，也不重建 `GameHudPanel.prefab`。场景里不预摆血条面板；`GameHudBootstrap` 在打开战斗 HUD 之后调用 `UI_Manager.Instance.ShowPanel<EnemyHealthBarPanel>()`。

```
EnemyHealthBarPanel（RectTransform + CanvasGroup + EnemyHealthBarPanel）
└── BarRoot                   全屏容器
    └── EnemyHealthBarItem    模板（默认失活，运行时复制）
        ├── Track             暗色底槽 Image
        └── Fill              #DB6D32 填充 Image（Filled / Horizontal / Left）
```

模板尺寸 `64×12`，贴图复用 `Assets/ArtRes/UI/HudHealthSegment.png`；Track/Fill 相对模板底部上移 3px 作为视觉留白。颜色、尺寸和贴图都在预制体里，运行时只改 `Fill.fillAmount` 与 item 的位置/显隐。直接修改预制体并保存后重新进 Play 即生效；重跑生成菜单会按脚本初值覆盖预制体。

### 什么时候出现、什么时候消失

- 敌人实际掉血后：面板不依赖 `EnemyHealth.Damaged` 事件，也没有伤害来源标记；它只读 `EnemyHealth.Current`、`Max` 与 `EnemyHealth.ActiveEnemies` 判断。
- `EnemyHealthBarPanel.LateUpdate` 每帧只读遍历 `EnemyHealth.ActiveEnemies`。只对 `!IsDead && Current > 0 && Current < Max` 的敌人显示并更新血条：没有 tracked 时从池中租一个 item，挂到 `BarRoot` 下；`Fill.fillAmount = Current / Max`。未受击的敌人没有血条；脚本直接调用 `TakeDamage`、玩家子弹或玩家近战造成掉血都会触发；满血被一击必杀也不显示。
- 血条位置取敌人 `Renderer`（取不到时退回 `Collider2D`）包围盒顶部，作为相对脚底的头顶偏移在首次显示时缓存；之后随敌人 `transform.position` 与相机变换逐帧换算，避免动画让血条上下跳动。屏幕外（或没有主相机）隐藏，回到画面内恢复。
- 敌人血量归零时 `IsDead` 为真，血条立即隐藏并回收到面板自己的对象池，不等死亡动画播完，也不等敌人回池；回池后的 item 留在 `BarRoot` 下保持失活，等待下一次复用。
- 敌人对象被取消激活、销毁，或血量回到满值时，即使漏掉事件，面板在下一帧轮询时也会回收对应 item。当前已实现的伤害来源只有玩家子弹与近战；面板按掉血判定，未来若加入环境伤害，这一条件会一并触发。

### 为什么这样做

| 决定 | 理由 |
| --- | --- |
| 按实际掉血判定，不让 `EnemyHealth.Damaged` 直接驱动面板 | 用户要求“只要敌人收到来自玩家的伤害就显示血条”。当前敌人的伤害来源只有玩家子弹与近战，且都调用 `IDamageable.TakeDamage`；用 `Current < Max` 的只读轮询可同时覆盖两者，无须再维护来源标志或让 UI 订阅血量事件 |
| 用静态 `EnemyHealth.ActiveEnemies` 轮询，不逐个订阅事件 | 对象池会反复启用/失活敌人，按实例订阅要处理取消订阅与复用；面板每帧遍历当前启用的敌人，天然覆盖死亡、回池和复用，且 UI 只读数据 |
| 独立 `EnemyHealthBarPanel`，不塞进 `GameHudPanel` | 战斗 HUD 只负责玩家状态；敌人血条是另一个屏幕 UI 层，两者都经 `UI_Manager` 缓存，由 `GameHudBootstrap` 负责打开顺序 |
| 血条 item 由面板池化，模板常驻 | 多敌人连续受击时避免反复 `Instantiate`/`Destroy`；模板失活常驻，item 只在需要时创建并反复复用 |
| 血条尺寸、颜色放在预制体里 | 遵循 skill 的“控件引用走 Inspector、表现样式留在预制体”；运行时只更新填充比例与位置，和 `GameHudPanel` 的布局策略一致 |
