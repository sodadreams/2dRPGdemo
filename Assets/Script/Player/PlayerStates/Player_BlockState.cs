using UnityEngine;

/// <summary>
/// 格挡状态：start（前摇）→ pose（长按姿势）→ blocking（受击）→ end（后摇）。
///
/// 和 Player_DashState 是同一个套路：四个阶段不是四个状态类，而是本状态内部的 blockPhase。
///   · start    —— 前摇，玩家不能取消
///   · pose     —— 按住 Q 的循环姿势。这段时间挨打 = 普通格挡
///   · blocking —— 挨打之后播的受击动画。还在播的时候又挨打 → 从头重播
///   · end      —— 后摇，玩家同样不能取消。这段时间挨打 = 完全不挡（故意的惩罚窗口）
///
/// 动画器那边只认一个信号：isBlock（跟状态名同名的 bool）。
/// 它只在 Exit() 里被 base.Exit() 置 false，所以"脚本什么时候退，动画器就什么时候出状态机"。
/// </summary>
public class Player_BlockState : PlayerState
{
    public Player_BlockState(Player player, StateMachine stateMachine, string stateName) : base(player, stateMachine, stateName)
    {
    }

    //=====绑定动画器数据======
    private const string BlockSuccess = "blockSuccess";        // Trigger：播受击动画（"从头重播"也靠它）
    private const string BlockStartOver = "blockStartOver";    // start 播完了 → pose
    private const string BlockBackToPose = "blockBackToPose";  // 受击播完了 → 回 pose
    private const string BlockOver = "blockOver";              // 该收尾了 → end
    //========================

    // 设置四个阶段
    private const int PhaseStart = 0;
    private const int PhasePose = 1;
    private const int PhaseBlocking = 2;
    private const int PhaseEnd = 3;

    private int blockPhase;         // 格挡阶段：0 start, 1 pose, 2 blocking, 3 end
    private float blockEnterTime;   // 进入本状态的时间戳，完美窗口从这里开始算
    private bool wasHit;        // 收到一刀"被挡下来"的攻击，等 Update 去播受击动画
    private bool hadPerfectBlock;   // 这一次格挡里打出过完美没有（只影响 Exit 里的冷却）

    /// <summary>
    /// 这一帧挨的打算不算"被挡下来"的格挡：start、pose、blocking 三个阶段都算。
    /// end（后摇）故意不算 —— 后摇里挨打就是实打实地挨打。
    /// </summary>
    public bool IsBlocked =>
        blockPhase == PhaseStart || blockPhase == PhasePose || blockPhase == PhaseBlocking;

    /// <summary>
    /// 这一帧挨的打算不算完美格挡：**纯粹按时间算** —— 从按下 Q 那一刻起，过了多少秒。
    /// 和动画播到哪一段没关系：perfectBlockWindow 设得比前摇还长时，就算已经进了 pose、
    /// 甚至正在播受击动画，只要时间还没到，这一刀就仍然是完美格挡。
    /// 唯一的额外条件是不能在 end 后摇里（那段时间本来就不格挡，自然也谈不上完美）。
    /// </summary>
    public bool IsPerfectBlock =>
        IsBlocked && Time.time - blockEnterTime <= player.perfectBlockWindow;

    /// <summary>这一次格挡里有没有打出过完美（Exit 用它决定要不要进冷却）</summary>
    public bool HadPerfectBlock => hadPerfectBlock;

    public override void Enter()
    {
        base.Enter();               // 转状态的时候 isBlock 自动被设置为 true 了

        blockPhase = PhaseStart;//标记,进入格挡start阶段
        blockEnterTime = Time.time;//开始计时,用于完美格挡窗口计算
        wasHit = false;
        hadPerfectBlock = false;

        ClearAnimSignals();

        player.SetVelocity(0f, rb.linearVelocity.y);   // 举盾就站定，别带着跑步惯性滑出去
    }

