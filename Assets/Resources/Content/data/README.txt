ZeroWalker 内容数据说明
========================

本目录的 *.json 是游戏所有可调数值的数据表，由 Framework/Content/ContentLoader
用 LitJson 读取（Resources.Load）。JSON 本身不允许写注释，所以各文件与字段的说明
统一收录在本文件中；改数值时请对照本说明。

目录：
  animation.json  Spine 动画播放参数（动作过渡与移动动画速度）
  arena.json      玩家可行走区域的纵向范围
  assets.json     资源 key 登记表（Spine 骨骼名、动画名、事件名）
  bullet.json     子弹的飞行与外观数值
  camera.json     2D 相机跟随参数（CameraFollow2D 读取）
  effects.json    纯表现类特效参数（枪口火光、命中闪光）
  enemies.json    两种敌人的属性数值
  input.json      玩家键位表
  muzzle.json     枪口位置的兜底参数
  player.json     玩家移动、冲刺、近战与瞄准的可调数值
  spawn.json      区域划分与波次刷怪的规则（敌人实例由 EnemyPool 对象池复用）
  target.json     可被击中的靶子的数值
  ui.json         屏幕 UI 的尺寸参数

--------------------------------------------------------------------
animation.json —— Spine 动画播放参数（动作过渡与移动动画速度）
--------------------------------------------------------------------
作用：控制动作之间切换的平滑程度、玩家/近战敌人的移动动画播多快、远程敌人按方位切换攻击动画的角度阈值，以及 1 技能动画的最长播放时间；改这里即可调整动画观感。
  defaultMix           动作之间的默认过渡（混合）时间，单位秒；0 表示直接切换
  moveTimeScale        Blitz 的 Move 动画播放速度倍率，1 = 原速；只改动画速度，不改位移速度
  meleeMoveTimeScale   近战敌人的移动动画（Run）播放速度倍率（小于 1 即放慢），只改动画速度，不改位移速度
  rangedVerticalAimAngle 远程敌人攻击动画判定为「上/下」的扇形半角（度，从正上/正下方算起，0–90，默认 45）：
                       玩家在该角度内时播 shootUp/shootDown，其余方位播 shootSide（进入 Aim 时选定）
  skill1MaxDuration   1 技能 Skill_01 动画的最长播放时间（秒，0.1–5，默认 0.5）：
                       原动画比它长时按「原时长 ÷ 该值」等比加速，播完后玩家立刻恢复行动；
                       原动画比它短时保持原速，不会为了凑满时间而放慢

--------------------------------------------------------------------
arena.json —— 玩家可行走区域的纵向范围
--------------------------------------------------------------------
作用：限定玩家在背景高度方向上的活动范围（横向就是整张地图宽度，不在这里配）。
值按单块背景高度的比例填写：0 = 背景底边，1 = 背景顶边。
  minY  下边界（相对单块背景高度的比例）
  maxY  上边界（相对单块背景高度的比例，必须大于 minY）

