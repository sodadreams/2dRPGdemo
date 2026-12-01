using UnityEngine;

public class Player_WallJumpState : PlayerState
{
    public Player_WallJumpState(Player player, StateMachine stateMachine, string stateName) : base(player, stateMachine, stateName)
    {
    }

    public override void Enter()
    {
        base.Enter();
        // 计算墙跳的水平速度方向
       
        player.SetVelocity(player.wallJumpForceX * -player.facingDir, player.wallJumpForceY);
    }

    public override void Update()
    {
        base.Update();
        if (stateMachine.currentState != this) return;   // 父类可能已经切走了(起跳/掉落),本帧不再判断移动
        // 空中左右微调:有输入时才改速度,松手就保留原来的水平惯性(否则跳起来一松手会直接停在半空)
        if (player.moveInput.x != 0)
            player.SetVelocity(player.moveSpeed * player.moveInput.x, rb.linearVelocity.y);
        
        if (rb.linearVelocity.y < 0)
            stateMachine.ChangeState(player.fallState);

        if (player.wallDetected)
            stateMachine.ChangeState(player.wallSlideState);



    }


    public override void Exit()
    {
        base.Exit();
    }

}
