using UnityEngine;

public class PlayerState : EntityState
{
    protected Player player;
    protected PlayerInputSet input;
    



    public PlayerState(Player player, StateMachine stateMachine, string stateName)
        : base(stateMachine, stateName)
    {
        this.player = player;
        rb = player.rb;
        anim = player.anim;
        input = player.input;
    }

    public override void Update()
    {
        base.Update();

        // 冲刺不能打断自己：ChangeState 没有同状态保护，重复切进 dashState 会让 dashPhase
        // 倒回 DashStart，却等不到已经播完的 Dash_Start 事件，结果永久卡住（gravityScale 一直是 0）
        // 最后一行把所有事交给技能总管：解锁了没 + 在不在冷却里 + 冷却多长（读 dash 的 SO）。
        // 这个检测是所有状态唯一的冲刺入口。
        if (input.Player.Dash.WasPressedThisFrame()
            && stateMachine.currentState != player.dashState
            && Player_SkillManager.CanUseDash)
        {
            stateMachine.ChangeState(player.dashState);
        }

        // 格挡入口：所有 PlayerState 共用这一个，所以每个状态都能随时举盾
        // 条件：
        //   · currentState != blockState —— ChangeState 没有同状态保护，每帧重进会让 start 永远播不完
        //   · groundDetected —— 先只允许地面格挡（想开空中格挡，把这个条件删掉）
        //   · 只从 idle / move 起手 —— 攻击、冲刺、墙滑途中按 Q 不会把它们打断
        //     （死亡状态根本不调 base.Update()，所以死了按 Q 也不会亮）
        //   · CanUseBlock —— 解锁了没 + 在不在冷却里（冷却秒数来自 block 的 SO）
        if (input.Player.Block.WasPressedThisFrame()
            && stateMachine.currentState != player.blockState
            && player.groundDetected
            && (stateMachine.currentState == player.idleState || stateMachine.currentState == player.moveState)
            && Player_SkillManager.CanUseBlock
            )
        {
            stateMachine.ChangeState(player.blockState);
        }

        // 技能树（Tab）的开关不在这里 —— 它属于 UI，放在 Player.Update() 里，
        // 这样死亡状态下也能按，而且以后加"暂停"只需要改那一处。
    }



    public override void UpdateAnimationParameters()
    {
        base.UpdateAnimationParameters();
        anim.SetFloat("yVelocity", rb.linearVelocity.y);   // 将yVelocity数据喂给混合树

    }
}
