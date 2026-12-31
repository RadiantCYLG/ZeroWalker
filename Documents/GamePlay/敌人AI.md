# 敌人 AI（状态机实现）

> 说明「现在有两种敌人、各自会做什么、怎么实现的、为什么这么设计」。
> 玩法数值在 `Assets/Resources/Content/data/enemies.json`，动画播放参数与方位阈值在 `animation.json`，区域划分与刷怪规则在 `spawn.json`；改手感只改表，不改代码。玩家受击扣血与 HUD 见 [战斗HUD.md](战斗HUD.md)。

## 1. 现在有什么

| 敌人 | 外观 | 行为 | 血量 |
| --- | --- | --- | --- |
| 近战型 `MeleeEnemy` | ClanMelee Spine 动画（`Assets/ArtRes/Enemies/ClanMelee/`），视觉缩放 0.73（约 1.78 米高，比玩家 Blitz 的约 1.92 米稍矮） | 在出生点左右 `patrolRange` 内来回巡逻（水平）；玩家进入 `detectRadius` 后沿平面八方向加速追击；进到 `attackRange` 站住前摇，然后朝玩家方向扑出去；扑中一次造成一次命中（原始伤害 20 点） | 3 |
| 远程型 `RangedEnemy` | ClanRanged Spine 动画（`Assets/ArtRes/Enemies/ClanRanged/`），视觉缩放 0.56（约 1.77 米高，与近战同一量级） | 原地不动；玩家进入 `detectRadius` 后转身瞄准，并按玩家所在方位起播对应的抬枪动画（上方/其余/下方三选一），前摇结束后按 `shotInterval` 间隔连打 `shotsPerAttack` 发子弹（默认 2 发，每发命中原始伤害 40 点），整轮打完再冷却，重复 | 2 |

两者都能被玩家子弹（含 1 技能激光）打死；被激光命中后还会进入大幅减速（移动与攻击节奏降速，默认 3 秒，细节见 [玩家角色控制.md](玩家角色控制.md) 4.6）。死后先闪一下再消失（近战与远程都会先播完死亡动画，随后实例回收到对象池并失活，不销毁）。敌人打中玩家会先播命中特效，再通过 `IDamageable` 扣玩家血量（初始 300，左下角 HUD 同步；原始伤害来自 `enemies.json`：近战每次扑击 `melee.damage = 20`、远程每发子弹 `ranged.damage = 40`，实际扣血按玩家当前防御力以 `max(1, 原始伤害 − 防御力)` 结算；F 2技能的浅蓝色护罩会让防御力从 10 临时变为 40，且护罩持续期间近战与远程敌人的身体碰撞盒会被平滑挤出并阻挡在护罩圆外：按 F 时已在圈内的按 `skill2ShieldPushSpeed` 逐物理帧挤出而不是瞬移，之后追击与相互分离的位移沿边滑动；远程敌人被挤出后停在新位置；敌方子弹不受影响），见 [玩家角色控制.md](玩家角色控制.md) 与 [战斗HUD.md](战斗HUD.md)。两种敌人刚刷新时都会先播一次 `Revive`，播完之前不会移动、瞄准或开火。玩家进入死亡状态后，所有存活敌人解除对玩家的目标锁定并回到初始行为：近战清空追击/前摇/扑击计时，从当前位置按巡逻速度回到出生点附近巡逻；远程取消瞄准与未打完的连发，回到 Scan 待机并播 Idle。之后给予大脑的 `EnemySenses.HasPlayer` 为 false，敌人不会再发现或攻击已死亡的玩家；已经射出的敌方子弹继续按原轨迹飞行。敌人受到玩家伤害掉血后，头顶会显示迷你血条（玩家子弹与近战均可触发；当前敌人只会受到来自玩家的伤害），血量归零即隐藏；面板通过 `EnemyHealth.ActiveEnemies` 轮询活跃敌人，详见 [战斗HUD.md](战斗HUD.md) 第 6 节。敌人死亡同时会经 `EnemyHealth.AnyDied` 通知 `KillCounterMgr`，累加当前地图场景的击杀数并驱动左下角击杀图标/计数，详见 [战斗HUD.md](战斗HUD.md)。

生成方式：两种敌人是 **`Assets/Resources/Prefabs/Enemies/`** 下的预制体（`MeleeEnemy.prefab`、`RangedEnemy.prefab`），路径登记在 `assets.json` 的 `meleeEnemy.prefab` / `rangedEnemy.prefab`；运行时由 `EnemyWaveDirector` 走 `ContentLoader.LoadPrefab`（即 `Resources.Load`）动态加载并经 `EnemyPool` 对象池复用，**场景里不再预摆敌人**。预制体由 Unity 菜单 **`ZeroWalker/生成敌人`**（`Assets/Editor/EnemySetup.cs`）重建：近战使用 ClanMelee 的 Spine 骨架（SkeletonData 固定在 `Assets/ArtRes/Enemies/ClanMelee/ClanMelee_SkeletonData.asset`），远程使用 ClanRanged 的 Spine 骨架（SkeletonData 固定在 `Assets/ArtRes/Enemies/ClanRanged/ClanRanged_SkeletonData.asset`）；菜单同时清掉 `Enemies` 下旧的手摆实例、确保 `Enemies` 挂了 `EnemyWaveDirector`，并给玩家打上 `Player` 标签（敌人子弹靠这个标签命中玩家）。

### 区域刷怪（`EnemyWaveDirector` + `spawn.json`）