    public override void Update()
    {
        base.Update();

        bool blockWasPressed = input.Player.Block.IsPressed();

        // 格挡期间一直站定（只清水平速度，下落速度保留，不然在空中会挂住）
        player.SetVelocity(0f, rb.linearVelocity.y);

        // 受伤优先于阶段推进：否则这一帧刚挨打，下一帧又把 start 播完了，受击动画就丢了
        if (wasHit)
        {
            wasHit = false;

            if (blockPhase != PhaseEnd)   // 后摇里挨的打根本没被挡住，不该播受击动画
            {
                GoBlocking();//播放格挡期间受击动画,进入blocking阶段
                return;
            }
        }

        switch (blockPhase)
        {
            case PhaseStart:
                // 前摇：不能取消，只能等它播完
                if (animStartOver)
                {
                    animStartOver = false;

                    if (blockWasPressed) GoPose();
                    else GoEnd();
                }
                break;

            case PhasePose:
                // 姿势是循环播的，唯一会变的就是"松开 Q"
                if (!blockWasPressed) GoEnd();
                break;

            case PhaseBlocking:
                // 受击动画播完：还按着就回姿势，松手了就收尾
                if (animEndOver)
                {
                    animEndOver = false;

                    if (blockWasPressed) GoPose();
                    else GoEnd();
                }
                break;

            case PhaseEnd:
                // 后摇播完 → 现在才真正离开格挡状态
                if (animEndOver)
                {
                    animEndOver = false;
                    LeaveBlockState();
                }
                break;
        }
    }

    /// <summary>
    /// 由 Player_Health 在"这一刀被格挡下来"的时候调用。
    /// perfect = 完美格挡（这里只记账，真正切阶段在 Update 里做统一判断）。
    /// </summary>
    public void NotifyBlockedHit(bool perfect)
    {
        if (perfect) hadPerfectBlock = true;
        wasHit = true;
    }

    //===========================  阶段之间的切换  ==========================

    private void GoBlocking()
    {
        blockPhase = PhaseBlocking;
        animStartOver = false;
        animEndOver = false;

        // 这三个 bool 都是"出线条件"，进受击之前必须全部收起来：
        // 否则 pose→block 那一帧就会被它们抢着转走，受击动画一帧都播不出来
        anim.SetBool(BlockStartOver, false);
        anim.SetBool(BlockBackToPose, false);
        anim.SetBool(BlockOver, false);

        // Trigger 是"从头再播一遍"的唯一办法：自环 block→block 上挂的就是它
        anim.SetTrigger(BlockSuccess);
    }

    private void GoPose()
    {
        blockPhase = PhasePose;
        animStartOver = false;
        animEndOver = false;

        anim.SetBool(BlockOver, false);
        anim.SetBool(BlockBackToPose, true);    // block→pose：受击播完回姿势
        anim.SetBool(BlockStartOver, true);     // start→pose：前摇播完进姿势
    }

    private void GoEnd()
    {
        blockPhase = PhaseEnd;
        animStartOver = false;
        animEndOver = false;

        // start→pose 排在 start→end 前面，所以 start 阶段收尾时这个必须清掉，否则会转去 pose
        anim.SetBool(BlockStartOver, false);
        anim.SetBool(BlockBackToPose, false);
        anim.SetBool(BlockOver, true);
    }

    /// <summary>真正离开格挡状态，交给"本该在的状态"</summary>
    private void LeaveBlockState()
    {
        if (!player.groundDetected)
            stateMachine.ChangeState(player.fallState);
        else if (player.moveInput.x != 0)
            stateMachine.ChangeState(player.moveState);
        else
            stateMachine.ChangeState(player.idleState);
    }

    public override void Exit()
    {
        // 冷却从"退出格挡"算，和 dash 同一个道理：
        //   · 这一次打出过完美格挡 → 冷却直接清零，随打随挡（奖励）
        //   · 没打出完美（包括空按一下、只吃了普通格挡） → 从现在开始算冷却，防狂点 Q
        // 冷却秒数不在 Player 上写死，由技能总管读 block 的技能 SO（Skill_DataSO.cooldown）
        if (hadPerfectBlock) Player_SkillManager.ResetBlockCooldown();
        else Player_SkillManager.StartBlockCooldown();

        ClearAnimSignals();

        blockPhase = PhaseStart;
        wasHit = false;
        hadPerfectBlock = false;

        player.SetVelocity(0f, rb.linearVelocity.y);

        base.Exit();                // 最后才把 isBlock 置 false → 动画器出状态机
    }

    /// <summary>清掉所有"出线条件"，免得残留信号让动画器漏播 / 多播一次</summary>
    private void ClearAnimSignals()
    {
        anim.SetBool(BlockStartOver, false);
        anim.SetBool(BlockBackToPose, false);
        anim.SetBool(BlockOver, false);

        // Trigger 不会自己消费掉，残留一次就会在下次举盾时凭空播一遍受击动画
        anim.ResetTrigger(BlockSuccess);
    }
}