--------------------------------------------------------------------
assets.json —— 资源 key 登记表（Spine 骨骼名、动画名、事件名）
--------------------------------------------------------------------
作用：「用名字找资源」的 key 统一登记在这里，换资源只改这张表，代码里不裸写字符串。
  spine                 玩家角色（Blitz）的 Spine 资源 key
    muzzleBone          枪口骨骼名；骨架里找不到时退回 muzzle.json 的 fallbackOffset
    aimBone             瞄准时带动枪口转动的骨骼名（枪口绕它转）
    animations          Blitz 用到的动画名与事件名
      idle                待机动画名
      move                移动动画名（冲刺也用它）
      attackBegin         连射起手动画名
      attackLoop          连射循环动画名
      attackEnd           连射收尾动画名
      attackEvent         Attack_Loop 中标记「开火」的 Spine 事件名
      die                 死亡动画名
      start               开场动画名
      skill01             技能 1 动画名
      skill02             技能 2（近战挥砍）动画名
  meleeEnemy            近战敌人（ClanMelee 骨架）的 Spine 资源 key
    prefab              近战敌人预制体相对 Assets/Resources 的路径（不带 .prefab），运行时刷怪从这里加载
    animations          近战敌人用到的动画名
      idle                待机动画名（攻击播完后回到它）
      move                移动动画名（巡逻与追击共用；播放速度由 animation.json 的 meleeMoveTimeScale 控制）
      attack              攻击动画名（从前摇开始播放，覆盖扑击与硬直）
      die                 死亡动画名（播完后按 enemies.json 的 deathDelay 延迟回收进对象池，失活保留、不销毁）
      revive              刚刷新时播放的复活动画名；没播完不会执行 AI 移动与攻击
  rangedEnemy           远程敌人（ClanRanged 骨架）的 Spine 资源 key
    prefab              远程敌人预制体相对 Assets/Resources 的路径（不带 .prefab），运行时刷怪从这里加载
    muzzleBone          枪口骨骼名；子弹从这里出膛，骨架里找不到时退回敌人根节点位置
    animations          远程敌人用到的动画名
      idle                待机动画名（扫描与冷却时使用）
      shootUp             玩家在正上方（或靠近正上方）时的开火动画名（瞄准时起播一次，自带抬枪）
      shootSide           其余方位时的开火动画名（瞄准时起播一次，自带抬枪）
      shootDown           玩家在正下方（或靠近正下方）时的开火动画名（瞄准时起播一次，自带抬枪）
      die                 死亡动画名（播完后按 enemies.json 的 deathDelay 延迟回收进对象池，失活保留、不销毁）
      revive              刚刷新时播放的复活动画名；没播完不会执行 AI 瞄准与开火
                         方位阈值见 animation.json 的 rangedVerticalAimAngle；开火时子弹从枪口出膛，开火动画播完回待机

--------------------------------------------------------------------
bullet.json —— 子弹的飞行与外观数值
--------------------------------------------------------------------
作用：控制子弹飞多快、能飞多久、打多少伤害，以及普通/特殊/敌方/激光子弹的颜色与大小。
  speed          飞行速度（米/秒）
  lifeTime       存活时间（秒），到时结束；玩家子弹经 BulletPool 失活回池，敌方子弹销毁
  damage         玩家普通/特殊子弹的默认命中伤害；远程敌人发射时用 enemies.json 的 ranged.damage 覆盖该发伤害
  normalColor    普通子弹颜色（RGBA，各通道 0–1）
  specialColor   特殊子弹（蓄力弹）颜色（RGBA，各通道 0–1）
  specialScale   特殊子弹的缩放倍数（1 = 原大小）
  enemyColor     敌方子弹颜色（RGBA，弹体为白色圆片，染成此色）
  enemyScale     敌方子弹的缩放倍数（1 = 原大小）
  laserSpeed     1 技能激光的飞行速度（米/秒，默认 40）
  laserLifeTime  激光最长存活时间（秒，默认 1.5），到时结束并回池
  laserDamage    激光命中单个敌人的伤害（默认 1）
  laserSlowFactor 激光命中后敌人的移动/攻击速度倍率（0.05–1，默认 0.35 = 降到 35%）
  laserSlowDuration 减速持续时间（秒，默认 3）；重复命中会刷新为更长的剩余时间
  laserColor     激光整体染色（RGBA，各通道 0–1，默认白色 = 保持 Q_laser_bullet.png 原画色彩）
  laserScaleX    激光沿飞行方向的缩放倍数（X 轴，默认 1；使用 bullet 预制体上的独立 laserSprite 贴图）
  laserScaleY    激光垂直于飞行方向的缩放倍数（Y 轴，默认 1）

--------------------------------------------------------------------
camera.json —— 2D 相机跟随参数（CameraFollow2D 读取）
--------------------------------------------------------------------
作用：控制相机相对目标的偏移、跟随平滑度与是否只做水平跟随。
  offset         相对目标的偏移（x 水平、y 垂直、z 相机深度，2D 相机 z 应为负）
  smoothTime     跟随平滑时间（秒），越小越跟手
  lockY          是否锁定 Y 轴（true = 只跟随水平方向）