- **区域怎么分**：`ArenaBounds.TryGetBounds` 给出整张地图的横向活动范围（所有 `BG` 背景块的并集），`EnemyWaveDirector` 按 `spawn.json` 的 `regionCount`（默认 4）从左到右等分成若干区域。`Enemies` 对象上的导演组件在 Play 时自动找玩家和 `ArenaBounds`。
- **哪些区域初始就有敌人**：开局时，`initialEnemyRegions`（0 开始的区域下标列表，默认 **[1, 3]**）里的区域各刷一波初始敌人——默认 4 个区域里第 2、4 区开局就站着敌人，第 1、3 区空着。初始波次同样走下面的随机落点与 `Revive` 流程；初始区域记为「已刷过」，玩家进去不会再刷。空列表 `[]` 表示开局完全没有敌人；列表里的下标必须在 `0~regionCount-1` 之间且不能重复。
- **什么时候刷**：初始没有敌人的区域，在玩家位于其中时累计停留时间；连续待满 `enterDelay`（默认 **0.6 秒**）就在该区域刷一波。计时中途离开该区域会清零。**每个区域一局只刷一次**：已经刷过敌人的区域（含开局的初始区域）再次进入或返回时不会刷新，只在没刷过的区域重新计时。
- **清空后的追加波次**：除 `followUpExcludedRegions`（0 开始的区域下标列表，默认 **[0]**，即第 1 区）里的区域外，每个区域的「第一波」（无论是开局的初始波，还是进入区域停留触发的那一波）被全部消灭后，`EnemyWaveDirector` 排一个 `nextWaveDelay`（默认 **1.5 秒**）的倒计时；倒计时结束时在**玩家当时所在区域**、当前相机画面窗口内、离玩家不超过 `followUpSpawnRadius`（默认 **5**）的随机位置再刷一波（数量与 `Revive` 规则同第一波；画面边缘按 `viewportPaddingX/Y` 向内缩进）。这一波被全部消灭后再等 1.5 秒在玩家当时所在区域按同样限制刷下一波；每个区域的第一波最多追加 `followUpWaveCount`（默认 **2**）波，追加的最后一波被清空后不再继续。每个被清空的波次各排各的倒计时，多个区域的第一波先后被清空会独立追加，不互相覆盖。清空排除区域里的任意波次后也不再排后续倒计时，因此默认第 1 区的第一波清空后不会刷新追加敌人。导演组件按波记录生成的 `EnemyHealth`，波内所有敌人 `IsDead` 后判定为清空。
- **刷什么、刷在哪**：每波先随机 `meleeMin~meleeMax`（默认 2~3）名近战，再随机 `rangedMin~rangedMax`（默认 1~2）名远程。第一波的落点在该区域横向范围内均匀随机，纵向在活动范围 `arena.json` 的 `minY~maxY` 内均匀随机；追加波的落点再与当前相机可见矩形求交（左右各缩 `viewportPaddingX`、上下各缩 `viewportPaddingY`，默认 0.8/1.0），并要求在玩家 `followUpSpawnRadius`（默认 5，0 表示不限制）半径内，保证刷出的敌人出现在画面窗口中。两种波次都尽量避开玩家 `playerSafeRadius`、彼此保持 `minSpawnSpacing`，区域/活动范围边缘留 `spawnPaddingX/Y`；找不到满足条件的点时退回本次已抽到的候选点，不会卡住不刷（区域太窄时退到区域中心；边距把可见交集挤没时退回不带边距的区域与画面交集；没有可用相机时追加波只按玩家周围与区域刷新）。
- **怎么生成与回收**：`EnemyWaveDirector` 每次刷怪向 `EnemyPool` 取对象（`EnemyPool.Rent`）：对应预制体的池队列里有失活实例就直接激活复用并调用 `EnemyAgent.ResetForReuse()` 重置状态，队列为空才 `ContentLoader.LoadPrefab(assets.json 的 prefab 路径)` 实例化到 `Enemies` 下。无论新实例还是复用实例，都会把 `IsReviving` 置为 true，由 Spine 骨架查出 `assets.json` 登记的 `revive` 动画时长（取不到时按 0 处理并报错），期间 `FixedUpdate` 不跑大脑、视图播 `Revive`；时长到后 `OnReviveFinished` 广播一次 `StateChanged`，大脑从初始状态（近战 `Patrol`、远程 `Scan`）开始跑。敌人死亡并播完死亡动画与 `deathDelay` 后，视图调用 `EnemyAgent.NotifyDeathFinished()`，对象池把物体失活并放回对应预制体的队列；下次复用时重新启用碰撞体、重置血量和大脑、清空动画轨道与闪色并重播 `Revive`，不再销毁物体。
- **Scene 视图辅助**：选中 `Enemies` 时 Gizmos 画出各区域边界（Gizmos 开关打开才可见）。
- **为什么不需要在场景里摆敌人**：场景只保留 `Enemies` 容器和导演组件；每波敌人从对象池取（首次不够才从 Resources 预制体实例化），场景文件里不再有 `PrefabInstance` 覆盖，也不会因为场景里预摆的敌人干扰区域刷怪。

## 2. 分两层：大脑只管想，组件只管做

```
EnemySenses（每帧采集：距离、方位）
        │
        ▼
Core/Ai/*Brain（纯 C# 有限状态机）
        │
        ▼
EnemyIntent（MoveX、MoveY、Facing、Attack、Shoot）
        │
        ▼
Game/Enemies/*（落地：写刚体速度、翻朝向、生成子弹、播特效）
```

