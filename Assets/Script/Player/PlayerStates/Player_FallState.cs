using UnityEngine;

public class Player_FallState : Player_AiredState
{
    public Player_FallState(Player player, StateMachine stateMachine, string stateName) : base(player, stateMachine, stateName)
    {
    }

    public override void Update()
    {
        base.Update();
        if (stateMachine.currentState != this) return;//只要我已经不是当前状态了,我下面的代码就不执行了,因为父类可能已经切走了

        // 空中左右微调:有输入时才改速度,松手就保留原来的水平惯性(否则跳起来一松手会直接停在半空)
        if (player.moveInput.x != 0)
            player.SetVelocity(player.moveSpeed * player.moveInput.x, rb.linearVelocity.y);

        if(player.groundDetected)
            stateMachine.ChangeState(player.idleState); 
        if (player.wallDetected && player.moveInput.x != 0)
            stateMachine.ChangeState(player.wallSlideState);
        if (input.Player.Attack.WasPerformedThisFrame())
            stateMachine.ChangeState(player.jumpAttackState);


    }
}
