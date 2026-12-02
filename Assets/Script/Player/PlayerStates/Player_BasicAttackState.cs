using UnityEngine;

/// 4 段连击 + 收击。
///
/// 完整流程(以第 1 段为例):
///   1. 进入本状态 -> attacking = true, comboStep = (连击窗口决定的那一段), isRecover = false
///      动画器: Entry -> basicAttack 子状态机 -> empty -> AttackN
///   2. 攻击播到最后一帧 -> 动画事件 Anim_AttackEnd -> RecoverOrNot()
///        · 这一段里按过攻击键,而且还没到第 4 段 -> comboStep + 1,isRecover = false -> 播下一段
///        · 否则                                -> isRecover = true             -> 播本段收击
///      最后发一个 stepEnd 信号,动画器里的 AttackN -> empty 就是靠它触发
///   3. 收击播到最后一帧 -> 动画事件 Anim_RecoverEnd -> LeaveAttackState()
///      Exit() 把 attacking 设为 false,动画器里那条 basicAttack -> Exit(attacking == false)
///      就会自动带我们离开攻击,回到 playerIdle。
///
/// 连击窗口(Player 上的 comboResetTime,Inspector 里可调,用**时间戳**比较,不数倒计时):
///   进入本状态时看一眼"距离上一次攻击结束(这个攻击结束是在recover动画播放完之后打上时间戳)过去多久了":
///     · 超过 comboResetTime 秒 -> 从第 1 段重新打
///     · 还没超过              -> 接着上一段的下一段打
///

public class Player_BasicAttackState : PlayerState
{
    //=================== 绑定动画器数据 ====================
    private const string ComboStepParam = "comboStep";   // Int     打到第几段
    private const string IsRecoverParam = "isRecover";   // Bool    这一段播完是收招还是接下一段
    private const string StepEndParam = "stepEnd";       // Trigger 脚本通知"这一段结束了"
    //=====================================================
    private const int FirstComboStep = 1;         // 从第 1 段开始
    private const int MaxComboStep = 4;           // 一共 4 段

    public int CurrentComboStep = FirstComboStep;   // 现在打到第几段(初值 1,写在字段上)
    private bool attackBuffered;              // 这一段里玩家按过攻击键吗
    private bool inRecoverPhase;              // 现在是不是收招阶段
    private bool leaving;                     // 防止收招结束时被切两次状态
    private float lastComboEndTime;           // 上一次攻击是什么时候结束的(时间戳,连击窗口的起点)
    private float attackVelocityTimer;
    

    public Player_BasicAttackState(Player player, StateMachine stateMachine, string stateName)
        : base(player, stateMachine, stateName)
    {
        // 事件接收器就挂在 Animator 那个子物体上(Entity.Awake 已经把 anim 找好了)
       
    }

    public override void Enter()
    {
        base.Enter();   // EntityState.Enter() 会把 "attacking" 设为 true

        player.SetVelocity(0, rb.linearVelocity.y);   // 攻击时停下水平移动,免得滑步

        ResetComboStepIfNeeded();

        attackBuffered = false;
        inRecoverPhase = false;
        leaving = false;
        animStartOver = false;    // 清掉上一次可能残留的信号
        animEndOver = false;

        // 上传参数,之后动画器自己走:basicAttack -> empty -> Attack1
        anim.SetInteger(ComboStepParam, CurrentComboStep);
        anim.SetBool(IsRecoverParam, false);
        ApplyAttackVelocity();
    }


    public override void Update()
    {
        base.Update();   // 父类负责 stateTimer 和 yVelocity



        HandleAttackVelocity();

        // 缓存输入:这一段里按过就算数,不用卡在某一帧按
        if (input.Player.Attack.WasPerformedThisFrame())
            attackBuffered = true;

        if (animStartOver)
        {
            animStartOver = false;   // 只处理一次,免得重复决策
            RecoverOrNot();
        }

        if (animEndOver)
        {
            animEndOver = false;   // 只处理一次,免得重复决策
            anim.SetBool(IsRecoverParam, false);   // 免得下一段还在收招
            LeaveAttackState();
        }


    }