- **大脑**（`Assets/Scripts/Core/Ai/MeleeEnemyBrain.cs`、`RangedEnemyBrain.cs`）：不 `using UnityEngine`，不知道刚体、动画、预制体存在，只回答「这一帧想干什么」。
- **落地**（`Assets/Scripts/Game/Enemies/`）：每物理帧采一份 `EnemySenses` 喂给大脑，拿到 `EnemyIntent` 后落实成引擎动作。
- 这样拆的好处：行为可以脱离 Unity 推演（给一串 senses 就能测状态迁移）；换表现（换成 Spine 动画、换贴图）不用动状态机；调参只动 JSON。
- **减速落地**（`EnemyAgent` + `ISlowable` + 两个视图）：激光命中时通过 `ISlowable.ApplySlow` 给敌人施加 `laserSlowFactor` 倍率与 `laserSlowDuration` 秒计时。`MeleeEnemy` 把倍率同时乘到大脑时间步进（前摇/扑击/硬直/冷却变长）、速度输出与 `Run`/`Attack_1` 动画播放速度上；`RangedEnemy` 乘到大脑时间步进（瞄准、连发间隔、冷却变长）与攻击动画播放速度上，敌方子弹飞行速度不变；`Revive`/`Death` 不减速。`EnemyAgent` 在 `Update` 里按 `Time.deltaTime` 倒计时，到期恢复原速并广播 `SlowChanged`；视图收到后只调整当前动画轨道的 `TimeScale`；死亡与 `ResetForReuse` 会清空减速状态，死亡时还会广播 `SlowChanged` 通知减速视图收起闪电。重复命中取更小倍率与更长剩余时间。
- **减速闪电表现**（`EnemySlowVfxView` + `EnemySlowVfxPool`）：挂在两种敌人预制体根节点上，订阅 `EnemyAgent.SlowChanged`/`Reused` 与 `EnemyHealth.Died`；减速生效时从静态失活队列借出 `Assets/Prefabs/Bullet_Q_VFX.prefab`，挂到敌人根节点下（保留预制体的局部高度与子物体缩放）。预制体动画单次 2 秒、默认不循环，视图在动画播完后从头重播，使默认 3 秒减速期持续有闪电；重复命中只刷新减速，不叠第二份；减速到期、死亡或回池时立即隐藏并归还队列。池取出时 `Rebind` + `Update(0)` 重置 Animator，队列为空才实例化；租出前先读取敌人启用渲染器的最高排序层与 sortingOrder，租出后把闪电全部子渲染器设为同层且 `sortingOrder = 敌人最高值 + 1`（当前 1 → 2），使闪电显示在敌人身前、玩家子弹（4/5）与命中特效（6/7）之后；不新增 JSON 数值，不改 AI 逻辑。
- **近战表现**（`Assets/Scripts/Game/Enemies/MeleeEnemyView.cs`）：只订阅 `MeleeEnemy.StateChanged`、`EnemyAgent.SlowChanged` 与 `EnemyHealth.Damaged/Died`，不反向改逻辑。动画映射——`Patrol`/`Chase` 播 `Run`（循环，速度倍率取 `animation.json` 的 `meleeMoveTimeScale`，默认 0.6 放慢慢走，再乘当前减速倍率）；`Windup` 起播 `Attack_1`（不循环，扑击与硬直期间沿用同一段，同样受减速影响）；攻击播完回 `Idle`；受击整体染色到 `hitColor` 并计时恢复；死亡播 `Death`，按动画时长加 `deathDelay` 计时后通知对象池回收（失活，不销毁）。动画名登记在 `assets.json` 的 `meleeEnemy.animations`。
- **远程表现**（`Assets/Scripts/Game/Enemies/RangedEnemyView.cs`）：只订阅 `RangedEnemy.StateChanged`、`EnemyAgent.SlowChanged` 与 `EnemyHealth.Damaged/Died`。动画映射——`Scan`/`Cooldown` 播 `Idle`（不受减速）；`Aim` 按进入该状态时玩家相对敌人的方位起播 `Attack_Shoot_1`（正上/近正上，`shootUp`）、`Attack_Shoot_2`（其余方位，`shootSide`）或 `Attack_Shoot_3`（正下/近正下，`shootDown`）之一一次（三套动作都自带抬枪前摇，覆盖瞄准与整轮连发，播完回 `Idle`；瞄准/连发期间受减速影响，动画变慢）；受击整体染色到 `hitColor` 并计时恢复；死亡播 `Death`，按动画时长加 `deathDelay` 计时后通知对象池回收（失活，不销毁）。方位判定：玩家相对位置与正上/正下方的夹角不超过 `animation.json` 的 `rangedVerticalAimAngle`（默认 45°）时，按玩家在敌人上方还是下方选上/下，其余选侧面；整个瞄准与连发沿用这一次选定的动画，下次进入 `Aim` 重新判定。动画名登记在 `assets.json` 的 `rangedEnemy.animations`，子弹出膛点取骨架里的 `rangedEnemy.muzzleBone`。`ClanRanged` 美术默认朝左，预制体与菜单生成时用 `SkeletonAnimation.initialFlipX = true` 校正，之后仍由 `EnemyAgent` 的 `visual.localScale.x` 翻面朝向玩家。敌方子弹用圆形白片染红（`bullet.json` 的 `enemyColor`/`enemyScale`），光晕与拖尾按 `effects.json` 的 `enemy*` 参数调淡。
- **刷新复活门控**（`EnemyAgent` + 两个视图）：敌人刚实例化时 `IsReviving = true`；`EnemyAgent.Start` 从 Spine 骨架取 `assets.json` 中 `meleeEnemy.animations.revive` / `rangedEnemy.animations.revive` 登记的动画时长（默认都是 `Revive`），在 `Update` 里倒计时。这期间 `FixedUpdate` 不向大脑要意图（刚体速度保持 0），视图 `Start` 先播 `Revive` 且忽略中途播出的状态事件；倒计时结束调用 `OnReviveFinished` 广播 `StateChanged`，从这一刻起才进入原有 AI 循环。复活门控不写进 `Core/Ai`，状态机保持原样。对象池复用时 `EnemyAgent.ResetForReuse()` 会重新启用碰撞体、清零刚体速度、清除减速状态、还原视觉朝向与缩放、重置 `IsReviving` 并调用子类 `ResetBehavior()` 重建大脑，然后广播 `Reused` 让视图清空轨道、回到 setup pose、重置闪色并重新播 `Revive`。
- **玩家死亡脱战**（`EnemyAgent` + 两种敌人）：`EnemyAgent.TryGetSenses` 每物理帧先读取 `_player.IsDead`；玩家刚由存活变为死亡时，先清零刚体速度并调用 `ResetBehavior()` 重建大脑，再调用 `OnPlayerDied()` 由子类广播 `StateChanged(State)`，视图立刻从攻击/瞄准切回 `Run`/`Idle`。近战 `ResetBehavior()` 用 `SpawnPosition.x` 作为巡逻原点（首次 `Start` 与对象池 `ResetForReuse` 时更新为本次刷新的出生位置），从当前位置往出生点附近走；远程新大脑为 `Scan`，原地待机。重置只是清空 AI 运行期状态，不会把敌人瞬移回出生点。之后 `HasPlayer` 为 false，大脑不追击、不瞄准、不生成攻击；已射出的敌方子弹保持原速继续飞行。玩家死亡期间若敌人尚在 `Revive`，复活结束后同样进入初始行为；`ResetForReuse` 会把死亡标记初始化为玩家当前是否已死亡，避免复用后补发状态事件。同一场景若未来支持玩家复活，`IsDead` 变回 false 后敌人可重新感知玩家。

