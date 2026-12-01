using UnityEngine;

/// <summary>
/// 冲刺状态：start → loop → end 三个阶段。
///
/// 关键设计：dash_end 不是"下一个状态"，而是本状态的最后一个阶段。
/// 只有 dash_end 播完了（或者判定"还有事要做"），才会真正离开本状态。
/// 这样"退出状态后代码不再运行"的问题从根上就不存在。
///
/// 三段时间源各管一段，别互相污染：
///   · Dash_Start 播多久 —— 由 clip 自己决定（动画事件 Anim_Dash_StartEnd 通知脚本）
///   · Dash_Loop  播多久 —— 由 Player.dashDuration 决定（脚本计时器）
///   · Dash_End   播多久 —— 由 clip 自己决定（动画事件 Anim_Dash_EndEnd 通知脚本）
///
/// 动画器那边只认一个信号：dash（跟状态名同名的 bool）。
/// 它只在 Exit() 里被 base.Exit() 置 false，所以"脚本什么时候退，动画器就什么时候出状态机"。
/// </summary>
public class Player_DashState : PlayerState
{
    public Player_DashState(Player player, StateMachine stateMachine, string stateName) : base(player, stateMachine, stateName)
    {

    }

    //=====绑定动画器数据======
    private const string DashStartOver = "dashStartOver"; // start 播完了 → 进 loop
    private const string DashEnding = "dashEnding";      // 该播收尾了 → 进 end
    //========================

    // 设置三个阶段
    private const int DashStart = 0;
    private const int DashLoop = 1;
    private const int DashEnd = 2;

    private float originalGravityScale;
    private int dashDir;
    private int dashPhase;// 冲刺阶段：0 start, 1 loop, 2 end
    private bool jumpBuffered;      // 冲刺期间按过跳吗（只记账，不执行）

    public override void Enter()
    {
        base.Enter();               // 转状态的时候 dash 自动被设置为 true了

       
        dashDir = player.moveInput.x != 0
                  ? (player.moveInput.x > 0 ? 1 : -1)
                  : player.facingDir;

        dashPhase = DashStart;
        stateTimer = player.dashDuration;
        jumpBuffered = false;

        originalGravityScale = rb.gravityScale;
        rb.gravityScale = 0;

        // 表现层：开始留残影（停下由 Exit 负责，别的状态不用管）
        // 把锁死的 dashDir 传给 VFX：此刻 facingDir 可能还是"上一帧的朝向"，让它自己猜会翻错边
        player.vfx.PlayDashStart(dashDir);
    }

    public override void Update()
    {
        base.Update();              // stateTimer 在这里自己减

        // 冲刺主段(start和loop)持续推速度，收尾段(end)刹住
        player.SetVelocity(dashPhase == DashEnd ? 0f : player.dashSpeed * dashDir, 0f);

        // 跳只记账，不执行：冲刺不能被跳打断，但"按过跳"要算作"还有事要做"
        if (input.Player.Jump.WasPressedThisFrame())
            jumpBuffered = true;

        if (animStartOver)
        {
            animStartOver = false;//清除状态，免得重复触发
            dashPhase = DashLoop;
            anim.SetBool(DashStartOver, true);
        }

        // dash_end 播完 → 现在才离开状态
        if (animEndOver)
        {
            animEndOver = false;//清除状态，免得重复触发
            LeaveDashState();
        }
        if (stateMachine.currentState == this && dashPhase == DashLoop && stateTimer < 0f)
            StartDashEndOrNot();
    }
    // 决策点：
    //   还有事要做（按了移动 / 按过跳 / 脚下没地）→ 直接退出，一帧 dash_end 都不播
    //                 什么都没做                  → 播 dash_end，播完再回 idle
    //===========================    tips          ==========================
    //这让在statetimer < 0 的时候不强制退出dashstate,而是在完成逻辑判断,如果要播放dashEnd的动画,就算state Timer < 0 也要在dashEnd动画结束之后再退出dashstate
    //stateTimer < 0 现在只是一个判决时刻，不是终止时刻
    private void StartDashEndOrNot()
    {
        bool hasInput = player.moveInput.x != 0 || jumpBuffered || !player.groundDetected;

        if (hasInput)
        {
            LeaveDashState();
            return;
        }

        dashPhase = DashEnd;
        anim.SetBool(DashEnding, true);
    }

    /// 真正离开冲刺状态，交给"本该在的状态"
    private void LeaveDashState()
    {
        if (jumpBuffered && player.groundDetected)
            stateMachine.ChangeState(player.jumpState);
        else if (!player.groundDetected)
            stateMachine.ChangeState(player.fallState);
        else if (player.moveInput.x != 0)
            stateMachine.ChangeState(player.moveState);
        else
            stateMachine.ChangeState(player.idleState);
    }

    public override void Exit()
    {
        // 冷却从"退出 dash"那一刻开始计时，而不是从 Enter：
        // 从 Enter 算的话，冷却会被 dash 本身的时长（0.2s 起手+循环，再加收尾）整段盖住，
        // 永远轮不到它生效。只有从 Exit 算，才真的能挡住"刚冲完立刻再按"。
        // 冷却秒数不在 Player 上写死，由技能总管读 dash 的技能 SO（Skill_DataSO.cooldown）
        Player_SkillManager.StartDashCooldown();

        player.vfx.PlayDashEnd();   // 先停表现，再收状态

        anim.SetBool(DashStartOver, false);
        anim.SetBool(DashEnding, false);

        player.SetVelocity(0, rb.linearVelocity.y);   // 只清水平，别把下落速度也清掉
        rb.gravityScale = originalGravityScale;

        base.Exit();                // 最后才把 dash 置 false → 动画器出状态机
    }
}
