using UnityEngine;

public class Player : Entity
{

    public PlayerInputSet input;
    public UI ui;

    [Header("Movement")]
    public float moveSpeed = 5f;
    public Vector2 moveInput { get; private set; }
    public float wallSlideSlowMultiplier = 0.5f;


    [Header("Attack details")]
    [Tooltip("连击窗口（秒）：一次攻击结束之后，多久之内再按攻击键，仍然算作连击、接着上一段往下打。\n" +
             "调大 = 手感更宽容 调成 0 = 每次都从第 1 段重新开始。")]
    public Vector2[] attackVelocity;
    public float attackVelocityDuration;
    public float comboResetTime = 1f;
    public Vector2 jumpAttackVelocity;

    [Header("Dash details")]
    public float dashSpeed = 10f;
    public float dashDuration = 0.2f;

    [Header("Block details")]
    [Tooltip("按下格挡键之后的多少秒之内挨打，都算完美格挡（不掉血、不击退）。\n" +
             "这是纯时间判定，跟动画播到哪一段无关：设成 0.3，那么即使已经进了 pose，前 0.3 秒内挨打也还是完美。\n" +
             "唯一挡不住的是 end 后摇 —— 那一段本来就不格挡。")]
    public float perfectBlockWindow = 0.2f;

    [Tooltip("普通格挡吃多少伤害（0.4 = 只吃 40%）。")]
    [Range(0f, 1f)] public float blockDamageMultiplier = 0.4f;

    // 冷却 / 解锁都不在这里：问 Player_SkillManager（场景里的技能总管）。
    // Player 只管"怎么冲、怎么挡"，不存技能数值。


    public float jumpForce = 5;
    public float wallJumpForceX = 5;
    public float wallJumpForceY = 5;
    public float inAirMoveMultiplier = .7f;




    public Player_IdleState idleState;
    public Player_MoveState moveState;
    public Player_JumpState jumpState;
    public Player_FallState fallState;
    public Player_BasicAttackState basicAttackState;
    public Player_DashState dashState;
    public Player_WallSlideState wallSlideState;
    public Player_WallJumpState wallJumpState;
    public Player_JumpAttackState jumpAttackState;
    public Player_DeadState deadState;
    public Player_BlockState blockState;
    public Player_HitState hitState;

    /// <summary>
    /// 现在是不是在格挡状态里。给 Player_Health 判断用 —— 那边不必自己去碰 stateMachine。
    /// </summary>
    public bool IsInBlockState => stateMachine.currentState == blockState;

    [Header("受击硬直")]
    [Tooltip("被打中后失去控制的时间（秒）。0 = 关掉硬直，只剩一瞬间的击退")]
    public float hitStunDuration = 0.18f;

    [Tooltip("硬直期间水平速度每秒衰减多少。越大停得越快，越小滑得越远")]
    public float knockbackDrag = 25f;

    /// <summary>Player_Health 在本物体上，运行时抓一次（伤害/击退参数都在那边）</summary>
    private Player_Health playerHealth;

    [Header("表现层")]
    [Tooltip("挂在同一个 Player 上的 Player_VFX，运行时会自动抓一次")]
    public Player_VFX vfx;

    public override void Awake()
    {
        base.Awake();

        vfx = GetComponent<Player_VFX>();
        playerHealth = GetComponent<Player_Health>();

        // 技能相关的（数据/解锁/冷却）两个 SO 都不在 Player 上，
        // 全在场景里的 Player_SkillManager 上，由它统一提供。
        // 最常见的接线漏项：忘了把 Canvas 上的 UI 组件拖进来，
        // 结果按 Tab 什么都不发生、也不报错。这里提前吼一声，省得猜。
        if (ui == null)
            Debug.LogWarning("Player：UI 字段没有拖（把 Canvas 上的 UI 组件拖到 Player 的 UI 槽位），Tab 打不开技能树", this);


        input = new PlayerInputSet();

        // 这里绝对不能再 new 一个 StateMachine:
        // stateMachine 是 Entity 上的属性,由 Entity.Awake() 创建,全项目只有这一个实例。
        // 如果在 Player 里再 new 一次,Entity 的动画事件方法(AnimationAttackEndTrigger 等)
        // 读到的就是 Player 看不见的那个空实例,currentState 为 null -> NullReferenceException。

        idleState = new Player_IdleState(this, stateMachine, "idle");
        moveState = new Player_MoveState(this, stateMachine,"move");
        jumpState = new Player_JumpState(this, stateMachine, "jumpFall");
        fallState = new Player_FallState(this, stateMachine, "jumpFall");
        basicAttackState = new Player_BasicAttackState(this, stateMachine, "attacking");
        dashState = new Player_DashState(this, stateMachine, "dash");
        wallSlideState = new Player_WallSlideState(this, stateMachine, "wallSlide");
        wallJumpState = new Player_WallJumpState(this, stateMachine, "jumpFall");
        jumpAttackState = new Player_JumpAttackState(this, stateMachine, "jumpAttack");
        deadState = new Player_DeadState(this, stateMachine, "isDead");
        blockState = new Player_BlockState(this, stateMachine, "isBlock");
        hitState = new Player_HitState(this, stateMachine, "wasHit");

    }