## 3. 感知与意图的契约

`Assets/Scripts/Core/Ai/EnemySenses.cs`（Game 层填，大脑只读）：

| 字段 | 含义 |
| --- | --- |
| `HasPlayer` | 场景里是否有一个可被感知的存活玩家：`EnemyAgent.Start` 找 `PlayerController`，找不到或玩家 `IsDead` 时为 false；死亡时敌人会先脱战重置 |
| `SelfX` / `SelfY` | 自己的位置 |
| `PlayerX` / `PlayerY` | 玩家位置 |
| `PlayerDistance` | 两者距离（`Vector2.Distance`） |
| `DeltaX` | `PlayerX - SelfX`，判断朝左还是朝右 |
| `DeltaY` | `PlayerY - SelfY`，判断玩家在纵深的哪一侧 |

`Assets/Scripts/Core/Ai/EnemyIntent.cs`（大脑吐，Game 层执行）：

| 字段 | 含义 |
| --- | --- |
| `MoveX` | 这一帧想要的水平速度（正右负左，0 表示不横向动） |
| `MoveY` | 这一帧想要的纵向（纵深）速度（正上负下，0 表示不纵向动） |
| `Facing` | 想朝哪边（1 右 / -1 左），`EnemyAgent` 用它翻 `visual.localScale.x` |
| `Attack` | 这一帧发生一次近战命中（近战扑击用） |
| `Shoot` | 这一帧开一枪（远程用） |

`Attack` / `Shoot` 都是**一次性脉冲**：只在满足条件的那一帧为真，执行方不要缓存它。

## 4. 近战敌人：巡逻 → 追击 → 前摇 → 扑击 → 硬直

```
        ┌──────── 玩家离开 loseRadius ────────┐
        ▼                                     │
   ┌─────────┐  看见玩家   ┌─────────┐  进入攻击距离  ┌────────┐
   │ Patrol  │ ─────────► │  Chase  │ ────────────► │ Windup │
   └─────────┘            └─────────┘               └────────┘
        ▲                      ▲                         │ 计时到
        │  硬直结束且看不见玩家  │  硬直结束且还看得见        ▼
   ┌────────┐                  │                    ┌────────┐
   │Recover │ ─────────────────┘◄───────────────────│ Lunge  │
   └────────┘       （只回 Chase）                    └────────┘
        ▲                                                   │ 计时到
        └───────────────────────────────────────────────────┘
```

| 状态 | 做什么 | 关键参数 |
| --- | --- | --- |
| `Patrol` | 朝当前方向以 `patrolSpeed` 走；走到 `出生点 ± patrolRange` 先掉头再走（避免在边界反复抖） | `patrolSpeed`、`patrolRange` |
| `Chase` | 沿「自己→玩家」的单位方向，以 `chaseSpeed` 在平面内八方向追击（斜向总速度不变）；`PlayerDistance <= attackRange` 进前摇；超过 `loseRadius` 放弃回巡逻 | `chaseSpeed`、`attackRange`、`loseRadius` |
| `Windup` | 站住不动，`windupTime` 秒后扑出去（给玩家反应时间） | `windupTime` |
| `Lunge` | 以前摇结束时锁定的「敌人→玩家」方向、按 `lungeSpeed` 冲 `lungeTime` 秒；途中第一次进到 `hitRadius` 时置一次 `Attack` | `lungeSpeed`、`lungeTime`、`hitRadius` |
| `Recover` | 站住 `cooldown` 秒（硬直），结束后还看得见就回 `Chase`，否则回 `Patrol` | `cooldown` |

**多只近战敌人不重叠**：`MeleeEnemy` 每物理帧在 AI 意图之后、写刚体速度之前做一次分离——遍历场景里所有存活的敌人（`EnemyAgent.ActiveAgents`），对每个距离小于 `separationRadius` 的邻居，按重叠程度把本敌人朝远离邻居的方向推开，单个敌人的总推力上限为 `separationSpeed`；完全重合时按实例 ID 左右分开。分离只改速度，不改状态机，也不影响命中判定。

设计取舍：

- **发现半径与追丢半径分开**（`detectRadius` 5 < `loseRadius` 8）。只用半径会在这个圈边上来回切换状态（追一步、丢一步），加迟滞后就稳定了。
- **追击速度比玩家慢**（3.4 < 玩家 5），靠「前摇 + 扑击」补最后一段距离，避免敌人粘着玩家跑。
- **扑击只命中一次**（`_hitThisLunge`），否则一次扑击会连续扣血。
- 扑击结束一律先进 `Recover`，不会「扑空立刻再扑」。

## 5. 远程敌人：扫描 → 瞄准 → 开火 → 冷却

```
   ┌────────┐  看见玩家   ┌──────┐  计时到   ┌──────┐  连发打完   ┌──────────┐
   │  Scan  │ ─────────► │ Aim  │ ────────► │ Fire │ ─────────► │ Cooldown │
   └────────┘            └──────┘           └──────┘            └──────────┘
        ▲                    │                                   │
        │                    │ 看不见玩家                          │ 冷却结束且看不见
        └────────────────────┴───────────────────────────────────┘
                        （冷却结束且还看得见 → 回 Aim）
```

| 状态 | 做什么 | 关键参数 |
| --- | --- | --- |
| `Scan` | 站住待机；玩家进 `detectRadius` 才转身进瞄准 | `detectRadius` |
| `Aim` | 站住，持续朝玩家转身；`aimTime` 秒后开火；中途看不见玩家就回扫描 | `aimTime` |
| `Fire` | 按 `shotInterval` 间隔依次打出 `shotsPerAttack` 发子弹（每发置一次 `Shoot`）；最后一发后转冷却 | `shotsPerAttack`、`shotInterval` |
| `Cooldown` | 站住等 `fireCooldown`；结束后还看得见就回瞄准，否则回扫描 | `fireCooldown` |