--------------------------------------------------------------------
effects.json —— 纯表现类特效参数（枪口火光、命中闪光、子弹光效、玩家阴影）
--------------------------------------------------------------------
作用：控制闪光特效持续多久、缩放变化、染色与销毁延迟，子弹飞行光效和玩家脚下阴影；不影响伤害判定。
  muzzleFlash                   枪口火光（星芒层）
    duration                      持续时间（秒）
    startScale                    起始缩放
    endScale                      结束缩放
  muzzleGlowFlash               枪口火光（光晕层，与星芒层同时播放）
    duration                      持续时间（秒）
    startScale                    起始缩放
    endScale                      结束缩放
  hitFlash                      命中闪光（星芒层）
    duration                      持续时间（秒）
    startScale                    起始缩放
    endScale                      结束缩放
  hitGlowFlash                  命中闪光（光晕层，与星芒层同时播放）
    duration                      持续时间（秒）
    startScale                    起始缩放
    endScale                      结束缩放
  hitEffectTint                 命中特效的默认叠加色（RGBA，各通道 0–1）
  hitEffectDestroyDelay         命中特效在闪光结束后的额外保留时间（秒）
  bulletFx                      子弹飞行光效（光晕 + 拖尾，随子弹颜色染色）
    glowScale                     光晕子精灵相对子弹的缩放（x、y、z）
    glowAlpha                     光晕不透明度（0–1）
    trailScale                    拖尾子精灵相对子弹的缩放（x 为长度方向）
    trailOffset                   拖尾中心相对子弹的局部偏移（x 负值拖在身后）
    trailAlpha                    拖尾不透明度（0–1）
    enemyGlowScale                敌方子弹光晕缩放（z 不用；x/y 不等比可把软椭圆压成圆形光晕）
    enemyGlowAlpha                敌方子弹光晕不透明度（0–1）
    enemyTrailAlpha               敌方子弹拖尾不透明度（0–1）
  playerShadow                  玩家脚底阴影（参考近战敌人阴影的软椭圆，贴在 Player 根节点下）
    color                         阴影颜色（RGBA，各通道 0–1）
    scale                         阴影相对椭圆贴图的缩放（x 横向拉宽、y 纵向压扁）

--------------------------------------------------------------------
enemies.json —— 两种敌人的属性数值
--------------------------------------------------------------------
作用：控制近战敌人（巡逻/追击/扑击）与远程敌人（瞄准/开火）的血量、速度、视野、攻击节奏和受击表现。
  hitColor               受击闪色（RGBA，各通道 0–1）
  hitFlashDuration       受击闪色持续时间（秒）
  deathDelay             死亡后延迟多久回收进对象池（秒；回收后实例失活保留，再次刷新时重置状态并重播 Revive）
  melee                  近战型敌人：巡逻 → 追击 → 前摇 → 扑击 → 硬直
    maxHealth              血量
    damage                 每次扑击命中玩家造成的原始伤害（默认 20，范围 1–1000）；结算时按玩家当前防御力以 max(1, 原始伤害 − 防御力) 扣血
    patrolSpeed            巡逻速度（米/秒，只沿水平方向）
    chaseSpeed             追击速度（米/秒，二维平面内沿「自己→玩家」方向移动，斜向总速度不变）
    patrolRange            巡逻范围：以出生点为中心左右各多少米（只沿水平）
    detectRadius           发现玩家的半径（米，二维平面距离）
    loseRadius             追丢玩家的半径（米，不能小于 detectRadius）
    attackRange            进入扑击前摇的距离（米，二维平面距离）
    hitRadius              扑击命中判定半径（米，不能小于 attackRange）
    windupTime             扑击前摇时间（秒），给玩家躲避的窗口
    lungeSpeed             扑击速度（米/秒，沿前摇结束时锁定的「敌人→玩家」方向）
    lungeTime              扑击持续时间（秒）
    cooldown               扑击后的硬直/冷却时间（秒）
    separationRadius       与其他敌人保持的最小中心距离（米），进入后按重叠程度被推开
    separationSpeed        敌人互相推开的最大速度（米/秒），叠加在 AI 意图速度上
  ranged                 远程型敌人：站桩，进入视野后瞄准 → 连发开火 → 冷却
    maxHealth              血量
    damage                 每发子弹命中玩家造成的原始伤害（默认 40，范围 1–1000）；发射时写入该发子弹，结算时同样按玩家当前防御力以 max(1, 原始伤害 − 防御力) 扣血
    detectRadius           发现玩家的半径（米）
    aimTime                开火前瞄准时间（秒）
    fireCooldown           一次攻击（整轮连发）结束后的冷却时间（秒）
    shotsPerAttack         每次攻击连续发射的子弹数（正整数，默认 2）
    shotInterval           一次攻击中相邻两颗子弹的发射间隔（秒，必须大于 0）
    bulletSpeed            敌人子弹速度（米/秒，覆盖 bullet.json 的 speed）