    // ==================== 下面两个是给"动画事件"调用的方法 ====================
    // 动画事件只会发给"和 Animator 同一个 GameObject"上的脚本,
    // 而 Animator 在子物体 Player/Animator 上,
    // 所以路径是: 动画事件 -> AnimationEventReceiver(挂在 Animator 子物体) -> Player -> 这里。



    public override void Exit()
    {
        base.Exit();   // attacking = false -> 动画器走 basicAttack -> Exit

        // 在这里记下"下次该打第几段",以及连击窗口的起点。
        // 注意 Exit() 是离开整个攻击状态时才会走的(打完收招、或者被打断),
        // 段与段之间的切换走的是 RecoverOrNot(),不会经过这里。
        CurrentComboStep++;
        lastComboEndTime = Time.time;

    }

    // ==================== 内部逻辑 ====================

    // 决策点:接下一段,还是收招
    private void RecoverOrNot()
    {
        if (inRecoverPhase) return;    // 已经在收招了就不再决策

        // 这一段里按过攻击键 -> 接下一段(第 4 段之后绕回第 1 段);没按 -> 收招


        if (attackBuffered)
        {
            CurrentComboStep++;               // 接下一段

            if (CurrentComboStep > MaxComboStep)      // 第 4 段之后绕回第 1 段
                CurrentComboStep = FirstComboStep;

            anim.SetInteger(ComboStepParam, CurrentComboStep);
            anim.SetBool(IsRecoverParam, false);

            // 关键一行：段与段之间不会再走 Enter()，状态一直是本状态。
            // 不在这里补一次，第 2/3/4 段就没有"后座"了 —— 表现就是"狂点攻击，后座消失"。
            ApplyAttackVelocity();
        }
        else
        {
            inRecoverPhase = true;     // 收招
            anim.SetBool(IsRecoverParam, true);
        }


        //=================================================================
        attackBuffered = false;

        anim.SetTrigger(StepEndParam); // AttackN -> empty -> 按参数选出口
    }

    private void LeaveAttackState()
    {
        if (leaving) return;
        leaving = true;

        if (player.groundDetected)
            stateMachine.ChangeState(player.idleState);
        else
            stateMachine.ChangeState(player.fallState);
    }


    private void ResetComboStepIfNeeded()
    {
        // ---- 连击窗口:用时间戳比较,不数倒计时 ----
        // 距上一次攻击结束超过 comboResetTime 秒 -> 从第 1 段重新开始;
        // 还没超过 -> comboStep 保持 Exit() 里 +1 过的值,也就是接着上一段的下一段打。
        if (Time.time - lastComboEndTime > player.comboResetTime)
            CurrentComboStep = FirstComboStep;

        //已经打完第 4 段,回到第 1 段
        if (CurrentComboStep > MaxComboStep)
            CurrentComboStep = FirstComboStep;
    }

    private void ApplyAttackVelocity()
    {
        // 保险：Inspector 里没填 attackVelocity 时，直接跳过而不是抛 IndexOutOfRange。
        // 数组只有 3 个元素也照样能用（第 4 段借用最后一个）。
        if (player.attackVelocity == null || player.attackVelocity.Length == 0)
        {
            player.SetVelocity(0, rb.linearVelocity.y);
            return;
        }

        int index = Mathf.Clamp(CurrentComboStep - 1, 0, player.attackVelocity.Length - 1);
        Vector2 attackVelocity = player.attackVelocity[index];

        attackVelocityTimer = player.attackVelocityDuration;
        player.SetVelocity(attackVelocity.x * player.facingDir, attackVelocity.y);
    }

    private void HandleAttackVelocity()
    {
        attackVelocityTimer -= Time.deltaTime;

        if (attackVelocityTimer < 0)
            player.SetVelocity(0, rb.linearVelocity.y);

    }

}