- 瞄准期间**一直跟着玩家转**；连发时每一发也都朝开火瞬间玩家所在的位置直线飞，所以玩家横向跑动不会让第一发打偏，但纵向（W/S）跑动或两发之间移动会让后续子弹打偏。
- 子弹速度 `bulletSpeed` 12，比玩家的 22 慢，留出反应时间。
- 每一发开火时 `RangedEnemy.Shoot` 都用骨架里 `Gun_Muzzel` 骨骼的世界坐标作为子弹起点；找不到骨骼时退回敌人根节点位置并报错。`Aim` 阶段已经按玩家方位起播对应的 `Attack_Shoot_*`，整轮连发期间枪口保持抬起，所以每一发读到的都是抬好枪的枪口位置。

## 6. 数值表（`enemies.json`）

改这个文件就是改手感；改完退出 Play 再进（`ContentLoader.Current` 有静态缓存）。

| 字段 | 默认 | 说明 |
| --- | --- | --- |
| `hitColor` | `(1, 0.55, 0.55)` | 受击时精灵被染成的颜色（要够亮才看得出闪） |
| `hitFlashDuration` | 0.1 | 受击闪色持续秒数 |
| `melee.maxHealth` | 3 | 挨几发玩家子弹死 |
| `melee.damage` | 20 | 每次扑击命中玩家的原始伤害（结算时按玩家当前防御力减免） |
| `melee.patrolSpeed` | 1.2 | 巡逻速度 |
| `melee.chaseSpeed` | 3.4 | 追击速度 |
| `melee.patrolRange` | 3.0 | 巡逻半径（以出生点为中点） |
| `melee.detectRadius` | 5.0 | 发现玩家的距离 |
| `melee.loseRadius` | 8.0 | 追丢的距离（必须 ≥ 发现距离） |
| `melee.attackRange` | 1.3 | 进这个距离就起手 |
| `melee.hitRadius` | 1.6 | 扑击途中进这个距离算命中（必须 ≥ 攻击距离） |
| `melee.windupTime` | 0.25 | 前摇秒数 |
| `melee.lungeSpeed` | 7.0 | 扑击速度 |
| `melee.lungeTime` | 0.18 | 扑击持续秒数 |
| `melee.cooldown` | 0.8 | 扑完的硬直秒数 |
| `melee.separationRadius` | 1.2 | 与其他敌人保持的最小中心距离（米） |
| `melee.separationSpeed` | 4.0 | 敌人互相推开的最大速度（米/秒） |
| `ranged.maxHealth` | 2 | 挨几发死 |
| `ranged.damage` | 40 | 每发子弹命中玩家的原始伤害（发射时写入该发，结算时按玩家当前防御力减免） |
| `ranged.detectRadius` | 8.0 | 开火视野 |
| `ranged.aimTime` | 0.35 | 瞄准前摇 |
| `ranged.fireCooldown` | 1.2 | 整轮连发打完后的冷却 |
| `ranged.shotsPerAttack` | 2 | 每次攻击连发的子弹数 |
| `ranged.shotInterval` | 0.2 | 连发时相邻两颗子弹的间隔（秒） |
| `ranged.bulletSpeed` | 12.0 | 敌方子弹速度 |
| `deathDelay` | 0.15 | 死掉到消失的延迟（播闪色的时间） |

### 刷怪参数（`spawn.json`）

| 字段 | 默认 | 说明 |
| --- | --- | --- |
| `regionCount` | 4 | 整张地图横向等分成的区域数（整数） |
| `initialEnemyRegions` | [1, 3] | 开局就存在敌人的区域下标列表（0 开始；默认第 2、4 区；`[]` 表示没有初始敌人；下标不能越界或重复） |
| `followUpExcludedRegions` | [0] | 清空后不再追加后续波次的区域下标列表（0 开始；默认第 1 区；清空这些区域里的任意波次后不再排追加倒计时；`[]` 表示所有区域都按 `followUpWaveCount` 追加；下标不能越界或重复） |
| `enterDelay` | 0.6 | 进入区域后连续停留多久开始刷一波（秒） |
| `nextWaveDelay` | 1.5 | 一波敌人被全部消灭后，隔多久在玩家当时所在区域刷下一波（秒） |
| `followUpWaveCount` | 2 | 除排除区域外，每个区域的第一波被消灭后最多再追加多少波（整数，0 表示不追加） |
| `followUpSpawnRadius` | 5 | 追加波落点距玩家的最大距离（世界单位；0 表示不限制；大于 0 时不能小于 `playerSafeRadius`；第一波不受此限制） |
| `viewportPaddingX` | 0.8 | 追加波落点距相机画面左右边缘的最小距离（世界单位，0 表示可贴边） |
| `viewportPaddingY` | 1.0 | 追加波落点距相机画面上下边缘的最小距离（世界单位，0 表示可贴边） |
| `meleeMin` / `meleeMax` | 2 / 3 | 每波近战数量下限/上限 |
| `rangedMin` / `rangedMax` | 1 / 2 | 每波远程数量下限/上限 |
| `spawnPaddingX` | 0.5 | 落点距区域左右边界的最小距离（世界单位） |
| `spawnPaddingY` | 0.3 | 落点距活动范围上下边界的最小距离（世界单位） |
| `minSpawnSpacing` | 1.5 | 同一波敌人落点之间的最小距离 |
| `playerSafeRadius` | 1.5 | 落点距玩家的最小距离 |

每个键的作用与取值范围也写在 `Assets/Resources/Content/data/README.txt`。预制体路径与 `Revive` 动画名登记在 `assets.json`。

## 7. 谁打谁：标签 + 接口