--------------------------------------------------------------------
input.json —— 玩家键位表
--------------------------------------------------------------------
作用：运行时用这里的键位覆盖 PlayerControls.inputactions 中的默认绑定，换键只改这里。
值是 Input System 的按键名/鼠标键名（如 a、leftShift、space、leftButton、rightButton）。
  moveLeft        向左移动
  moveRight       向右移动
  moveUp          向上移动（纵深方向）
  moveDown        向下移动（纵深方向）
  dash            冲刺键（主）
  dashSecondary   冲刺键（备用，与 dash 等价）
  melee           2 技能键（保留近战攻击，同时进入反击防御状态）
  skill1          1 技能键
  attack          射击键（按住连射）
  aim             瞄准键（按一下切换瞄准模式：开启时显示准星、射击朝准星方向；再按一下关闭）

--------------------------------------------------------------------
muzzle.json —— 枪口位置的兜底参数
--------------------------------------------------------------------
作用：当骨架里找不到 assets.json 指定的枪口骨骼时，用这个相对偏移估算枪口位置。
  fallbackOffset  相对角色（Spine 节点）的局部偏移（x 向右、y 向上、z 深度；
                  骨骼名在 assets.json 的 spine.muzzleBone）

--------------------------------------------------------------------
player.json —— 玩家移动、冲刺、技能、防御与瞄准的可调数值
--------------------------------------------------------------------
作用：控制玩家走多快、冲刺多远/多久/冷却多久、技能冷却与护罩时长、防御力、近战伤害与范围、瞄准角度上限的开关。
  moveSpeed       水平（左右）移动速度（米/秒）
  moveSpeedY      纵深（上下）移动速度（米/秒）
  dashDistance    一次冲刺的总位移（米）
  dashDuration    冲刺持续时间（秒）
  dashCooldown    冲刺冷却时间（秒）
  moveDeadzone    移动输入死区（0–1）：输入长度不超过它视为没有移动
  maxHealth       玩家生命值上限（初始血量，一局开始时回满；默认 300，HUD 显示 current/max，当前每段 100 点）
  defense         玩家基础防御力（默认 10）。实际伤害 = max(1, 原始伤害 - 防御力)
  meleeDamage     2 技能第一次 Skill_02 的 OnAttack 命中造成的伤害
  meleeRange      近战判定盒长度（米，朝角色正面伸出）
  skill1Cooldown  1 技能冷却时间（秒，默认 6）；冷却期间按 Q 不会播放 Skill_01，UI 冷却遮罩在此时长内由 1 回落到 0
  skill2Cooldown  2 技能冷却时间（秒，默认 12）；冷却期间按 F 不会进入反击防御、不会播 Skill_02，UI 冷却遮罩在此时长内由 1 回落到 0
  skill2DefenseDuration 2 技能护罩持续时间（秒，默认 6；不能大于 skill2Cooldown）
  skill2DefenseBonus 护罩期间的额外防御力（默认 30，与其他防御力相加后参与减伤）
  skill2ShieldRadius 2 技能护罩的可见半径（米，默认 1.3，范围 0.1–20）；护罩画面与「护罩期间近战/远程敌人的碰撞盒不能进入护罩」共用这个值
  skill2ShieldCenterY 2 技能护罩圆心相对玩家根节点的高度偏移（米，默认 0.9，范围 -10–10）；护罩画面与敌人挤出/阻挡判定共用这个值
  skill2ShieldPushSpeed 护罩把已进入圆内的近战/远程敌人挤出去的速度（米/秒，默认 3，范围 0.1–20）；逐物理帧最多移动 速度×帧时长，不会瞬移，最坏约 0.54 秒离开；不受敌人减速影响
  limitAimAngle   是否启用瞄准角度限制（true/false，默认 false）。
                  false = 不限制，子弹朝准星指的实际方向飞（可朝正上方/正下方）；
                  true = 按 aimMaxAngle 限制在面向一侧的扇形内
  aimMaxAngle     启用 limitAimAngle 时的最大仰角/俯角（度，相对水平方向；仍须在 0–90 之间）
  aimFacingDeadzone 瞄准时准星相对玩家中心轴线的横向死区半宽（米，默认 0.25，范围 0–5）：
                  准星落在中心轴线 ±该值以内时一律优先朝右，超出后才按准星在左/右侧转身；
                  判定基准是玩家中心而不是枪口，避免枪口随朝向换边导致中心附近来回抽搐
  近战判定时刻由 Skill_02 动画的第一次 OnAttack 事件决定（一次技能最多结算一次伤害），不再是可调数值。

