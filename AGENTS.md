# ZeroWalker — 项目说明书

> 任何 AI 或人都先读这份文件，再动代码。改动完必须让下面的「验证命令」全部通过。
> 这里只放**规则和入口**；玩法细节见 `Documents/`，决策理由见 `Documents/拍板记录.md`。

## 一句话游戏

一款 2D 横版冒险闯关游戏：玩家操控折纸风格的枪手 Blitz，在一幅固定的桥面全景里八向走位（A/D 左右、W/S 纵深）、冲刺，用连射与近战清掉关卡里的目标。

- 引擎/语言：Unity 2022.3.62f3c1 / C#（Spine 骨骼动画、LitJson、Input System Package）
- 目标平台：Windows PC + Android
- 设计起点：[`Documents/concept.md`](Documents/concept.md)

## 目录地图

仓库根就是 Unity 工程根。Unity 强制 `Assets/`、`Packages/`、`ProjectSettings/` 必须在工程根，所以技术内容直接落在 `Assets/`。

| 路径 | 是什么 |
| --- | --- |
| `AGENTS.md` / `CLAUDE.md` | 本说明书。CLAUDE.md 只有一行 `@AGENTS.md`，勿改 |
| `Documents/` | 设计真相：概念、拍板记录、截图。写「是什么、为什么」，不写实现细节 |
| `Documents/AI开发游戏规范.md` | 团队开发规范原文（要求），会随进展更新。冲突时以它为准，差异记进拍板记录 |
| `Documents/concept.md` | 设计起点：已确认 / 建议待试玩 / 待决定 三栏 |
| `Documents/拍板记录.md` | 决策定稿处：带日期的三栏记录，本文件只留入口 |
| `Documents/GamePlay/` | 玩法专题说明：已实现的能力、怎么实现、为什么这么设计 |
| `Documents/Screenshots/` | 运行截图，文档引用 |
| `Assets/Scripts/Core/` | 纯 C# 逻辑层：数值 DTO（`Model/`）+ 规则（`Rules/`）+ 敌人 AI（`Ai/`）。**不引用 UnityEngine** |
| `Assets/Scripts/Core/Ai/` | 敌人状态机：`MeleeEnemyBrain`（巡逻/追击/前摇/扑击/硬直）、`RangedEnemyBrain`（扫描/瞄准/开火/冷却），只吃 `EnemySenses` 吐 `EnemyIntent` |
| `Assets/Scripts/Framework/` | 自控底座：内容加载（`ContentLoader` 数值表、`PlayerControlsLoader` 输入动作资产）、存档、LitJson。可引用引擎 |
| `Assets/Scripts/Game/` | 对象/控制层：MonoBehaviour、状态机、表现。`Player/`、`Combat/`、`Camera/`、`VFX/`、`World/`、`Enemies/`、`UI/` |
| `Assets/Scripts/Game/Combat/` | 战斗对象：`Bullet`（子弹发射/寿命/命中，结束时广播 `Finished`；支持普通/特殊与 1 技能贯穿激光 `LaunchLaser`，激光按 `ISlowable` 减速路径上的敌人）、`BulletPool`（玩家子弹对象池：按预制体维护 `Queue<Bullet>` 失活队列，`Rent` 优先复用并 `ResetForReuse`，队列为空才实例化，`Return` 失活入队）、`ISlowable`（可被减速目标接口，`EnemyAgent` 实现）、`KillCounterMgr`（订阅 `EnemyHealth.AnyDied` 累加当前场景击杀计数并广播变化，供 HUD 击杀反馈显示）、`BulletSide`/`GameTags`/`IDamageable` 等战斗接口与标签 |
| `Assets/Scripts/Game/Player/` | 玩家对象与控制：`PlayerController`（目标/状态机/输入/开火/受伤/技能冷却/防御与护罩计时/死亡切换；`UpdateAimPose()` 在每次输入轮询后统一驱动准星出现时的身体朝向与枪口姿态）、`PlayerStatusMgr`（一局内的玩家血量与 `IsDead`、冲刺进度、技能冷却与防御状态，向 HUD 与护罩视图广播事件）、`States/` 七个状态（含 `PlayerSkill1State`，释放时调用 `FireLaser` 发射贯穿激光；含 `PlayerDeadState`，血量归零后停止操控并单次播放 `Die`）、`PlayerInputReader`（`ResetInput()` 在死亡时清空输入快照并关闭瞄准） |
| `Assets/Scripts/Game/VFX/` | 表现组件：`PlayerShieldView`（订阅 `PlayerStatusMgr.CounterDefenseChanged`，程序化生成浅蓝色球型护罩并包裹玩家；护罩半径与圆心高度读 `player.json` 的 `skill2ShieldRadius` / `skill2ShieldCenterY`，与近战/远程敌人的护罩挤出、阻挡判定共用同一组值） |
| `Assets/Scripts/Game/Enemies/` | 敌人落地实现：`EnemyAgent` 基类（接刚体/朝向/复活门控/对象池复用重置、玩家死亡后脱战重置；缓存身体碰撞盒，护罩期间对近战与远程敌人统一做逐帧平滑挤出与沿边滑动）、`MeleeEnemy`（巡逻/追击/扑击）、`RangedEnemy`（定点瞄准/连发）、`EnemyHealth`（实现 `IDamageable`，静态 `ActiveEnemies` 维护当前启用的敌人血量供 UI 只读查询）、`MeleeEnemyView` / `RangedEnemyView`（订阅事件播 Spine 动画、受击闪色、死亡后通知回池）、`EnemyPool`（按预制体维护失活敌人队列，`Rent` 优先复用并重置状态、队列为空才实例化，`Return` 失活入队）、`EnemySlowVfxView`（订阅 `SlowChanged`/`Reused`/`EnemyHealth.Died`，减速期间显示/循环播放 `Bullet_Q_VFX` 闪电（显示时设为敌人排序层并排在敌人最高 rendering order 之前））、`EnemySlowVfxPool`（失活队列复用闪电特效，`Rent` 优先复用并重置 Animator，`Return` 失活入队）、`EnemyWaveDirector`（开局给部分区域预刷初始敌人，玩家进入其余区域停留刷第一波；每个区域第一波一局只刷一次；`followUpExcludedRegions` 里的区域（默认第 1 区）清空后不追加，其余区域第一波清空后隔 1.5 秒在玩家当时所在区域追加一波，最多追加 2 波；追加波刷在玩家周围且保证落在当前相机画面窗口内；经 `EnemyPool` + `ContentLoader.LoadPrefab` 动态加载敌人） |
| `Assets/Scripts/Game/World/` | 场地规则：`ArenaBounds`（横向取所有背景块的并集、纵向按 `arena.json` 比例，夹玩家） |
| `Assets/Scripts/Game/UI/` | 屏幕 UI：`UI_Manager`（唯一面板入口，按类名从 `Resources/UI` 加载并缓存）、`BasePanel`（面板生命周期与淡入淡出）、`GameHudPanel`（左下角战斗 HUD：分段生命、冲刺气力条、Q/F 技能冷却遮罩与击杀图标/计数）、`EnemyHealthBarPanel`（全屏敌人血条层，只轮询实际掉血且仍存活的敌人，经 `UI_Manager` 打开；内部池化 `EnemyHealthBarItem`）、`EnemyHealthBarItem`（单个迷你血条：填充 Image + 头顶定位/进出屏显隐，普通组件非面板）、`GameHudBootstrap`（进场景后依次显示 HUD 与敌人血条层）、`AimReticleView`（按瞄准键切换准星显隐，开启时把圆环准星贴到鼠标位置） |
| `Assets/Editor/` | 编辑器工具，不打包：`FlatMoveSetup`（平面走位所需的刚体/碰撞体/区域引用）、`EnemySetup`（重建近战与远程 Spine 敌人预制体到 `Assets/Resources/Prefabs/Enemies/`，清掉场景里预摆的敌人并确保 `Enemies` 挂 `EnemyWaveDirector`）、`EnemyTagSetup`（给靶子打 `Enemy` 标签）、`AimReticleSetup`（生成 UGUI 准星与画布）、`GameHudSetup`（菜单 `ZeroWalker/生成战斗 HUD（UGUI）`：生成 `Assets/Resources/UI/GameHudPanel.prefab`，并给 HUD Canvas 接 `UI_Manager`/`GameHudBootstrap` 与 EventSystem；会按 `ui.json` 初值重建整个 HUD 预制体，当前 `GameHudPanel.prefab` 已手工布局并绑定技能遮罩与击杀 UI，非必要不要重跑，重跑后须重新绑定 `Skill01_Mask`/`Skill02_Mask` 及 `Kill_Icon`/`KillNum`）、`EnemyHealthBarSetup`（菜单 `ZeroWalker/生成敌人血条（UGUI）`：生成 `Assets/Resources/UI/EnemyHealthBarPanel.prefab`，只重建血条预制体，不改场景与 HUD 预制体） |
| `Assets/Scripts/*/ZeroWalker.*.asmdef` | 程序集边界。跨层引用必须显式声明 |
| `Assets/Resources/Content/data/*.json` | **所有可调数值**。改手感只改这里。`assets.json` 是资源 key 登记表（动画名含敌人 `revive`、枪口骨骼、瞄准时转动哪根骨骼、两种敌人预制体相对 `Assets/Resources` 的路径）；`arena.json` 是可行走的纵向范围（相对单块背景图高的比例；横向就是地图宽度，不在这里）；`enemies.json` 是两种敌人的数值（`melee.damage` 默认 20，是近战每次扑击命中玩家的原始伤害；`ranged.damage` 默认 40，是远程每发子弹命中玩家的原始伤害；两者均受玩家防御力减免）；`spawn.json` 是区域划分与波次刷怪规则（区域数、开局就存在敌人的区域下标列表、清空后不再追加波次的区域下标列表、进入区域后的停留时间、清空一波后追加下一波的间隔、每个区域第一波之后最多追加几波、每波近战/远程数量范围、随机落点的边距/间距/玩家安全半径、追加波距玩家最大半径与距画面边缘的缩进）；`player.json` 是玩家移动、冲刺、生命、技能、防御、近战与瞄准数值（`maxHealth` 为血量上限，默认 300；`defense` 是基础防御力，默认 10；`skill1Cooldown` / `skill2Cooldown` 是 1/2 技能冷却，`skill2DefenseDuration` / `skill2DefenseBonus` 是护罩持续时间与额外防御，`skill2ShieldRadius` / `skill2ShieldCenterY` 是护罩可见半径（默认 1.3 米，范围 0.1–20）与圆心相对玩家根节点的高度偏移（默认 0.9 米，范围 -10–10），护罩画面与近战/远程敌人的挤出、阻挡判定共用这组值，`skill2ShieldPushSpeed` 是敌人被挤出护罩的速度（米/秒，默认 3，范围 0.1–20），逐物理帧最多移动 速度×帧时长、不会瞬移，最坏约 0.54 秒离开，不受敌人减速影响；`limitAimAngle` / `aimMaxAngle` 控制射击角度开关与上限；`aimFacingDeadzone` 是准星靠近玩家中心轴线时优先朝右的死区半宽，默认 0.25）；`ui.json` 是屏幕 UI 参数（准星外圈与中心点直径、HUD 分段数与生成 HUD 预制体时的血条/气力条尺寸初值）、面板淡入淡出时长（`panelFadeDuration`）与击杀图标/计数保持时长（`hudKillHoldDuration`，默认 2 秒）以及击杀图标放大回弹的峰值倍数与两段时长（`hudKillIconPunchScale` 默认 1.25、`hudKillIconPunchUpDuration` 默认 0.08 秒、`hudKillIconPunchDownDuration` 默认 0.12 秒），HUD 生成后的布局与颜色以 `GameHudPanel.prefab` 为准；`input.json` 是键位（`skill1` 是 1 技能键、`melee` 是 2 技能键，运行时覆盖 Input Actions 的绑定）；`animation.json` 里 `moveTimeScale` 是玩家移动动画倍率、`meleeMoveTimeScale` 是近战敌人移动（Run）动画倍率、`rangedVerticalAimAngle` 是远程敌人攻击动画判定为上方/下方的扇形半角、`skill1MaxDuration` 是 1 技能 `Skill_01` 动画的最长播放时间（秒，默认 0.5；原动画更长时等比加速，播完立刻恢复行动） |
| `Assets/Resources/Content/Input/` | 输入动作定义：`PlayerControls.inputactions`（`Move`/`Attack`/`Aim`/`Dash`/`Melee`/`Skill1`/`Pointer` 七个动作，Move 是 2D 复合键、Dash 有两条绑定）。具体键位不写在这里，由 `input.json` 覆盖 |
| `Assets/Resources/Content/i18n/ui.csv` | **所有玩家可见文案**。中英两列 |
| `Assets/Spine/` | Spine 运行时（第三方，含 `spine-unity` 程序集）。不改 |
| `Assets/ArtRes/` | 美术源文件（角色、环境、特效），由 Unity 导入，不手工导出 |
| `Assets/Prefabs/` | 通用预制体（子弹、命中特效、1 技能减速闪电 `Bullet_Q_VFX`） |
| `Assets/Resources/UI/` | 屏幕面板预制体：`GameHudPanel.prefab`、`EnemyHealthBarPanel.prefab`（类名即资源名，运行时由 `UI_Manager` 经 `ContentLoader` 加载） |
| `Assets/Resources/Prefabs/Enemies/` | 两种敌人预制体（`MeleeEnemy.prefab`、`RangedEnemy.prefab`）；由 `ZeroWalker/生成敌人` 菜单重建，运行时由 `EnemyWaveDirector` 经 `EnemyPool` + `Resources.Load` 动态加载与复用，场景里不预摆 |
| `Assets/Scenes/GameScene.unity` | 当前唯一场景 |
| `tools/` | 校验脚本（见「验证命令」）。不参与打包 |
| `Packages/`、`ProjectSettings/` | Unity 工程配置。改包/输入设置只能在这里 |