- **阵营**：`BulletSide.Player` 的子弹只对 `Enemy` 标签生效；`BulletSide.Enemy` 的只对 `Player` 标签生效。两边共用同一个子弹预制体（`Assets/Prefabs/Bullet.prefab`），阵营只改「打哪个标签」和目标速度。
- **对象池只作用于玩家子弹**：`PlayerController` 通过 `BulletPool` 复用玩家子弹，命中或寿命耗尽经 `Bullet.Finished` 回池失活；`RangedEnemy` 仍直接 `Instantiate` 并在 `Bullet.Finished` 无订阅者时照旧 `Destroy`，所以敌方子弹不进池。`BulletPool` 放在场景根节点 `BulletPool` 下，复用前由 `Bullet.ResetForReuse()` 清状态。
- **伤害结算**：子弹命中后先播命中特效，再 `GetComponentInParent<IDamageable>()?.TakeDamage(damage)`。`ShootableTarget`（靶子）、`EnemyHealth`（敌人）和 `PlayerController`（玩家）都实现这个接口，所以子弹不需要知道打的是谁；子弹阵营只决定打哪个标签。玩家收到伤害后由 `PlayerStatusMgr.ApplyDamage` 按 `max(1, 原始伤害 − 当前防御力)` 扣血。敌方原始伤害在 `enemies.json` 独立配置：近战 `melee.damage = 20`，在 `MeleeEnemy.HitPlayer` 命中时直接调用 `Player.TakeDamage(20)`（命中特效为空也结算）；远程 `ranged.damage = 40`，`RangedEnemy` 发射每发子弹时通过 `Bullet.Launch(..., damageOverride: tuning.damage)` 写入该发，`Bullet` 用本发 `_damage` 结算并在回池时清零，不改共享的 `bullet.json`（玩家普通/特殊子弹仍为 `damage = 1`，激光仍为 `laserDamage = 1`）。基础防御 10 时，近战扑击实扣 10、远程子弹实扣 30；F 护罩期间防御 40 时两者都夹到最低 1 点，护罩的减伤现在实际生效。1 技能激光是 `BulletSide.Player` 的特殊发射模式：命中目标时若实现 `ISlowable`（`EnemyAgent`）则先 `ApplySlow` 再扣 `bullet.json` 的 `laserDamage`，同一目标每次飞行只结算一次并继续穿透；靶子不实现 `ISlowable`，只受伤害。
- **标签名**：`GameTags.Enemy` / `GameTags.Player`，不散在代码里。
- **死亡**：`EnemyHealth` 扣到 0 → 关掉所有子碰撞体（不再挡子弹/被打）→ 广播 `Died` → 广播 `AnyDied`（供 `KillCounterMgr` 累加玩家击杀数）；`EnemyAgent` 收到后停住并关掉自己（不再跑 AI）；`MeleeEnemyView` / `RangedEnemyView` 收到后播 `Death`，按动画时长加 `deathDelay` 计时，到点调用 `EnemyAgent.NotifyDeathFinished()` 通知对象池回收（失活放回队列，不销毁）；复用前由 `EnemyAgent.ResetForReuse()` 重置状态。三者职责分开，互不知道对方做什么。
- **受击闪色为什么不用 `SpriteFlash`**：那个组件是「一次性特效」，`Awake` 里就调用 `Hide()` 把渲染器关掉（枪口火光、命中火花本来就该从不可见开始）。挂到敌人身上，敌人一进 Play 就整块看不见。敌人的闪色是「闪一下再恢复」，所以两个敌人视图各自记一个计时器，直接改骨架颜色（`Skeleton.SetColor`），到点换回原色。

## 8. 为什么这么设计

