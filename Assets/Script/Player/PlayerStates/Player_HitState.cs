using UnityEngine;

/// <summary>
/// 受击硬直：被打中的那一小段时间里，玩家失去控制，被击退带走。
///
/// 这个状态存在的唯一理由是"抢回水平速度的所有权"。
/// 原来 Player_Health 里直接写 rb.linearVelocity 实现击退，但下一个 Update 里
/// Player_MoveState 会把水平速度改回 moveSpeed * moveInput.x，
/// Player_IdleState 会改成 0 —— 击退只活了一帧，肉眼根本看不见。
///
/// 三个设计点：
///   1. 不调 base.Update()：PlayerState.Update() 里是"冲刺/格挡入口"，
///      不调它 = 硬直期间不能冲不能挡不能攻击。这就是"锁操作"的实现，
///      而不是去每个状态里加一个 if (isStunned) return;
///   2. Enter/Exit 调 base：基类会 anim.SetBool("wasHit", true/false)，
///      受击动画由 Animator 里那个 Bool 驱动。stateName 必须和 Animator 参数名完全一致。
///   3. 结束时按"贴地在不在地上"决定回 idle 还是回 fall，
///      不硬写回 idle —— 空中被打会原地站着掉下来，很假。
/// </summary>
public class Player_HitState : PlayerState
{
    private float stunTimer;
    private float dirX;
    private float forceX;
    private float forceY;

    public Player_HitState(Player player, StateMachine stateMachine, string stateName)
        : base(player, stateMachine, stateName)
    {
    }

    /// <summary>由 Player.Update() 在 ChangeState 之前塞进来（这个状态需要参数才能正确开始）</summary>
    public void Prepare(float dirX, float forceX, float forceY)
    {
        this.dirX = dirX;
        this.forceX = forceX;
        this.forceY = forceY;
    }

    /// <summary>
    /// 硬直中又被打了：刷新方向和剩余时长。
    /// 不重进状态 —— ChangeState 会白跑一次 Exit/Enter，而且没有同状态保护（每帧重进会把计时器刷回满）。
    /// </summary>
    public void Refresh(float dirX, float forceX, float forceY)
    {
        Prepare(dirX, forceX, forceY);
        stunTimer = Mathf.Max(0f, player.hitStunDuration);
        ApplyKnockback();
    }

    private void ApplyKnockback()
    {
        // 直接写 rb，不用 SetVelocity：硬直期间速度全归这个状态管
        rb.linearVelocity = new Vector2(dirX * forceX, forceY);
    }

    public override void Enter()
    {
        // 基类这里会 anim.SetBool("wasHit", true) —— 受击动画靠它触发
        base.Enter();

        animEndOver = false;
        animStartOver = false;

        stunTimer = Mathf.Max(0f, player.hitStunDuration);
        ApplyKnockback();
    }

    public override void Update()
    {
        // 见类注释第 1 点：不调 base.Update()，输入在这里就断了
        stunTimer -= Time.deltaTime;

        // 水平速度自然衰减。不衰减的话，击退力度 5 会让玩家滑很久、像踩了冰
        float x = Mathf.MoveTowards(rb.linearVelocity.x, 0f, player.knockbackDrag * Time.deltaTime);
        rb.linearVelocity = new Vector2(x, rb.linearVelocity.y);

        if (stunTimer <= 0f)
        {
            EntityState next = player.groundDetected ? (EntityState)player.idleState : player.fallState;
            stateMachine.ChangeState(next);
        }
    }

    public override void Exit()
    {
        // 基类这里会 anim.SetBool("wasHit", false) —— 受击动画退出靠它
        base.Exit();
    }
}