## 硬约定

分层与数据流：

```
Content/data/*.json
      │  Framework/Content/ContentLoader（Resources.Load + LitJson）
      ▼
Core/Model/*Tuning ──────► Core/Model/GameContent（一局游戏的全部数值）
      │                          │
      │  Core/Rules/*（DashCooldown、Health 等纯逻辑）
      ▼                          ▼
Game/*（MonoBehaviour：读数值 → 跑规则 → 驱动动画/刚体/特效）
```

- **Core**：不 `using UnityEngine`，可脱离引擎单测。数据类叫 `*Tuning`，规则类放 `Core/Rules`。
- **Framework**：引擎相关的公共底座。`JsonManager` 管存档，`ContentLoader` 管数值表。
- **Game**：只做「把数值接到引擎对象上」。组件里不写死数值，启动时从 `ContentLoader.Current` 取。
- **输入**：动作的**形状**在 `Resources/Content/Input/PlayerControls.inputactions`（Input Actions），**键位**在 `Content/data/input.json`；启动时 `PlayerControls` 用 `ApplyBindingOverride` 把表里的键盖到动作上。读输入一律走 `PlayerInputReader`，不在业务代码里直接读 `Keyboard.current`。

1. **逻辑不碰画面**：`Core/` 下出现 `UnityEngine` 即违规（脚本会查）。动画名、颜色、缩放属于表现，留在 `Game/`。
2. **数值只进 JSON**：新增可调数值，写进 `Content/data/*.json` 并在对应 `*Tuning` 加字段；**不要在 MonoBehaviour 上新增 `[SerializeField] float/int`**。组件上只允许挂资源引用（预制体、Sprite、Transform）与 `bool` 开关。纯数学保护量（除零下限、归一化阈值、物理 epsilon）留在代码里并写注释，不算可调数值。JSON 文件保持标准 JSON（不写注释），每个文件管什么、每个键的作用与取值说明统一写在 `Assets/Resources/Content/data/README.txt`；增删改键时同步更新该说明。
3. **文案只进表格**：玩家能看到的字进 `Content/i18n/ui.csv`，中英两列。代码里不写字面量文案。
4. **新增 .cs 不用手工登记**：Unity 没有「登记脚本」这一步——asmdef 自动收录当前目录及子目录（规范里说的「没有就引擎自动扫描」）。但新建目录要确认它归哪个程序集；跨层引用要改 asmdef 的 `references`。将来真需要维护清单（场景表、资源表之类），写 `tools/` 脚本生成，不手改。
5. **一个文件一件事**：类只承担一个职责，混了两件事就拆（例：`PlayerInputReader` 采样状态、`PlayerControls` 持有动作并覆盖绑定、`InputPaths` 只负责把键名翻译成绑定路径）。
6. **编辑器/调试代码不进发行版**：调试覆盖入口用 `#if UNITY_EDITOR || DEVELOPMENT_BUILD` 包住，发行版里是空操作。
7. **第三方目录不动**：`Assets/Spine/` 是导入的运行时，改了就再也无法升级。
8. **场景文件只放「引用与摆放」**：数值不放场景里，否则同一份数据有了两个来源。
9. **资源 key 只登记一处**：音效、特效、动画名、骨骼名等「用名字找资源」的 key 写在 `Content/data/assets.json`；代码里不裸写资源 key，资源读取只走 `Framework/Content/ContentLoader`（脚本会查）。
10. **调试面板写回源目录**：面板改的数值写回 `Assets/Resources/Content/data/*.json`，不写 `persistentDataPath` 或打包产物里的副本。存档数据是另一回事，走 `JsonManager`。
11. **事件解耦**：逻辑与控制器**不直接改表现状态**，只广播事件，由视图订阅后自己处理。
    - 已有两处范例：`PlayerController.Fired(facing, tint)` → `MuzzlePoint` 播火光；`ShootableTarget.Damaged / Died / Revived` → `TargetView` 闪色、缩放、显隐。
    - 视图组件放 `Game/*/XxxView.cs`（只读数值 + 订阅事件），逻辑类不出现 `SpriteRenderer`、`SpriteFlash` 这类渲染字段。
    - 需要「读」的数据可以直接问：动画时长 `SpineAnimationPlayer.GetDuration()`、枪口坐标 `MuzzlePoint.WorldPosition` 属于查询，不算耦合。
    - 加音效、换特效、接 UI 时，新增订阅者即可，不要回去改开火/扣血逻辑。