| 决定 | 理由 |
| --- | --- |
| 用有限状态机，不用行为树 | 每种敌人只有四五个状态、迁移条件都是「距离/计时」，行为树要多写一层组合与黑板，收益为零 |
| 状态机放 `Core`，不碰引擎 | 与玩家状态机同一条约定：逻辑层可离线推演、可单测；也符合规范里「逻辑层不碰画面表现层代码」 |
| 用 `EnemySenses`/`EnemyIntent` 传值，而不是让大脑直接拿 `Transform` | 一旦大脑能碰 `Transform`，测试就得先搭场景；传值让「喂一串数据、断言输出」成为可能 |
| 攻击/开火用「一次性脉冲」 | 状态机不知道执行方是每帧跑还是每物理帧跑，用脉冲能保证每次攻击（连发时每一发）只结算一次 |
| 敌人组件继承 `EnemyAgent` | 刚体设置、朝向翻转、感知采集、死亡停机这些是两种敌人共用的，抽出来只留「挑哪个大脑」的差异 |
| 敌人用菜单生成 | 骨架连线、碰撞体尺寸、场景摆放一次成型且可复现；手摆漏一个引用就要靠猜。换正式素材时只改 `EnemySetup` 里登记的路径与缩放，重跑即可。现在菜单重建的是 `Assets/Resources/Prefabs/Enemies/` 下的预制体，场景里只保留 `Enemies` 容器和 `EnemyWaveDirector` |
| 刷怪放 `Game/Enemies/EnemyWaveDirector`，预制体走 `ContentLoader.LoadPrefab` | 区域计时、随机落点、波次数量都是引擎侧的对象编排，不塞进 `Core/Ai`（大脑仍只管单个敌人的意图）；预制体路径登记在 `assets.json`，通过唯一的资源入口 `Resources.Load` 加载，符合「资源读取只出现在 `Framework/Content`」的约定，也避免把资源 key 写死在组件上 |
| 复活门控放 `EnemyAgent`，不进状态机 | 大脑只处理「感知→意图」，没有「还没出生/正在复活」的概念；在落地层用 `IsReviving` 倒计时挡住 `FixedUpdate`，播完再让大脑从初始状态跑，两种敌人状态机零改动。`Revive` 时长直接查 Spine 骨架，不新增一份「复活时长」数值，改动画即改时长 |
| 每个区域一局只刷一次，初始敌人区域用显式列表 | 用户补充规则：玩家经过且刷新过敌人的区域再次返回时不再刷新；部分区域开局就存在敌人，第 3 区改为玩家进入并连续停留满 0.6 秒后触发。用 `initialEnemyRegions`（0 开始下标，默认 `[1, 3]` 即第 2、4 区开局有敌人）控制哪些区域预刷初始波次，其余区域（默认第 1、3 区）进入停留触发；刷过的区域在 `EnemyWaveDirector` 里记为已消耗。相比起始下标，显式列表能表达「第 2、4 区初始、第 3 区触发」这种不连续组合；初始波次与进区域触发的波次共用同一套数量、落点和 `Revive` 流程，不额外维护「初始敌人」特殊路径 |
| 清空后的追加波次独立倒计时，只追加两波 | 用户确认：每个区域第一波清空后等 1.5 秒在玩家当时所在区域追加一波，追加波清空后同样再追加一波，每个第一波链只追加两波（`followUpWaveCount=2`）；多个波次先后清空各排各的倒计时（用户选择「各排各的倒计时」）。时间和次数进 `spawn.json` 便于试玩；导演用波次列表轮询 `EnemyHealth.IsDead` 判定清空，不反向依赖视图销毁；刷怪目标在倒计时结束时按玩家当前 x 重新取区域，玩家不在活动范围内时退回该波原来所在区域。追加波还要在玩家周围且保证玩家当下能看到：倒计时结束时取 `Camera.main` 的可见世界矩形并向内缩 `viewportPaddingX/Y`，与玩家当前所在区域求交，再限制在玩家 `followUpSpawnRadius` 内；第一波保持原规则（整块区域随机），不受画面与半径限制 |
| 第 1 区的第一波清空后不再追加后续敌人 | 用户（2026-12-31）要求当前地图（第一张地图）的第一个区域第一波清空后不再刷新追加敌人。用 `spawn.json` 的 `followUpExcludedRegions`（0 开始的区域下标列表，默认 `[0]` 即第 1 区）显式配置；`EnemyWaveDirector.UpdateClearedWaves` 在移除清空波次后排倒计时前，按该波次的 `Region` 判断是否在排除列表里，命中则直接跳过（不产生 `PendingWave`），其余区域仍按 `followUpWaveCount` 追加。用列表而不是把「第 1 区」写死在代码里，方便以后多张地图各自配置；只改判定入口，不动第一波生成、清场检测、倒计时和对象池 |
| 玩家死亡后敌人脱战回初始状态 | 用户要求「玩家角色进入死亡状态后，所有敌人解除对玩家的攻击锁定，恢复到初始状态」。选择在敌人基类 `EnemyAgent.TryGetSenses` 中按 `PlayerController.IsDead` 边沿检测，而不是让玩家反过来遍历敌人：不新增场景引用、事件订阅生命周期或对象池清理；检测到死亡后直接重建现有大脑以清空前摇/连发/冷却/扑击锁存等运行期状态，子类广播状态让视图立即退出攻击动画；感知层继续传 `HasPlayer=false` 防止再次锁定。近战保留出生点作为巡逻中心以便走回初始巡逻区域，但不瞬间改位置；远程原地回 `Scan`。无新增可调数值、JSON 字段或资源键 |
| 敌人对象池复用，死亡不销毁 | 用户反馈刷怪卡顿掉帧，要求用对象池：`EnemyPool` 按预制体维护失活敌人队列，刷怪优先 `Rent` 复用并重置状态，队列为空才实例化；死亡动画 + `deathDelay` 播完由视图调用 `NotifyDeathFinished`，池 `Return` 失活入队。复用需要重置血量/碰撞体、刚体速度、朝向与视觉缩放、大脑与状态、Spine 动画轨道与闪色，分别落在 `EnemyHealth.ResetForPool`、`EnemyAgent.ResetForReuse`/`ResetBehavior`、视图 `HandleReused`；`Reused`/`DeathFinished` 事件保持视图与逻辑解耦 |
| 玩家子弹也走对象池，敌方子弹暂不池化 | 连射时玩家子弹频繁生成与销毁，`BulletPool` 按预制体维护队列，`Rent` 优先复用并 `ResetForReuse`，子弹经 `Finished` 事件回池；敌方子弹单轮只有两发且冷却较长，暂不纳入池，保持 `RangedEnemy` 简单。`Bullet` 对无订阅者保留销毁兜底，因此两边共用同一预制体和脚本 |
| 激光复用 `Bullet` 预制体/对象池，减速走 `ISlowable` | 1 技能激光在 `Bullet` 预制体上使用独立 `laserSprite`（`Assets/ArtRes/VFX/Q_laser_bullet.png`），仍复用同一 `Bullet` 预制体/对象池，不改碰撞与穿透逻辑；激光仍是 `BulletSide.Player`，`OnTriggerEnter2D` 用 `HashSet` 去重后穿透结算，寿命到才回池。减速接口由 `EnemyAgent` 实现，同时乘到 AI 时间步进、刚体速度与 Spine 动画 `TimeScale`，不改 `Core/Ai` 大脑；视图只订阅 `SlowChanged` 调当前轨道速度，保持逻辑与表现解耦 |

## 9. 怎么加第三种敌人

1. 在 `Assets/Scripts/Core/Ai/` 写一个 `XxxEnemyBrain`：构造拿 `XxxEnemyTuning`，`Tick(float dt, EnemySenses senses)` 返回 `EnemyIntent`。只算「想干什么」。
2. 在 `Core/Model/EnemyTuning.cs` 加 `XxxEnemyTuning` 字段与 `Validate` 检查，`enemies.json` 加同名段，`tools/verify-content.ps1` 的 schema 与区间检查同步加。
3. 在 `Assets/Scripts/Game/Enemies/` 写 `XxxEnemy : EnemyAgent`：override `ResetBehavior()` 里 `new XxxEnemyBrain(...)`（首次 `Start` 与对象池复用都会调用），`FixedUpdate` 里 `TryGetSenses` → `Tick` → `ApplyIntent`，需要的话落实 `Attack`/`Shoot`；override `ReviveAnimationName` 指向 `assets.json` 里登记的复活动画。需要额外表现时 override `OnPlayerDied()` 广播该敌人的 `StateChanged`（基类已完成清速与 `ResetBehavior()`）。预制体放到 `Assets/Resources/Prefabs/Enemies/`，在 `assets.json` 加 `prefab` 与 `animations.revive`，记得挂 `EnemyHealth`（`kind` 要加枚举值）、对应的视图组件（`MeleeEnemyView` / `RangedEnemyView` 或新的 Spine 视图）和 `RangedEnemy.StateChanged` 之类的事件源；视图需订阅 `EnemyAgent.Reused` 在复用后重置动画状态，死亡计时到点调用 `NotifyDeathFinished()` 回池；最后在 `EnemyWaveDirector` 与 `spawn.json` 里登记这种敌人的波次数量。

