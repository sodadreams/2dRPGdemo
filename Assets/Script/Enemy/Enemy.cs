using UnityEngine;

/// 敌人根组件。
/// 和 Player 一样：这里只管"有哪些状态、有哪些可调数值、运行时数据怎么找"，
/// 具体行为全在各自的 Enemy_xxxState 里。
public class Enemy : Entity
{
    [Header("感知")]
    [Tooltip("超过这个距离就当没看到玩家")]
    public float sightRange = 8f;
    [Tooltip("理想对峙距离：比它远就往前压")]
    public float keepDistance = 3f;
    [Tooltip("进了这个距离改用近战")]
    public float meleeRange = 1.5f;
    [Tooltip("超过这个距离就只能干看着")]
    public float throwRange = 7f;

    [Header("攻击节奏")]
    [Tooltip("两次出手之间的最小间隔（秒）")]
    public float attackCooldown = 1.2f;
    [Tooltip("二阶段用的间隔，一般比一阶段短")]
    public float phaseTwoCooldown = .7f;

    [Header("移动 / 悬停")]
    public float moveSpeed = 2f;
    [Tooltip("上下浮动的幅度。这里填的是速度不是位移，0.1~0.2 就够看出来了")]
    public float hoverAmplitude = .12f;
    public float hoverSpeed = 2f;

    [Header("浮空")]
    [Tooltip("勾上 = Awake 时把重力关掉（浮空敌人）。以后要做地面敌人就取消勾选")]
    public bool isFlying = true;

    [Header("转阶段")]
    [Tooltip("血量掉到这个比例以下就转二阶段")]
    public float phaseTwoHpPercent = .5f;

    [Header("调试")]
    [Tooltip("勾上会在每次切换状态时打一行日志。排查完记得关掉，不然控制台很吵")]
    public bool debugStateLog = true;

    //=========================================================
    //  运行时状态（不要在 Inspector 里改）
    //=========================================================
    [HideInInspector] public int phase = 1;
    [HideInInspector] public bool phaseTwoPending;   // 血量到线了，等状态来接管
    [HideInInspector] public float nextAttackTime;   // 下一次允许出手的时间点（Time.time）

    /// 玩家。只会在 Start 里抓一次，之后每帧复用
    public Transform target { get; private set; }
    /// 目标身上的 Player 组件，用来判断玩家死没死（可能为 null）
    private Player targetPlayer;

    /// 玩家死了吗。死了之后敌人就不再攻击、回待机
    public bool TargetIsDead => targetPlayer != null && targetPlayer.health != null && targetPlayer.health.isDead;
    /// 投掷出口，可能为空（只做近战的敌人可以不挂）
    public Enemy_Launcher launcher { get; private set; }
    /// 如果挂了 Enemy_Health 才有值（用来开转阶段无敌）
    public Enemy_Health enemyHealth { get; private set; }

    //=========================================================
    //  状态实例
    //=========================================================
    public Enemy_IdleState idleState;
    public Enemy_MoveState moveState;
    public Enemy_MeleeState meleeState;
    public Enemy_ThrowState throwState;
    public Enemy_PhaseTwoState phaseTwoState;
    public Enemy_DeathState deathState;

    public override void Awake()
    {
        base.Awake();               // Entity.Awake：anim / rb / stats / health / stateMachine

        launcher = GetComponent<Enemy_Launcher>();
        enemyHealth = GetComponent<Enemy_Health>();

        // 搭预制体时最容易漏的就是这两个。这里一次性说清楚，省得后面在 Start / Update 里炸成一堆空引用
        if (rb == null || health == null)
        {
            Debug.LogError($"{name} 缺组件：Rigidbody2D={rb != null}，Health={health != null}。敌人不会初始化", this);
            return;   // 状态不建，Start 里也会跳过 Initialize，不会继续报错
        }

        // 姿势是"飘着"的，就别让重力把它拽到地上
        if (isFlying)
            rb.gravityScale = 0f;

        // 这里绝对不能再 new 一个 StateMachine：
        // stateMachine 是 Entity 上的属性，由 Entity.Awake() 创建，全项目只有这一个实例。
        // 另 new 一个的话，Entity 的动画事件方法读到的就是另一个空实例，currentState 为 null。

        idleState = new Enemy_IdleState(this, stateMachine, "idle");
        moveState = new Enemy_MoveState(this, stateMachine, "move");
        meleeState = new Enemy_MeleeState(this, stateMachine, "attack");
        throwState = new Enemy_ThrowState(this, stateMachine, "throw");
        phaseTwoState = new Enemy_PhaseTwoState(this, stateMachine, "phaseChange");
        deathState = new Enemy_DeathState(this, stateMachine, "die");
    }