--------------------------------------------------------------------
spawn.json —— 区域划分与波次刷怪的规则
--------------------------------------------------------------------
作用：把整张地图横向等分成若干区域；initialEnemyRegions 列表里的区域开局就各刷一波初始敌人，
      其余区域在玩家进入并连续停留达到 enterDelay 后，在该区域内随机位置刷一波敌人
      （近战 meleeMin~meleeMax 名、远程 rangedMin~rangedMax 名）。
      每个区域一局只刷一次：初始就有敌人的区域和玩家触发刷过的区域，再次进入都不会再刷。
      每个区域的第一波被全部消灭后，除 followUpExcludedRegions 里的区域（默认第 1 区）外，
      隔 nextWaveDelay 在玩家当时所在区域追加一波敌人；追加的这波被清空后再隔 nextWaveDelay
      追加下一波，最多追加 followUpWaveCount 波；清空 followUpExcludedRegions 里的区域中的波次后
      不再排追加倒计时（默认第 1 区的第一波清空后不再追加敌人）。
      追加波的落点还要限制在当前相机画面窗口内（四周按 viewportPaddingX/Y 内缩）、且离玩家
      不超过 followUpSpawnRadius；第一波不受画面与周围半径限制，仍按所在区域随机。
      每清空一波独立排一个倒计时，多个第一波先后被清空会各自追加，不互相覆盖。
      敌人预制体路径登记在 assets.json 的 meleeEnemy.prefab / rangedEnemy.prefab。
      敌人实例由 EnemyPool 对象池管理：死亡动画与 deathDelay 播完后放回池队列并失活，不销毁；
      下次刷怪优先从池队列复用同预制体实例（重置血量、大脑、朝向、动画、闪色等状态后重新播 Revive），
      队列为空时才重新实例化。
  regionCount     整张地图横向等分成多少个区域（整数，至少 1；默认 4）
   initialEnemyRegions 开局就存在敌人的区域下标列表（0 开始的整数数组，从左到右；
                   默认 [1, 3]：第 2、4 区开局有敌人，第 1、3 区由玩家进入停留触发；
                   空数组 [] 表示所有区域都靠玩家进入触发；
                   每个下标必须在 0 到 regionCount-1 之间，且不能重复）
   followUpExcludedRegions 清空后不再追加后续波次的区域下标列表（0 开始的整数数组，从左到右；
                   默认 [0]：第 1 区的第一波清空后不再排追加倒计时；清空这些区域里的波次后
                   也不再继续追加；空数组 [] 表示所有区域都按 followUpWaveCount 追加；
                   每个下标必须在 0 到 regionCount-1 之间，且不能重复）
   enterDelay      进入区域后需要连续停留多久才刷怪（秒，默认 0.6）
   nextWaveDelay   一波敌人被全部消灭后，隔多久在玩家当时所在区域刷下一波（秒，默认 1.5）
   followUpWaveCount 除 followUpExcludedRegions 外，每个区域的第一波被消灭后最多再追加多少波（整数，默认 2；0 表示不再追加；
                   追加的波同样隔 nextWaveDelay 刷新，刷在倒计时结束时玩家所在的区域）
  followUpSpawnRadius 追加波的刷怪点距玩家的最大距离（世界单位，默认 5；0 表示不限制；
                  大于 0 时不能小于 playerSafeRadius；只在追加波生效）
  viewportPaddingX 追加波的刷怪点离相机画面左右边缘的最小距离（世界单位，默认 0.8；0 表示可贴边）
  viewportPaddingY 追加波的刷怪点离相机画面上下边缘的最小距离（世界单位，默认 1；0 表示可贴边）
  meleeMin        每波近战敌人数量下限（整数，0 表示可以没有）
  meleeMax        每波近战敌人数量上限（整数，必须不小于 meleeMin）
  rangedMin       每波远程敌人数量下限（整数，0 表示可以没有）
  rangedMax       每波远程敌人数量上限（整数，必须不小于 rangedMin）
  spawnPaddingX   刷怪点离所在区域左右边界的最小距离（世界单位，默认 0.5）
  spawnPaddingY   刷怪点离活动范围上下边界的最小距离（世界单位，默认 0.3）
  minSpawnSpacing 同一波内两个刷怪点之间的最小距离（世界单位，0 表示不要求）
  playerSafeRadius 刷怪点离玩家的最小距离（世界单位，0 表示不要求）