    private void Start()
    {
        stateMachine.Initialize(idleState);
    }

    protected override void Update()
    {
        base.Update();          // 关键:让 Entity.Update() 里的 HandleCollisionDetection() 真的每帧跑一次(先更新 groundDetected)

        // 技能树开关：放在 Player 里而不是某个状态里 —— 任何状态（包括死亡）都能按 Tab。
        // 用 WasPressedThisFrame 而不是 IsPressed：后者按住不放会每帧翻转，面板会疯狂开关。
        if (input.Player.SkillTree.WasPressedThisFrame() && ui != null && ui.skillTree != null)
            ui.skillTree.Toggle();

        // 回血：跨状态动作，和 Tab 一样放在这一层 —— 跑、跳、下落、攻击时都能按。
        // 不放进 PlayerState.Update()：那样会被"只能从 idle/move 起手"之类的条件卡住，
        // 而回血要的恰恰是"边走边回"。
        // Q 和格挡共用一键：两个技能互斥（Player_SkillManager.TryUnlock 里保证），
        // 所以这里不会和 PlayerState.Update() 里的格挡入口抢同一个按键。
        if (health != null && !health.isDead && input.Player.Block.WasPressedThisFrame())
            Player_SkillManager.TryUseHealing();

        // 死亡统一入口：所有状态每帧都会经过这里，所以在任何一个状态里死掉都能被抓走。
        // 放在 stateMachine.Update() 之前 —— 旧状态这一帧根本来不及跑 Update，
        // 就不存在"刚切去死亡，子类剩下的代码又把它切成 idle"这种抢权问题。
        // currentState != deadState 不能省：ChangeState 没有同状态保护，少了它每帧重进一次死亡状态。
        if (health != null && health.isDead && stateMachine.currentState != deadState)
            stateMachine.ChangeState(deadState);

        // 受击硬直：Player_Health 在 TakeDamage 里只记一个"待处理"标记，真正切状态在这里做。
        // 理由和"动画事件里只置标记、不 ChangeState"是同一条 —— 伤害是从攻击动画事件那条链路打进来的，
        // 在那条链路里 ChangeState 会和正在跑的状态抢权限。
        // 注意：TryConsumeHitStun 必须"无条件先调"，不能塞在 currentState != hitState 后面。
        // 否则硬直中挨第二下时标记不会被取走，出硬直后过一帧突然又僵一次（脏标记）。
        if (playerHealth != null
            && playerHealth.TryConsumeHitStun(out float hitDirX, out float hitForceX, out float hitForceY)
            && health != null && !health.isDead)
        {
            if (stateMachine.currentState == hitState)
            {
                // 硬直中又被打了：刷新力度和剩余时长，不重进状态
                hitState.Refresh(hitDirX, hitForceX, hitForceY);
            }
            else
            {
                hitState.Prepare(hitDirX, hitForceX, hitForceY);
                stateMachine.ChangeState(hitState);
            }
        }

        stateMachine.Update();  // 再跑状态机,这样状态机读到的 groundDetected 是这一帧的值
    }


    private void OnEnable()
    {
        input.Enable();

        input.Player.Move.performed += ctx => moveInput = ctx.ReadValue<Vector2>();//wasd移动
        input.Player.Move.canceled += ctx => moveInput = Vector2.zero;//停止移动

    }

    private void OnDisable()
    {
        input.Disable();
    }

   
}