## 验证命令

改完任何代码或数值，按顺序跑。全部 `PASS` 才算过。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File tools\verify-content.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File tools\verify-conventions.ps1
```

- `verify-content.ps1`：**跑什么**——按标准 JSON 解析 `Content/data/*.json`（带注释会解析失败），检查字段齐全、无多余字段、数值在合理区间（含 `player.maxHealth` 与 `ui.json` 的 HUD 尺寸/分段/淡入时长）、`spawn.json` 的整数字段、数量上下限、追加波次配置与追加波半径有效性（`followUpSpawnRadius` 为 0 或不小于 `playerSafeRadius`），核对 `ui.csv` 表头，并确认 `assets.json` 里登记的两个敌人预制体真的存在于 `Assets/Resources/Prefabs/Enemies/`；校验 `spawn.json` 的 `followUpExcludedRegions` 是合法的区域下标列表且不重复。**什么算过**——每条都是 `PASS`，退出码 0。
- `verify-conventions.ps1`：**跑什么**——扫描 `Assets/Scripts`，检查 Core 层没有引用引擎、Game 层没有把数值写回组件字段、资源读取只出现在 `Framework/Content`、全部 `.cs` 是合法 UTF-8。**什么算过**——没有 `FAIL` 行，退出码 0。

> 新增 `.ps1` 必须存成 **UTF-8 with BOM**：Windows PowerShell 5.1 读无 BOM 的 UTF-8 会按 GBK 解码，脚本里的中文直接语法报错。
> `tools/serialized-number-allowlist.txt` 是 `verify-conventions.ps1` 的例外名单（每行 `路径|理由`），只放「不是手感数值」的项（目前只有调试输入覆盖）。
> 校验脚本本身也要反着验：把数值改到区间外、往组件里塞 `[SerializeField] float`、或在 `Game/` 里写一句 `Resources.Load`，脚本都必须报 `FAIL`（2026-11-14 三种都验过）。

Unity 侧（脚本跑不了的）：

- **什么算过**——Unity 编辑器重新编译后 Console 没有红色 error；必要时先跑一次菜单 `ZeroWalker/应用平面走位配置（W/S + 活动范围）`；进入 Play，A/D 左右、W/S 纵深八向走位且**走不出活动范围**（不会被柱子/靶子挡住、不会掉出画面）、**贴住上下边界时角色不抖动**、左 Shift 或**空格**冲刺（0.7 秒冷却，只走水平）、F 2 技能（播 `Skill_02`，保留一次近战盒判定，并获得 6 秒护罩）、按住左键连射（**瞄准关闭时朝面朝方向平射**）、**按一次鼠标右键开启瞄准：出现白色圆环准星并跟着鼠标，再按一次关闭准星并恢复平射；瞄准开启时子弹朝准星方向飞（默认 `player.json` 的 `limitAimAngle = false`，不限制角度，准星移到头顶/脚下也能朝正上/正下打；把 `limitAimAngle` 改成 `true` 后仰/俯角才被夹在 `aimMaxAngle` 内，准星超出时贴着上限打）；准星出现期间，角色在待机、移动、连射、收枪和技能中按准星相对玩家中心轴的横向位置转身，准星落在 `aimFacingDeadzone`（默认 0.25 米）半宽内时稳定优先朝右，移出后才转向准星所在侧，不会在中心轴线附近反复抽搐；枪口/枪管每帧跟着准星抬/压（枪口随腕关节转，子弹从枪管尖端出，不必按左键或处于射击状态）；冲刺与 F 的 `Skill_02` 挥击期间锁定身体朝向，但枪口仍跟随准星；关闭瞄准（准星消失）后枪口恢复动画自然姿势**，靶子 3 发打掉并在 2 秒后复活。
- **战斗 HUD 验收（UGUI）**——当前直接使用已手工布局并绑定技能遮罩与击杀 UI 的 `Assets/Resources/UI/GameHudPanel.prefab`，**不要重跑生成菜单**（会覆盖手工布局与手绑引用）；只有在 HUD 缺失或明确要重建时才跑 `ZeroWalker/生成战斗 HUD（UGUI）`，之后须手工重新布局并绑定 `Skill01_Mask`/`Skill02_Mask`，以及 `Kill_Icon`/`KillNum` 两个序列化引用。进入 Play 后：左下角显示「生命体征」分段血条与 `当前/上限` 数值（`player.json` 的 `maxHealth` 默认 300，`ui.json` 的 `hudHealthSegments` 默认 3，即每段 100 点，开局 3 段全满 `300/300`）、「冲刺体力」淡黄色气力条，以及 Q/F 技能图标与冷却遮罩；按左 Shift / 空格冲刺时气力条立刻归零，随后在 `dashCooldown`（默认 0.7 秒）内以线性动画从 0 平滑回满；敌人打中玩家时血量减少，血条分段与数值同步；HUD 的尺寸、位置与颜色保存在预制体里，直接修改 `Assets/Resources/UI/GameHudPanel.prefab` 并保存后重新进 Play 即生效。击杀图标 `Kill_Icon` / 计数文本 `KillNum` 开局完全透明（`alpha = 0`，文本基准 `x0`），击杀敌人后约 `panelFadeDuration` 淡入到完全显示，文本变为 `x{本局击杀数}`；`hudKillHoldDuration`（默认 2 秒）内没有新击杀则淡出回完全透明，期间再次击杀会刷新 2 秒计时并累加数字（`x1 → x2 …`）；每次击杀（包括图标已显示时的连续击杀）同时让 `Kill_Icon` 用 DoTween 从预制体原大小短暂放大到 `hudKillIconPunchScale`（默认 1.25）倍，再在 `hudKillIconPunchUpDuration`/`hudKillIconPunchDownDuration`（默认 0.08/0.12 秒）内恢复原大小，`KillNum` 不缩放；击杀计数由 `EnemyHealth.AnyDied` → `KillCounterMgr` 驱动，`PlayerController.Awake` 会重置为 0。
- **敌人头顶血条验收（UGUI）**——菜单 `ZeroWalker/生成敌人血条（UGUI）` 生成 `Assets/Resources/UI/EnemyHealthBarPanel.prefab`（尺寸与颜色改预制体即可，重跑菜单会按初值重建）。进入 Play 后：未受击的敌人头顶没有血条；敌人受到玩家伤害并实际掉血后（玩家子弹、近战均可；脚本直接调用 `TakeDamage` 也可用于验证），该敌人头顶出现 `#DB6D32` 填充的迷你血条，`fillAmount` 等于 `当前血量 / 最大血量`（近战 3 血、远程 2 血），持续跟随并锁定在该敌人头顶；多只受伤敌人各显示一条；敌人血量归零即隐藏血条，对应 item 回收到面板池（不等死亡动画与敌人回池）；满血被一击必杀时不显示；复用实例回满血后不显示血条。面板由 `GameHudBootstrap` 在 HUD 之后通过 `UI_Manager` 打开，Console 无红色 error。
- **技能与防御验收（玩家）**——进入 Play，按 Q（1 技能）：播放一次 `Skill_01`，动画按 `animation.json` 的 `skill1MaxDuration`（默认 0.5 秒）限时加速播完（原动画约 1 秒，约 2 倍速），播完立刻恢复移动/冲刺/射击等操作（若左键仍按住会直接回到射击继续连射）；待机、移动、瞄准连射、收枪和冲刺中按 Q 都会立刻释放（冷却中除外；F 的 `Skill_02` 挥击期间按 Q 不打断，避免取消尚未结算的近战判定）；同时朝准星方向（未开瞄准时朝面朝方向）发射一束可贯穿的激光；激光使用 `Bullet` 预制体上的独立光束贴图 `laserSprite`（`Assets/ArtRes/VFX/Q_laser_bullet.png`，默认白色染色与 1 倍缩放保留原画橙黄光效，并隐藏附加 Glow/Trail），仍复用现有子弹预制体与对象池，沿每个物理帧的实际位移做带触发器的圆形扫掠（`Update` 末补齐最后一段），高速飞行也能穿过路径上所有敌人且同一目标只结算一次，命中每个敌人各结算一次 `laserDamage`（默认 1）并施加 3 秒 `laserSlowFactor`（默认 0.35）减速（移动与攻击节奏变慢），减速期间敌人身上的 `Bullet_Q_VFX` 闪电显示在敌人身前（与敌人同排序层、sortingOrder 为敌人启用渲染器最高值 + 1）；`Skill01_Mask` 的 Image `fillAmount` 立即变为 1，并在 `skill1Cooldown`（默认 6 秒）内线性回落到 0；冷却期间再按 Q 不播放技能、不发射、不改遮罩，冷却结束后可再次释放。按 F（2 技能）：播放一次 `Skill_02`，保留原有的一次近战盒判定（只结算一次伤害），同时玩家被浅蓝色球型护罩包裹 6 秒（`skill2DefenseDuration`，默认 6）；护罩期间防御力由 `defense`（默认 10）提升到 40（+ `skill2DefenseBonus` 默认 30），`Skill02_Mask` 的 `fillAmount` 立即变为 1 并在 `skill2Cooldown`（默认 12 秒）内线性回落到 0；冷却期间按 F 不进入近战/防御，不触发伤害或护罩。伤害结算：实际扣除 = `max(1, 原始伤害 − 当前防御力)`；敌方原始伤害中，近战每次扑击 20 点（`enemies.json` 的 `melee.damage`），远程每发子弹 40 点（`ranged.damage`，发射时写入该发，不影响玩家的 1 点子弹）；基础防御 10 时分别实扣 10 / 30，护罩期间防御 40 时均实扣 1，两种攻击都会在命中时同步扣减 HUD 血量。护罩到期后防御力回到 10，护罩视觉随之隐藏。护罩期间近战与远程敌人的身体碰撞盒（胶囊按轴对齐矩形保守近似）不得进入护罩圆：按 F 时已在护罩内的敌人不会瞬移，而是以 `skill2ShieldPushSpeed`（默认 3 米/秒）逐物理帧平滑挤出，最坏约 0.54 秒完全到圆外，且在完全离开前持续受挤出约束；远程敌人被挤出后固定在新位置；之后的追击/分离位移若会压进圆内则沿边滑动；敌方子弹不受影响。可把 `skill2ShieldPushSpeed` 调小反着验：挤出明显变慢。技能冷却从释放时刻开始计时。
- **玩家死亡验收**——进入 Play 后把玩家生命值打到 0（让敌人近战/远程命中，或通过调试输入/脚本调用 `PlayerController.TakeDamage` 给足伤害）：玩家立刻切入 `PlayerDeadState` 并单次播放 `Die`，停在原地且不能再移动、冲刺、瞄准/开火、按 Q/F；死亡前若在连射或挥击，死亡后不会再开火或结算近战。护罩视觉消失、瞄准准星隐藏，HUD 停在 `0/300`；死亡后继续受到伤害不会重播 `Die`，血量也不会变成负数。重进 Play 后血量回满到 `300/300` 且可正常操控。玩家死亡后的下一个物理帧内，所有存活敌人解除对玩家的目标锁定并回到初始行为：近战清空追击/前摇/扑击计时并回到出生点附近的巡逻，远程取消瞄准/未打完的连发并回到 Scan 待机，不再对玩家发起新的攻击；已射出的敌方子弹仍继续飞行。当前没有受击硬直、无敌帧、失败结算或重开流程。
- **敌人验收（动态刷怪）**——跑一次菜单 `ZeroWalker/生成敌人`（近战用 ClanMelee、远程用 ClanRanged 的 Spine 素材；重建两种预制体到 `Assets/Resources/Prefabs/Enemies/`，清掉场景 `Enemies` 下旧的手摆实例并确保 `Enemies` 挂了 `EnemyWaveDirector`；给玩家打上 `Player` 标签）。Play 前 `Enemies` 下没有敌人子物体；进入 Play 后：
  - **刷怪规则**：整张地图横向等分成 4 个区域（可改 `spawn.json` 的 `regionCount` 反着验）；开局时第 2、4 区各有一波初始敌人，第 1、3 区空着（由 `spawn.json` 的 `initialEnemyRegions` 默认 `[1, 3]` 控制，可改它反着验）。玩家在第 1、3 区连续停留不足 0.6 秒就离开，不刷；连续停留 ≥0.6 秒后，该区域内随机位置刷出一波 **2~3 名近战 + 1~2 名远程**（数量在范围内随机），落点都在该区域内且尽量避开玩家、彼此不重叠。**每个区域的第一波一局只刷一次**：刷过的区域（包括开局就有敌人的第 2、4 区）离开再返回不会重刷，第 1、3 区刷过后也同理。
  - **清空后的追加波次**：每个区域的第一波（初始或进入触发）被全部消灭后，隔 1.5 秒（`spawn.json` 的 `nextWaveDelay`）在**玩家当时所在区域**、**当前相机画面窗口内**（四周按 `viewportPaddingX/Y` 默认 0.8/1.0 缩进）、**离玩家不超过 `followUpSpawnRadius`（默认 5）**的随机位置再刷一波（数量与 `Revive` 规则同第一波，落点不能越出画面、玩家无需移动就能看到敌人）；这一波被全部消灭后再隔 1.5 秒按同样限制刷下一波，每个区域的第一波最多追加 2 波（`followUpWaveCount`），追加的最后一波清空后停止；`spawn.json` 的 `followUpExcludedRegions` 默认 `[0]`，当前地图的第 1 区第一波清空后不排追加倒计时、不追加后续波次，其余区域行为不变；多个波次先后清空各排各的倒计时，互不覆盖。第一波仍按整块区域随机，不受画面/半径限制。
  - **对象池复用**：敌人死亡后不会 `Destroy`，播完 `Death` 与 `deathDelay` 后失活并放回 `EnemyPool` 对应预制体的队列（可在 Hierarchy 里看到失活的子物体保留在 `Enemies` 下）；下一波刷怪优先激活复用池中实例并重置血量、碰撞体、刚体速度、朝向/缩放、AI 状态、Spine 动画轨道与受击闪色、重新播放 `Revive`，池队列为空时才新实例化。反复清完几波后敌人实例总数应稳定在峰值数量附近，不再随波次持续增长；选中 `Enemies` 可在 Inspector 只读看到 `PooledEnemies` / `CreatedEnemies`。
  - **刷新动画**：每个敌人刚出现时先原地播一次 `Revive`，播完之前不移动/不瞄准/不开火；播完立刻按各自 AI 行动（复用实例同样会先播 `Revive`，不会带着死亡姿势或旧闪色出现）。
  - **既有 AI 验收**：近战敌人（体型略小于玩家）播放 Run（放慢）在出生点附近来回巡逻，玩家进入发现半径后沿平面八方向加速追击（上下、斜向都会追），贴身时先停一下再播 Attack_1 并朝玩家方向扑击，多只近战敌人互相推开不重叠；远程敌人（ClanRanged 骨架，约与近战同高）站着不动，待机时播 Idle，发现玩家后转向玩家；进入瞄准时按玩家相对方位起播 Attack_Shoot_1（上方）、Attack_Shoot_2（其余方位）或 Attack_Shoot_3（下方）抬枪，瞄准结束后从枪口骨骼按间隔先后射出 `shotsPerAttack` 发子弹（默认 2 发，红色圆形、带轻微红光），整轮连发打完后进入冷却，子弹能命中玩家并扣血（左下角 HUD 同步，详见「战斗 HUD 验收」）；两种敌人都能被玩家子弹打死，死后消失（近战播 Death、远程播 Death 后再消失）。
  - **Scene 视图**：选中 `Enemies` 时可见各区域边界；选中/查看近战与远程敌人时可见发现/追丢/攻击/命中半径圈与指向玩家的检测射线（红色=在发现半径内，灰色=范围外；需在 Scene 视图打开 Gizmos）。
- **怎么反着验一次**——把 `player.json` 的 `moveSpeed` 改成 50，Play 里角色明显变快，说明数值真的从 JSON 走；改回。
- **怎么反着验活动范围**——把 `arena.json` 的 `maxY` 从 `0.6` 改成 `0.35`，Play 里往上走会提前停住；改回。
- **玩家子弹对象池验收**——进入 Play 连射：子弹命中敌人/靶子或飞行超过 `bullet.lifeTime` 后不销毁，而是失活回到场景根节点 `BulletPool` 下；再次开火优先复用这些失活实例（Hierarchy 中 `BulletPool` 的子物体数量在达到峰值后不再随连射持续增长，`PlayerController` 的只读 `PooledBullets` / `CreatedBullets` 可在脚本或调试器中观察）；复用实例会重置速度、方向与外观，按本发普通/特殊颜色重新点亮飞行光效，仍能正常命中扣血。敌方子弹不在该池中，寿命到仍销毁。
- **怎么反着验瞄准角度开关**——把 `player.json` 的 `limitAimAngle` 改成 `true`，Play 里把准星推到头顶，子弹只贴着 `aimMaxAngle` 射出；改回 `false` 后准星在正上方/正下方也能直着打。
- **怎么反着验 1 技能激光与减速**——同屏排成一列的多个敌人都在激光路径上时，按 Q 后每个敌人都应同时掉血并进入减速，高速飞行不得越过其中任何一个（同一敌人只结算一次）；减速期间 `Bullet_Q_VFX` 闪电应显示在敌人贴图之前。把 `bullet.json` 的 `laserSlowFactor` 改成 `1`，Q 技能激光命中敌人后移动与攻击节奏不再变慢；改成 `0.35` 后，被命中的敌人明显减速、近战前摇/远程瞄准和连发都变慢，约 3 秒后恢复。把 `laserDamage` 改成 `9`，一束激光穿过的每个敌人都会各掉 9 点血（多个敌人同时掉血，验证贯穿与单目标只结算一次；验后改回）。把 `laserSlowDuration` 改成 `6`，被命中的敌人身上会持续显示闪电，2 秒动画播完后自动重播；改成 `0.35` 后约 3 秒恢复原速且闪电消失（验后改回 `3`）。
- **怎么反着验瞄准朝向死区**——把 `player.json` 的 `aimFacingDeadzone` 改成 `0`，Play 里开启瞄准（准星出现）后把准星贴着玩家中心轴线左右小幅移动，越过中心时朝向会翻转；改回 `0.25` 后，准星在玩家中心轴线左右 `0.25` 米内始终朝右且不抽搐，移出死区才按准星所在侧转身。
- **怎么反着验玩家子弹对象池**——长时间连射，观察 Hierarchy 里 `BulletPool` 下失活子弹数量与 `CreatedBullets` 在达到峰值后不再持续上涨；或临时让 `BulletPool.Rent` 跳过复用分支直接 `Instantiate`，`CreatedBullets` 会随每次开火增长（验后还原）。
- **怎么反着验事件解耦**——临时注释掉 `MuzzlePoint.cs:66` 那行 `_controller.Fired += HandleFired;`，Play 里开枪不再有火光（子弹照常出），说明火光确实走事件而不是直接调用；还原。
- **怎么反着验输入表**——把 `input.json` 的 `attack` 从 `"leftButton"` 改成 `"rightButton"`，Play 里左键不再连射、按住右键才连射（右键按下的同时也会切换准星显隐），说明键位确实是表在覆盖 Input Actions 的绑定；改回。
- **最近一次通过（2026-11-13）**——用户实测：`moveSpeed` 改 50 后角色明显变快，确证 `Resources.Load` 在运行时可用（不是只在编辑器里对）；已改回 5，`verify-content.ps1` 仍 PASS。
- **最近一次反着验事件解耦（2026-11-14）**——用户注释掉 `MuzzlePoint.cs:66` 的 `_controller.Fired += HandleFired;`，Play 里开枪没有火光、子弹照常出；已还原，订阅行与 HEAD 一致。
- **最近一次战斗 HUD 通过（2026-12-28）**——重跑 `ZeroWalker/生成战斗 HUD（UGUI）` 后进入 Play：左下角显示 `300/300`、3 段全满；对玩家结算 50 点伤害后显示 `250/300`、分段 `1/1/0.5`；冲刺触发瞬间气力条归零并在 `dashCooldown` 内回满；Console 无红色 error。
- **最近一次敌人头顶血条通过（2026-12-28）**——通过 MCP 进入 Play：对屏幕内满血近战敌人直接调用 `TakeDamage(1)`（3→2）后，头顶出现 1 条 `#DB6D32` 血条，`fillAmount=0.6667`，位置随敌人移动；再击杀该敌后血条立即消失并回收 item；离屏受伤敌人的血条隐藏；Console 无红色 error。测试完成后已退出 Play，未保存场景。
- **最近一次技能与护罩通过（2026-12-28）**——通过 MCP 进入 Play 并用输入覆盖验证：Q 播放 `Skill_01`，`Skill01_Mask` 从 1 线性回落到 0，冷却中再次按 Q 被拦截；F 播放 `Skill_02`，浅蓝色球型护罩出现且防御力 10→40，冷却中再次按 F 被拦截；护罩期间 20 点伤害实扣 1，护罩结束后实扣 10；冷却结束后 Q/F 均可再次释放；Console 无红色 error，测试后退出 Play 且未保存场景。
- **最近一次击杀反馈通过（2026-12-28）**——通过 MCP 进入 Play：击杀图标与计数初始 `alpha = 0`、文本 `x0`；击杀一名敌人后过渡到 `alpha = 1`、`x1`；约 2 秒无新击杀后 alpha 降到 0；随后击杀第二名敌人，计数变为 `x2` 并重新淡入，Console 无红色 error，测试后退出 Play 且未保存场景。
- **最近一次击杀图标放大回弹通过（2026-12-29）**——通过 MCP 进入 Play 后连续击杀两名敌人：第二杀时 `Kill_Icon` 的缩放采样在约 0.077 秒达到 `1.250` 倍，约 1.152 秒回到 `1.000` 原大小；同时 `KillNum` 计数为 `x2`、图标 alpha 为 `1`；Console 无红色 error，测试后退出 Play 并重载了未保存场景。
- **最近一次护罩平滑挤出（2026-12-30）**——`tools\verify-content.ps1` 与 `tools\verify-conventions.ps1` 全部 PASS；本会话 Unity 编辑器未运行，逐帧挤出的 Play 实测尚未完成，待重新打开编辑器后试玩确认。
- **最近一次敌方伤害配置（2026-12-30）**——`enemies.json` 新增 `melee.damage = 20`、`ranged.damage = 40`，近战扑击命中与远程子弹命中分别按对应原始伤害结算并走玩家防御公式；`tools\verify-content.ps1` 与 `tools\verify-conventions.ps1` 全部 PASS；本会话 Unity 编辑器未运行，20/40 原始伤害与防御后实扣的 Play 实测尚未完成。
- **最近一次玩家死亡脱战（2026-12-30）**——所有存活敌人在检测到 `PlayerController.IsDead` 后的下一个物理帧重建大脑并屏蔽玩家感知：近战回到出生点附近 Patrol，远程回到 Scan 待机；`tools\verify-content.ps1` 与 `tools\verify-conventions.ps1` 全部 PASS；本会话 Unity 编辑器未运行，Play 实测尚未完成。
- **最近一次 1 技能减速闪电（2026-12-31）**——`EnemySlowVfxView` 与 `EnemySlowVfxPool` 接入两种敌人的预制体，减速生效期间显示并循环播放 `Bullet_Q_VFX` 闪电，到期/死亡/回池即隐藏；`tools\verify-content.ps1`、`tools\verify-conventions.ps1` 与 Unity Roslyn 编译（Game/Editor）均通过；本会话 Unity 编辑器未运行，Play 实测尚未完成。

- **最近一次 1 技能激光全路径命中与闪电前显（2026-12-31）**——激光改为每个物理帧（以及 `Update` 末）对位移做带触发器的 `Physics2D.CircleCast` 圆形扫掠并继续用 `OnTriggerEnter2D` 兜底，`HashSet<IDamageable>` 去重；`EnemySlowVfxView` 在租出闪电前读取敌人启用渲染器的最高 sortingOrder，租出后把全部子渲染器设为同层且 `sortingOrder = 敌人最高值 + 1`（当前 1 → 2，位于敌人之前、子弹 4/5 与命中特效 6/7 之后）；`tools\verify-content.ps1`、`tools\verify-conventions.ps1` 与 Unity Roslyn 编译（Game/Editor）均通过；本会话 Unity 编辑器未运行，Play 实测尚未完成。

## 拍板记录

日期：2026-11-13（本次架构重构）。**三栏明细在 [`Documents/拍板记录.md`](Documents/拍板记录.md)**，本文件不再重复。

- 「已确认」是已经进代码的事实，带日期；被推翻的用删除线划掉并写作废日期，不直接删。
- 「建议（待试玩确认）」是猜测，不能当已实现的功能写在文档里。
- 「待决定」是明确没做或还没想好的事。

## Git 节奏

- 每完成一个阶段提交一次，message 写清「做了什么 + 为什么」，用中文。
- 提交前跑完「验证命令」。
- 远端：`origin` = `https://github.com/RadiantCYLG/ZeroWalker.git`，`main` 跟踪 `origin/main`。
- **push 由用户手动执行**（本会话到 GitHub 的 TLS 拿不到凭据，`git ls-remote` 报 `schannel: AcquireCredentialsHandle failed: SEC_E_NO_CREDENTIALS`）。所以每提交完一段要**主动提醒用户 push，并说清待推几笔**（`git rev-list --left-right --count origin/main...main` 的右侧数字）。

## 已知限制

- 没有重力、没有跳跃：W/S 是纵深移动，不是跳。
- 活动范围：纵向是一刀平的轴对齐带子（`arena.json` 的 `minY / maxY`），横向铺满整张地图，左右没有墙；地图块靠命名约定自动收集（名字以 `BG` 开头）。还没有地形、遮挡、高低差。
- 冲刺动画用的是 `Move`（Spine 资源里没有对应动作）。
- 近战是身前一个矩形盒子的单次判定：没有多段、没有连击、没有击退。
- 1 技能（Q）现在是 `Skill_01` 动画（按 `skill1MaxDuration` 默认压缩到 0.5 秒内播完，状态期间仍不可操作，播完立刻恢复；左键仍按住时直接回到射击继续连射；按 Q 可在待机、移动、瞄准连射、收枪和冲刺中立刻释放，只有 F 的 `Skill_02` 挥击期间不打断）+ 一束朝准星方向的贯穿激光，命中敌人造成伤害并降低其移动/攻击速度（默认 3 秒降到 35%）；激光复用现有子弹预制体与 `BulletPool`，外观使用独立光束贴图 `Assets/ArtRes/VFX/Q_laser_bullet.png`（挂在 `Bullet` 预制体的 `laserSprite`，默认白色 `laserColor` 与 1 倍缩放以保留原画，并隐藏附加 Glow/Trail；每物理帧与 `Update` 末对位移做带触发器的圆形扫掠并用 `OnTriggerEnter2D` 兜底，同一目标按 `IDamageable` 去重，高速飞行也不会漏掉路径上的敌人），没有独立音效；减速只对 `EnemyAgent` 生效，不降低已射出敌方子弹的飞行速度，也不影响靶子；减速期间敌人身上循环播放 `Bullet_Q_VFX` 闪电（由 `EnemySlowVfxView` + `EnemySlowVfxPool` 按对象池借还，动画每 2 秒重播一次，重复命中不叠加，减速到期/死亡/回池即隐藏；租出时把全部子渲染器的排序层设为敌人排序层、sortingOrder 设为敌人启用渲染器最高值 + 1，使闪电显示在敌人身前、玩家子弹与命中特效之后）；2 技能（F）的护罩提供防御力 +30、浅蓝色球型视觉，并在护罩期间把近战/远程敌人的身体碰撞盒阻挡在护罩圆外（胶囊按轴对齐矩形保守判定；与护罩相交的敌人按 `skill2ShieldPushSpeed` 逐帧平滑挤出而不是瞬移，追击/相互分离的位移同样受限；远程敌人平时不移动，被挤出后留在新位置；敌方子弹与其他伤害不受影响，护罩结束即放行，也没有击退或反击判定）。敌方攻击的原始伤害：近战每次扑击 20 点（`enemies.json` 的 `melee.damage`），远程每发子弹 40 点（`ranged.damage`，由远程发射时写入该发，不改共享的 `bullet.json` 与玩家的 1 点子弹）；两者均按 `max(1, 原始伤害 − 当前防御力)` 结算，基础防御 10 时分别实扣 10 / 30，护罩期间防御 40 时均实扣 1，护罩的减伤对两种敌方攻击都生效。
- 击杀图标/计数：`Kill_Icon` / `KillNum` 的引用保存在 `GameHudPanel.prefab` 上，重跑 `GameHudSetup` 会清空，需手工重新绑定；计数由 `EnemyHealth.AnyDied` 触发，不区分击杀来源（当前敌人只会被玩家子弹或近战击杀），进入场景/重新 Play 时 `PlayerController.Awake` 重置为 0，不做跨场景持久化；保持计时使用 `unscaledTime`，暂停时仍会推进；放大回弹的基准缩放取 `Init` 时 `Kill_Icon` 的实际 `localScale`，峰值与两段时长在 `ui.json` 中，改完重进 Play 生效。
- 玩家有生命值、受击扣血与 HUD 显示；生命值小于等于 0 时进入 `PlayerDeadState`，停止操控并单次播放 `Die`，护罩同时关闭、输入快照被清空。敌人会解除目标锁定并回到初始行为（近战回出生点附近巡逻、远程待机，不再发动新攻击；已射出的子弹继续飞行）；仍没有受击硬直、无敌帧、失败结算 UI、复活或重开流程（重新开始需重新进入 Play/场景）。
- 敌人 AI 是「直线追」：没有寻路、不会绕障、不会跳平台；两种敌人各只有一套参数，还不能按关卡配置不同强度的同类敌人。
- 敌人头顶血条按实际掉血触发，不区分伤害来源（当前敌人只会受到玩家子弹/近战伤害）；满血被一击必杀时不显示，血量归零的那一帧就隐藏（不等死亡动画或回池）。逐帧遍历 `EnemyHealth.ActiveEnemies`，非事件驱动，敌人数量很大时会增加每帧开销。
- 区域刷怪是简单规则：地图只按横向等分（`spawn.json` 默认 4 区），开局 `initialEnemyRegions`（默认 `[1, 3]`，即第 2、4 区）各刷一波初始敌人，其余区域（默认第 1、3 区）进入并连续停留 0.6 秒刷一波（2~3 近战 + 1~2 远程）；每个区域的第一波一局只刷一次，刷过（含初始）后返回不再刷；第一波被清空后隔 1.5 秒在玩家当时所在区域、当前相机画面窗口内、玩家周围 `followUpSpawnRadius` 内追加一波，追加波清空后再追加一波，每个第一波链共追加 2 波，`followUpExcludedRegions` 默认排除第 1 区（当前地图第 1 区清空后不追加，其余区域仍最多追加 2 波）；多个波次清空各排各的倒计时，可能叠加；没有同时存活上限，也没有清场/按区域重置机制。追加波的画面限制依赖运行时存在可用相机；极端配置（区域与画面无交集等）下会退回区域/候选点，不能同时满足全部限制。初始敌人同样先播 `Revive` 再进入 AI。刷出的敌人不限制在本区域内；场景里不再预摆敌人，手动拖到 `Enemies` 下的实例会和动态刷出的混在一起。
- 敌人实例走 `EnemyPool` 对象池：死亡动画与 `deathDelay` 结束后失活回池、不销毁，刷怪时按预制体复用并重置状态；池里保留的历史峰值实例不会自动缩容/清理（场景卸载时随 `Enemies` 一起销毁）。
- 玩家子弹走 `BulletPool` 对象池：命中和寿命耗尽后经 `Bullet.Finished` 失活回池、不销毁，池根节点 `BulletPool` 放在场景根下并随场景卸载销毁；池不自动缩容（保留历史峰值），首发射击才实例化，没有预热。敌方子弹仍直接 `Instantiate` / `Destroy`，不在池内。
- 敌人打中玩家会播命中特效并通过 `IDamageable` 扣血（HUD 显示）：近战扑击原始伤害 20 点、远程每发子弹原始伤害 40 点，经玩家当前防御力减免；但没有受击硬直，近战扑击也没有击退。
- 敌人已全部接 Spine 动画：近战用 ClanMelee（前摇/扑击/硬直共用 Attack_1，没有单独的扑击与受击动作），远程用 ClanRanged（Idle / Attack_Shoot_1~3 / Death；进入瞄准时按玩家方位三选一，Attack_Shoot_1/2/3 同时承担抬枪与开火后坐，没有单独的受击动作）；两种敌人刷新时都先播一次 Revive 再进入 AI。
- 瞄准准星依赖鼠标指针（PC 可用）：移动端没有指针，准星会一直停在屏幕中心，等触屏输入一起做。
- 色彩空间是 Gamma（2D 项目默认），改 Linear 需要重做贴图色彩校验。
- 移动端未做触屏输入（见拍板记录「待决定」）。