    private void Start()
    {
        // Awake 里已经报过"缺组件"，这里别再炸一次
        if (idleState == null) return;

        // 只找一次。不要每帧 Find，也不要在预制体里拖场景里的 Player（Prefab 引用不了场景对象）
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            target = player.transform;
            targetPlayer = player.GetComponent<Player>();   // 顺便存一份，用来判断玩家有没有死
        }
        else
            Debug.LogWarning($"{name} 没找到 Tag 为 Player 的物体，它不会动。检查 Player 的 Tag 是不是设成了 Player", this);

        // 血量回调只置标志，不在这里切状态（原因见 EnemyState.Update 的注释）
        health.OnHealthChanged += HandleHealthChanged;

        stateMachine.Initialize(idleState);
    }

    protected override void Update()
    {
        // 故意不调 base.Update()：那一句是地面 / 墙壁检测，浮空敌人根本用不上，
        // 而且它读 groundCheck / wallCheck_1 / wallCheck_2，没拖就是每帧一个空引用（场景会看起来像卡死）。
        stateMachine.Update();
    }

    private void OnDestroy()
    {
        if (health != null)
            health.OnHealthChanged -= HandleHealthChanged;
    }

    //=========================================================
    //  给各个状态用的小工具
    //=========================================================

    public bool HasTarget => target != null;

    /// 和玩家的水平距离。没有目标时返回无穷大，方便状态里直接比大小
    public float DistanceXToTarget()
    {
        if (!HasTarget) return Mathf.Infinity;
        return Mathf.Abs(target.position.x - transform.position.x);
    }

    /// 指向玩家的水平方向：+1 右，-1 左
    public float DirToTarget()
    {
        if (!HasTarget) return facingDir;
        return Mathf.Sign(target.position.x - transform.position.x);
    }

    /// 立刻面向某个方向。
    /// SetVelocity(0,0) 不会触发翻转，所以"原地转身"必须单独有一个方法。
    public void FaceDirection(float dir)
    {
        if (dir == 0f) return;
        if ((int)Mathf.Sign(dir) != facingDir)
            Flip();
    }

    /// 上下浮动的速度值，直接塞进 SetVelocity 的 y 参数。
    /// 用正弦而不是加力：速度可控、不会累积、角色不会被顶飞。
    public float HoverVelocity()
    {
        return Mathf.Sin(Time.time * hoverSpeed) * hoverAmplitude;
    }

    public bool CanAttack => Time.time >= nextAttackTime;

    /// 出手时调一次，记下"下一次最早什么时候能再打"
    public void StartAttackCooldown()
    {
        nextAttackTime = Time.time + attackCooldown;
    }

    /// 投掷动画的关键帧（ThrowTrigger 动画事件）调这里。
    /// 动画播一次 → 事件触发一次 → 只飞出一发子弹。
    /// 不在这里自己判冷却/距离：能不能扔是状态机说了算，动画只负责"什么时候松手"。
    public void ThrowProjectile()
    {
        if (stateMachine.currentState != throwState)
        {
            Debug.LogWarning($"{name} 的投掷动画事件在非投掷状态触发，已忽略", this);
            return;
        }

        throwState.OnThrowEvent();
    }

    private void HandleHealthChanged(float current, float max)
    {
        if (phase != 1 || phaseTwoPending) return;      // 已经触发过就不再触发
        if (current <= max * phaseTwoHpPercent)
            phaseTwoPending = true;
    }
}