## 10. 已知限制

- **直线追**：沿平面直线朝玩家走（八方向，不寻路），没有绕障、不会跳平台；活动范围只有纵向带子，玩家被夹在里面，敌人没有单独的区域约束。
- **外观尺寸**：近战视觉缩放 `0.73`（约 1.78 米高，略矮于玩家 1.92 米），远程视觉缩放 `0.56`（约 1.77 米高，与近战同一量级）；Scene 视图里能直接看到近战/远程的发现/追丢/攻击范围圈与指向玩家的检测射线（黄色发现、淡黄追丢、红色攻击距离、淡红命中半径；射线红色表示当前在发现半径内，灰色表示范围外）。
- **一套参数**：每种敌人只有一份数值，不能在同一关放「弱一点/强一点」的同种敌人。
- **玩家会死但没有重开**：玩家有血量与受击扣血（HUD 同步，按 `max(1, 原始伤害 − 防御力)` 减伤，近战扑击原始伤害 20 点、远程每发子弹原始伤害 40 点，由 `enemies.json` 的 `melee.damage` / `ranged.damage` 配置，基础防御 10 时分别实扣 10 / 30，护罩期间防御 40 时均实扣 1；F 2技能护罩把防御力 +30，并在护罩期间把近战/远程敌人的身体碰撞盒逐帧平滑挤出并阻挡在护罩圆外——与护罩相交的敌人不会瞬移，远程敌人被挤出后停在新位置，敌方子弹不受影响，护罩结束即放行；不免疫伤害、不控制、不反击）。生命值归零后玩家进入 `PlayerDeadState`，停止操控并单次播放 `Die`，护罩关闭；所有存活敌人解除目标锁定并回到初始行为（近战回出生点附近巡逻、远程回到 Scan 待机，不再对死亡玩家发动新攻击；已射出的子弹继续按原轨迹飞行）。没有受击硬直、无敌帧、失败结算、复活与重开；近战扑击没有击退。
- **敌人只有两种死法**：玩家子弹（`BulletSide.Player` 的普通/特殊/贯穿激光，打 `Enemy` 标签）和玩家近战（`PlayerController.MeleeStrike` 的身前盒子）。两者都走 `IDamageable`，扣的是 `EnemyHealth` 同一份血。
- **减速不改变敌方子弹**：激光减速只作用于敌人自身的 AI、移动和攻击动画；已射出的敌方子弹仍按原速度飞行，减速也不会叠加多层倍率（重复命中取更小倍率与更长计时，到期统一恢复）。减速期间敌人身上的 `Bullet_Q_VFX` 闪电只是表现：同一套 `EnemySlowVfxPool` 队列复用，动画播完自动重播，死亡或回池即隐藏；显示时把其全部子渲染器设为与敌人同排序层且 `sortingOrder = 敌人启用渲染器最高值 + 1`（当前 1 → 2），因此盖在敌人贴图之上、玩家子弹与命中特效之下，不改共享预制体的默认排序。
- **动画有限**：近战已接 ClanMelee 的 Spine 动画（Run 放慢当移动、Attack_1 当前摇/扑击、Death 当死亡），但前摇→扑击→硬直共用同一段 Attack_1，没有单独的扑击动作；远程已接 ClanRanged 的 Spine 动画（Idle / Attack_Shoot_1~3 / Death），进入瞄准时按玩家方位在 Attack_Shoot_1/2/3 中三选一，它们同时承担抬枪前摇与开火后坐，没有单独的受击动作；朝向翻转仍靠 `visual.localScale.x` 镜像，ClanRanged 默认朝左由 `initialFlipX = true` 校正。
- **近战受击/移动没有额外动作**：没有受击硬直动画、没有转身/停步动画；待机只回 Idle。
- **远程不会走位**：站着不动，玩家绕到背后也只是转身继续打。
- **区域刷怪是简单规则**：地图只按横向等分（默认 4 区），刷出后敌人不限定在本区域活动，会按各自 AI 直线追击；每个区域的第一波一局只刷一次（默认第 1、3 区进入并连续停留 0.6 秒触发，第 2、4 区开局就有初始敌人）；默认第 1 区的第一波清空后不追加敌人（`followUpExcludedRegions = [0]`），其余区域第一波被清空后隔 1.5 秒在玩家当时所在区域、当前相机画面窗口内、玩家周围 `followUpSpawnRadius` 内追加一波，追加波清空后再追加一波，每个第一波链共追加 2 波；多个波次清空会各排各的倒计时，可能叠加；没有同时存活上限，也没有清场/按区域重置机制。追加波的画面限制依赖运行时存在可用相机；极端配置（区域与画面无交集、半径小于安全距离等）下会退回区域/候选点，不能同时保证全部限制（默认配置不会触发；`followUpSpawnRadius` 小于 `playerSafeRadius` 会被校验拦下）。场景里不预摆敌人，若在编辑器里手动往 `Enemies` 下拖敌人，Play 时会和动态刷出的混在一起（验收请用菜单重建场景）。
- **复活只是等待 + 对象池复用**：`Revive` 播完前敌人不移动、不瞄准、不攻击，但已经可以被玩家打（刚体与碰撞体是启用的）；死亡后不会再次复活，实例在死亡动画播完后失活回到对象池，下一波作为全新敌人复用并重新播 `Revive`。池里保留的失活实例不设上限（数量等于历史峰值同屏敌人数）。