--------------------------------------------------------------------
target.json —— 可被击中的靶子的数值
--------------------------------------------------------------------
作用：控制靶子的血量、受击闪色、死亡表现，以及是否/多久后复活。
  maxHealth           血量
  hitFlashDuration    受击闪色持续时间（秒）
  hitColor            受击闪色（RGBA，各通道 0–1）
  respawn             死亡后是否自动复活
  respawnDelay        复活等待时间（秒）
  deathScale          死亡时的缩放倍数（1 = 原大小）

--------------------------------------------------------------------
ui.json —— 屏幕 UI 的尺寸与面板过渡参数
--------------------------------------------------------------------
作用：控制瞄准准星、战斗 HUD 预制体的初始布局（生成时读取）与面板淡入淡出时长；HUD 生成后的尺寸/位置/颜色以预制体为准。
  aimRingSize            准星外圈圆环直径（像素）
  aimDotSize             准星中心圆点直径（像素，不能大于 aimRingSize）
  panelFadeDuration      面板显示/隐藏的淡入淡出时长（秒，0 表示立即切换）
  hudHealthSegments      HUD 血量条分段数（整数，至少 1；默认 3，与 maxHealth 300 对应每段 100 点）
  hudHealthSegmentWidth  生成预制体时每段血量条的宽度初值（像素，默认 160）
  hudHealthSegmentHeight 生成预制体时每段血量条的高度初值（像素，默认 26）
  hudHealthSegmentGap    生成预制体时相邻血量段之间的间隙初值（像素，默认 6）
  hudStaminaBarWidth     生成预制体时冲刺体力条宽度初值（像素，默认 492）
  hudStaminaBarHeight    生成预制体时冲刺体力条高度初值（像素，默认 14）
  hudKillHoldDuration    击杀图标与计数显示后，无新击杀时保持多久再淡出（秒，默认 2；淡入淡出时长用 panelFadeDuration）
  hudKillIconPunchScale  击杀图标每次击杀时放大的峰值倍数（默认 1.25；1 表示不放大）
  hudKillIconPunchUpDuration   击杀图标放大到峰值所用时长（秒，默认 0.08）
  hudKillIconPunchDownDuration 击杀图标从峰值恢复到原大小所用时长（秒，默认 0.12）

  说明：HUD 的尺寸、位置、颜色与字号都保存在 `Assets/Resources/UI/GameHudPanel.prefab` 中；运行时 `GameHudPanel` 不再用表覆盖这些布局和样式，直接改预制体并保存后重新进 Play 即生效。`hudHealthSegments` 和上面 5 个尺寸字段只在生成预制体时作为初值读取：重跑菜单 `ZeroWalker/生成战斗 HUD（UGUI）` 会按这些值重建预制体，并覆盖在预制体上的手工修改。默认 `maxHealth=300`、`hudHealthSegments=3`，每段表示 100 点生命，三段按 160×3+6×2=492 与气力条等长；改 `maxHealth` 时按 `maxHealth / 100` 同步改 `hudHealthSegments` 并重跑菜单，才能保持每段 100 点。改完同样要退出 Play 再进（ContentLoader.Current 有缓存；生成前会先重新加载）。
