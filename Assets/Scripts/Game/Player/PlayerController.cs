using System;
using System.Collections.Generic;
using UnityEngine;
using ZeroWalker.Combat;
using ZeroWalker.Core.Model;
using ZeroWalker.Core.Rules;
using ZeroWalker.Framework.Content;
using ZeroWalker.Player.States;
using ZeroWalker.World;

namespace ZeroWalker.Player
{
    /// <summary>
    /// 玩家角色控制器（Blitz）。
    /// 负责：读取输入 -> 驱动有限状态机 -> 播放 Spine 动画 -> 八向移动/转向 -> 开枪。
    /// 具体状态行为在 States 目录下，每个状态自治地决定何时切换。
    /// 角色在桥面这条带子上移动：A/D 左右，W/S 纵深；没有重力和跳跃，
    /// 每物理帧结束时把位置夹进活动范围（ArenaBounds）。
    /// 可调数值不在这里写死，统一来自 Content/data/player.json。
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class PlayerController : MonoBehaviour, IDamageable
    {
        [Header("射击")]
        [Tooltip("子弹预制体（按住左键时，Attack_Loop 每次 OnAttack 事件出一发）")]
        [SerializeField] private Bullet bulletPrefab;

        [Header("引用（留空会自动查找）")]
        [SerializeField] private Rigidbody2D body;
        [SerializeField] private Transform visualRoot;
        [SerializeField] private SpineAnimationPlayer animationPlayer;
        [SerializeField] private PlayerInputReader inputReader;
        [SerializeField] private MuzzlePoint muzzle;

        [Header("场地（留空会自动查找场景里的 ArenaBounds）")]
        [SerializeField] private ArenaBounds arena;

        // ---- 状态机 ----
        private readonly StateMachine _machine = new StateMachine();

        /// <summary>冲刺冷却（纯逻辑计时器，见 Core/Rules/DashCooldown）。</summary>
        private readonly DashCooldown _dashCooldown = new DashCooldown();

        /// <summary>1 技能冷却（Q）。</summary>
        private readonly CooldownTimer _skill1Cooldown = new CooldownTimer();

        /// <summary>2 技能冷却（F，反击防御）。</summary>
        private readonly CooldownTimer _skill2Cooldown = new CooldownTimer();

        /// <summary>2 技能防护罩/防御加成的持续时间。</summary>
        private readonly CooldownTimer _skill2DefenseTimer = new CooldownTimer();

        public PlayerIdleState IdleState { get; private set; }
        public PlayerMoveState MoveState { get; private set; }
        public PlayerAttackState AttackState { get; private set; }
        public PlayerDashState DashState { get; private set; }
        public PlayerMeleeState MeleeState { get; private set; }
        public PlayerSkill1State Skill1State { get; private set; }
        public PlayerDeadState DeadState { get; private set; }

        private PlayerTuning _tuning;

        /// <summary>玩家子弹对象池（运行时创建，池根节点放在场景根下）。</summary>
        private BulletPool _bulletPool;

        /// <summary>瞄准用的主相机（懒取，见 TryGetAim）。</summary>
        private Camera _camera;

        // ---- 对外只读数据 ----
        public PlayerInputReader Inputs => inputReader;
        public SpineAnimationPlayer Animation => animationPlayer;
        public Rigidbody2D Body => body;
        public Transform VisualRoot => visualRoot;
        public MuzzlePoint Muzzle => muzzle;
        public StateMachine Machine => _machine;
        public ArenaBounds Arena => arena;

        /// <summary>玩家是否已死亡（血量归零）。</summary>
        public bool IsDead => PlayerStatusMgr.Instance.IsDead;

        /// <summary>玩家可调数值（来自 Content/data/player.json）。</summary>
        public PlayerTuning Tuning
        {
            get
            {
                if (_tuning == null)
                {
                    _tuning = ContentLoader.Current.player;
                }

                return _tuning;
            }
        }

        /// <summary>朝向：1 右，-1 左。</summary>
        public int Facing { get; private set; } = 1;

        /// <summary>
        /// 这一帧射击应当指向的世界方向（单位向量）。
        /// 瞄准模式开启时朝准星（player.json 的 limitAimAngle 为 true 时才夹进面向一侧的扇形），
        /// 否则朝面朝方向平射。
        /// 子弹和枪口朝向都取这一个方向，保证「枪指向哪、子弹就飞哪」。
        /// </summary>
        public Vector2 AimDirection
        {
            get
            {
                if (Inputs != null && Inputs.AimActive && TryGetAim(out var aim, out _))
                    return aim;

                return new Vector2(Facing >= 0 ? 1f : -1f, 0f);
            }
        }

        /// <summary>本次运行累计射出的子弹数（便于调试、UI 或音效统计）。</summary>
        public int ShotCount { get; private set; }

        /// <summary>本次运行累计射出的 1 技能激光数（只读，便于调试与验收）。</summary>
        public int LaserShotCount { get; private set; }

        /// <summary>玩家子弹池中当前可复用的失活子弹数量（只读，便于调试观察）。</summary>
        public int PooledBullets => _bulletPool != null ? _bulletPool.AvailableCount : 0;

        /// <summary>玩家子弹池实际创建的实例总数（含飞行中的与池中的，只读）。</summary>
        public int CreatedBullets => _bulletPool != null ? _bulletPool.CreatedCount : 0;

        /// <summary>
        /// 开火后广播：朝向 + 这一发的颜色。
        /// 枪口火光、音效、震动等表现订阅它；控制器本身不直接改任何表现状态，
        /// 这样加音效或换特效都不用动开火逻辑（见 AGENTS.md 硬约定「事件解耦」）。
        /// </summary>
        public event Action<int, Color> Fired;

        /// <summary>移动输入是否超过死区（含纵深，死区值来自 player.json 的 moveDeadzone）。</summary>
        public bool HasMoveInput => Inputs.Axis2D.sqrMagnitude > Tuning.moveDeadzone * Tuning.moveDeadzone;

        /// <summary>冲刺冷却是否已结束。</summary>
        public bool CanDash => _dashCooldown.IsReady;

        /// <summary>单次冲刺的持续时间（秒）。</summary>
        public float DashDuration => Tuning.dashDuration;

        /// <summary>冲刺时的水平速度（米/秒），由距离/时长换算。</summary>
        public float DashSpeed => Tuning.DashSpeed;

        /// <summary>剩余冲刺冷却时间（秒）。</summary>
        public float DashCooldownRemaining => _dashCooldown.Remaining;

        /// <summary>1 技能（Q）是否可用。</summary>
        public bool CanUseSkill1 => _skill1Cooldown.IsReady;

        /// <summary>2 技能（F）是否可用。</summary>
        public bool CanUseSkill2 => _skill2Cooldown.IsReady;

        /// <summary>2 技能的防护罩是否仍在持续（防御加成是否生效）。</summary>
        public bool IsCounterDefenseActive => !_skill2DefenseTimer.IsReady;

        /// <summary>当前防御力：基础防御，护罩持续期间再加上技能 2 的临时加成。</summary>
        public int CurrentDefense
        {
            get
            {
                var bonus = IsCounterDefenseActive ? Tuning.skill2DefenseBonus : 0;
                return Tuning.defense + bonus;
            }
        }

        /// <summary>1 技能剩余冷却时间（秒，调试/验证用）。</summary>
        public float Skill1CooldownRemaining => _skill1Cooldown.Remaining;

        /// <summary>2 技能剩余冷却时间（秒，调试/验证用）。</summary>
        public float Skill2CooldownRemaining => _skill2Cooldown.Remaining;

        private void Awake()
        {
            if (body == null) body = GetComponent<Rigidbody2D>();
            if (inputReader == null) inputReader = GetComponent<PlayerInputReader>();
            if (animationPlayer == null) animationPlayer = GetComponentInChildren<SpineAnimationPlayer>();
            if (muzzle == null) muzzle = GetComponent<MuzzlePoint>();
            if (arena == null) arena = FindObjectOfType<ArenaBounds>();

            if (visualRoot == null && animationPlayer != null)
                visualRoot = animationPlayer.transform;

            _dashCooldown.Configure(Tuning.dashCooldown);
            _skill1Cooldown.Configure(Tuning.skill1Cooldown);
            _skill2Cooldown.Configure(Tuning.skill2Cooldown);
            _skill2DefenseTimer.Configure(Tuning.skill2DefenseDuration);

            // 一局开始先把战斗状态复位；HUD 在 Start 之后显示，能直接读到满血与满气力。
            PlayerStatusMgr.Instance.ResetHealth(Tuning.maxHealth);
            PlayerStatusMgr.Instance.SetDashRecovery(0f, Tuning.dashCooldown);
            PlayerStatusMgr.Instance.ResetSkills(Tuning.defense);
            KillCounterMgr.Instance.Reset();

            // 子弹池根节点不挂在玩家身下，避免复用的子弹跟着玩家移动；随当前场景一起销毁。
            if (bulletPrefab != null)
            {
                _bulletPool = new BulletPool(new GameObject("BulletPool").transform);
            }

            IdleState = new PlayerIdleState(this, _machine);
            MoveState = new PlayerMoveState(this, _machine);
            AttackState = new PlayerAttackState(this, _machine);
            DashState = new PlayerDashState(this, _machine);
            MeleeState = new PlayerMeleeState(this, _machine);
            Skill1State = new PlayerSkill1State(this, _machine);
            DeadState = new PlayerDeadState(this, _machine);
        }

        private void Start()
        {
            _machine.ChangeState(IdleState, true);
        }

        private void Update()
        {
            // 血量归零后立刻进入死亡状态并停止消费输入；计时器、技能与所有操控都不再推进。
            if (IsDead)
            {
                EnterDeathState();
                return;
            }

            // 冲刺/技能冷却独立于状态机计时，保证任何状态下都按真实时间恢复
            _dashCooldown.Tick(Time.deltaTime);
            PlayerStatusMgr.Instance.SetDashRecovery(_dashCooldown.Remaining, _dashCooldown.Duration);

            _skill1Cooldown.Tick(Time.deltaTime);
            _skill2Cooldown.Tick(Time.deltaTime);
            _skill2DefenseTimer.Tick(Time.deltaTime);
            PlayerStatusMgr.Instance.SetSkillRecovery(
                _skill1Cooldown.Remaining,
                _skill1Cooldown.Duration,
                _skill2Cooldown.Remaining,
                _skill2Cooldown.Duration);
            PlayerStatusMgr.Instance.SetDefenseState(IsCounterDefenseActive, CurrentDefense);

            inputReader.Poll();
            UpdateAimPose();

            // 1 技能是全局优先动作：待机、移动、瞄准连射、收枪和冲刺中按下都立刻释放，
            // 避免只在 Idle / Move 中检测导致连射时按 Q 被攻击状态吞掉。
            // 2 技能（F）的 Skill_02 挥击期间仍保持动作锁定，不在这里打断。
            if (TryUseSkill1())
                return;

            _machine.Tick();
        }

        private void FixedUpdate()
        {
            _machine.FixedTick();

            // 状态机算完速度后统一夹一次：不写进各个状态，保证任何时候都不会走出活动范围
            ClampToArena();
        }

        /// <summary>沿八向输入移动。speedScale 用于不同状态下的速度倍率。</summary>
        public void Move(Vector2 axis, float speedScale)
        {
            body.velocity = new Vector2(
                axis.x * Tuning.moveSpeed * speedScale,
                axis.y * Tuning.moveSpeedY * speedScale);
        }

        /// <summary>立刻停下（射击、近战时角色保持原地不动）。</summary>
        public void StopMovement()
        {
            body.velocity = Vector2.zero;
        }

        /// <summary>开始冲刺：启动冷却，并按当前朝向施加冲刺速度。</summary>
        public void BeginDash()
        {
            _dashCooldown.Start();
            PlayerStatusMgr.Instance.NotifyDashStarted(_dashCooldown.Duration);
            ApplyDashVelocity();
        }

        /// <summary>释放 1 技能（Q）：启动 6 秒冷却。</summary>
        public void BeginSkill1()
        {
            _skill1Cooldown.Start();
            PlayerStatusMgr.Instance.NotifySkill1Started(_skill1Cooldown.Duration);
        }

        /// <summary>
        /// 尝试在当前帧释放 1 技能。冷却中或已经在 1 技能中返回 false；
        /// F 的 Skill_02 挥击未结束时也返回 false，避免打断尚未结算的近战判定。
        /// 返回 true 表示已切入 Skill1State，本帧不再执行原状态的 Tick。
        /// </summary>
        private bool TryUseSkill1()
        {
            if (!inputReader.Skill1Pressed || !CanUseSkill1) return false;
            if (ReferenceEquals(_machine.Current, Skill1State)) return false;
            if (ReferenceEquals(_machine.Current, MeleeState)) return false;

            _machine.ChangeState(Skill1State);
            return true;
        }

        /// <summary>
        /// 释放 2 技能（F）：同时启动 12 秒技能冷却和 6 秒反击防御状态。
        /// 近战伤害仍由 PlayerMeleeState 在 Skill_02 的第一次 OnAttack 事件里结算。
        /// </summary>
        public void BeginSkill2()
        {
            _skill2Cooldown.Start();
            _skill2DefenseTimer.Start();
            PlayerStatusMgr.Instance.NotifySkill2Started(_skill2Cooldown.Duration);
            PlayerStatusMgr.Instance.SetDefenseState(IsCounterDefenseActive, CurrentDefense);
        }

        /// <summary>每物理帧保持冲刺水平速度（冲刺只走水平方向，纵深速度清零）。</summary>
        public void ApplyDashVelocity()
        {
            body.velocity = new Vector2(Facing * DashSpeed, 0f);
        }

        /// <summary>
        /// 把角色限制在活动范围内。
        ///
        /// 不在事后把位置拉回来——那样每物理帧都会先冲出边界一点、再被瞬移回边界，
        /// 刚体开着插值，渲染位置就在这两点之间来回摆，贴边时看着就是抖。
        ///
        /// 这里改成事先削速度：这一步允许的位移最多是「到边界的剩余距离」，
        /// 位置因此从不会被写回。真出现在外侧（冲刺、传送、场景初始摆放）才纠正一次。
        /// </summary>
        private void ClampToArena()
        {
            if (arena == null) return;

            Bounds area;
            if (!arena.TryGetBounds(out area)) return;

            var position = body.position;
            var velocity = body.velocity;
            var dt = Time.fixedDeltaTime;

            if (dt > 0f)
            {
                if (velocity.x > 0f) velocity.x = Mathf.Min(velocity.x, (area.max.x - position.x) / dt);
                else if (velocity.x < 0f) velocity.x = Mathf.Max(velocity.x, (area.min.x - position.x) / dt);

                if (velocity.y > 0f) velocity.y = Mathf.Min(velocity.y, (area.max.y - position.y) / dt);
                else if (velocity.y < 0f) velocity.y = Mathf.Max(velocity.y, (area.min.y - position.y) / dt);
            }

            body.velocity = velocity;

            // 保底：万一已经在范围外，只纠正这一次，之后靠上面的削速度保持贴边静止
            var clamped = new Vector2(
                Mathf.Clamp(position.x, area.min.x, area.max.x),
                Mathf.Clamp(position.y, area.min.y, area.max.y));

            if ((clamped - position).sqrMagnitude > 0.000001f)
            {
                body.position = clamped;
            }
        }

        /// <summary>根据输入水平分量转身（翻转折纸的视觉根节点，不影响碰撞体）。</summary>
        public void FaceTo(float axis)
        {
            if (Mathf.Abs(axis) < Tuning.moveDeadzone) return;

            ApplyFacing(axis > 0f ? 1 : -1);
        }

        /// <summary>
        /// 瞄准时按准星相对玩家中心轴的横向位置转身：
        /// 落在 player.json 的 aimFacingDeadzone 半宽内一律优先朝右，超出死区才跟随准星所在的一侧。
        /// 判定基准是玩家中心而不是枪口——枪口会随朝向左右换边，用枪口判定会在中心附近来回翻面。
        /// 没有有效瞄准结果时保持当前朝向。
        /// </summary>
        public void FaceAim()
        {
            if (Inputs == null || !Inputs.AimActive) return;
            if (!TryGetAim(out _, out var facing)) return;
            ApplyFacing(facing);
        }

        /// <summary>
        /// 准星出现时每帧更新瞄准姿态：只要瞄准开启，枪口就指向准星方向；
        /// 除冲刺和 F 的 Skill_02 挥击期间锁定朝向的动作外，角色也按准星所在侧转身（中心死区优先朝右）。
        /// 瞄准关闭或死亡后枪口恢复由动画决定的自然姿势。
        /// </summary>
        private void UpdateAimPose()
        {
            if (muzzle == null) return;

            if (inputReader == null || !inputReader.AimActive)
            {
                muzzle.ClearAim();
                return;
            }

            var current = _machine.Current;
            if (!ReferenceEquals(current, DashState) && !ReferenceEquals(current, MeleeState))
                FaceAim();

            muzzle.SetAim(AimDirection);
        }

        private void ApplyFacing(int direction)
        {
            if (direction == Facing) return;

            Facing = direction;

            if (visualRoot == null) return;
            var scale = visualRoot.localScale;
            scale.x = Mathf.Abs(scale.x) * direction;
            visualRoot.localScale = scale;
        }

        /// <summary>
        /// 挥一次近战：在角色正面判定一个盒子，命中标签为 Enemy 的物体各结算一次伤害。
        ///
        /// 只在 PlayerMeleeState 订阅的 Skill_02 OnAttack 事件里调用一次，所以一次按键最多打一下；
        /// 盒子尺寸由 meleeRange 推导（高度取 0.9 倍），不额外开参数——
        /// 近战是「身前一条」，不是脚下一圈，所以从脚下往上抬 0.35 倍量。
        ///
        /// 伤害走 IDamageable，和子弹命中共用同一套结算：靶子和敌人都会被近战打掉。
        /// </summary>
        public void MeleeStrike()
        {
            var tuning = Tuning;
            var reach = tuning.meleeRange;
            var center = body.position + new Vector2(Facing * reach * 0.5f, reach * 0.35f);
            var size = new Vector2(reach, reach * 0.9f);

            var hits = Physics2D.OverlapBoxAll(center, size, 0f);
            if (hits == null || hits.Length == 0) return;

            // 同一个目标身上可能挂多个碰撞体，先按「可受伤对象」去重，避免一刀打两下
            var damaged = new HashSet<IDamageable>();
            for (var i = 0; i < hits.Length; i++)
            {
                var hit = hits[i];
                if (hit == null || hit.tag != GameTags.Enemy) continue;

                var damageable = hit.GetComponentInParent<IDamageable>();
                if (damageable == null || !damaged.Add(damageable)) continue;

                damageable.TakeDamage(tuning.meleeDamage);
            }
        }

        /// <summary>
        /// 受到伤害时由敌方攻击结算：PlayerStatusMgr 先按当前防御力减伤；
        /// 生命值扣到 0（或更低）时立刻切入死亡状态，之后伤害不会再让血量变成负数。
        /// </summary>
        public void TakeDamage(int amount)
        {
            PlayerStatusMgr.Instance.ApplyDamage(amount);
            if (IsDead)
            {
                EnterDeathState();
            }
        }

        /// <summary>
        /// 进入死亡状态：只做一次。清空输入快照并关闭瞄准，结束护罩与防御加成，
        /// 再由 PlayerDeadState 停住角色并播放一次 Die。已经死亡时重复调用不会重播动画。
        /// </summary>
        private void EnterDeathState()
        {
            if (ReferenceEquals(_machine.Current, DeadState))
                return;

            inputReader.ResetInput();
            _skill2DefenseTimer.Reset();
            PlayerStatusMgr.Instance.SetDefenseState(false, Tuning.defense);
            _machine.ChangeState(DeadState, true);
        }

        /// <summary>立刻在枪口生成一发普通子弹。</summary>
        public void Fire()
        {
            Fire(false);
        }

        /// <summary>
        /// 立刻在枪口生成一发特殊子弹（颜色/特效区别于普通子弹）。
        /// 由 Attack_Loop 的 OnAttack 动画事件调用；按住扳机时每次事件都会调用一次。
        /// </summary>
        public void FireSpecial()
        {
            Fire(true);
        }

        /// <summary>
        /// 释放 1 技能激光：沿准星方向（未瞄准时沿面朝方向）在枪口生成一束贯穿激光。
        /// 激光同样从玩家子弹对象池取用，命中路径上的敌人逐个结算伤害与减速后继续飞行。
        /// </summary>
        public void FireLaser()
        {
            if (bulletPrefab == null || muzzle == null || _bulletPool == null) return;

            // 先把身体转向准星一侧，再取方向与枪口位置，保证激光起点和朝向一致。
            if (Inputs != null && Inputs.AimActive)
                FaceAim();

            var aim = AimDirection;
            var direction = new Vector3(aim.x, aim.y, 0f);
            var laser = _bulletPool.Rent(bulletPrefab, muzzle.WorldPosition, Quaternion.identity);
            if (laser == null) return;

            laser.LaunchLaser(direction);
            ShotCount++;
            LaserShotCount++;
            Fired?.Invoke(Facing, laser.ShotColor);
        }

        private void Fire(bool special)
        {
            if (bulletPrefab == null || muzzle == null || _bulletPool == null) return;

            // 默认朝面对的方向平射；瞄准模式开启时改为朝准星指的那个世界点。
            // 枪口朝向（MuzzlePoint）也用同一个方向，所以枪管和弹道始终一致。
            var aim = AimDirection;
            var direction = new Vector3(aim.x, aim.y, 0f);
            if (Inputs.AimActive)
            {
                FaceAim();
            }

            var bullet = _bulletPool.Rent(bulletPrefab, muzzle.WorldPosition, Quaternion.identity);
            if (bullet == null) return;

            bullet.Launch(direction, BulletSide.Player, special);
            ShotCount++;

            // 枪口火光跟随子弹颜色，让特殊射击在画面上更统一。
            // 这里只广播事实，具体怎么闪由订阅者决定（MuzzlePoint 负责火光）。
            Fired?.Invoke(Facing, special ? bullet.ShotColor : Color.white);
        }

        /// <summary>
        /// 把「准星所在的屏幕点」换算成枪口射出的方向。
        ///
        /// 只在瞄准时用：屏幕点先按「相机到枪口所在平面」的距离反投影成世界点，
        /// 再取「枪口 → 该点」的方向。
        /// player.json 的 limitAimAngle 默认 false：不限制角度，直接按准星实际方向发射；
        /// 为 true 时才把方向收进玩家面向一侧的扇形，仰角/俯角绝对值不超过 aimMaxAngle，
        /// 超出时取边界角度（水平方向朝准星那一侧，抬高或压低到上限）。
        /// 没有相机/枪口或两者重合时返回 false，调用方退回平射。
        /// facing 是按准星相对玩家中心轴的横向位置算出的应朝方向（1 右，-1 左）：
        /// 落在 aimFacingDeadzone 内优先朝右，超出后跟准星所在的一侧；
        /// 朝向基准固定为玩家中心，不随枪口左右换边，避免在中心轴线附近反复翻面。
        /// </summary>
        private bool TryGetAim(out Vector2 direction, out int facing)
        {
            direction = Vector2.zero;
            facing = Facing >= 0 ? 1 : -1;

            var camera = _camera != null ? _camera : (_camera = Camera.main);
            if (camera == null || muzzle == null || inputReader == null) return false;

            var from = muzzle.WorldPosition;
            var depth = Mathf.Abs(camera.transform.position.z - from.z);
            var screen = new Vector3(Inputs.AimScreenPosition.x, Inputs.AimScreenPosition.y, depth);
            var world = camera.ScreenToWorldPoint(screen);

            var delta = new Vector2(world.x - from.x, world.y - from.y);
            if (delta.sqrMagnitude < 0.000001f) return false;

            var centerX = body != null ? body.position.x : transform.position.x;
            var lateral = world.x - centerX;
            facing = Mathf.Abs(lateral) <= Tuning.aimFacingDeadzone
                ? 1
                : (lateral > 0f ? 1 : -1);

            // 开关关闭：不限制角度，准星在哪就朝哪打（包括正上方/正下方），但朝向仍按上面的中心死区规则。
            if (!Tuning.limitAimAngle)
            {
                direction = delta.normalized;
                return true;
            }

            // 仰角 = atan2(竖直分量, 横向分量绝对值)，范围 (-90°, 90°)；
            // 夹到 ±aimMaxAngle 就是「能打到的扇形」，超出的部分贴着边界打。
            var maxAngle = Mathf.Clamp(Tuning.aimMaxAngle, 1f, 89f);
            var elevation = Mathf.Atan2(delta.y, Mathf.Abs(delta.x)) * Mathf.Rad2Deg;
            elevation = Mathf.Clamp(elevation, -maxAngle, maxAngle);

            var radians = elevation * Mathf.Deg2Rad;
            direction = new Vector2(Mathf.Cos(radians) * facing, Mathf.Sin(radians));
            return true;
        }

        private void OnDrawGizmosSelected()
        {
            Bounds bounds;
            if (arena != null && arena.TryGetBounds(out bounds))
            {
                Gizmos.color = new Color(1f, 0.92f, 0.3f, 0.6f);
                Gizmos.DrawWireCube(bounds.center, new Vector3(bounds.size.x, bounds.size.y, 0f));
            }

            // 近战判定盒（运行时按当前朝向画，便于对位调 meleeRange）
            if (body == null) return;

            var reach = Tuning.meleeRange;
            var center = body.position + new Vector2(Facing * reach * 0.5f, reach * 0.35f);
            Gizmos.color = new Color(1f, 0.35f, 0.35f, 0.6f);
            Gizmos.DrawWireCube(center, new Vector3(reach, reach * 0.9f, 0f));
        }
    }
}
