using UnityEngine;

public class Player_MoveState : Player_GroundedState
{
    public Player_MoveState(Player player, StateMachine stateMachine,string stateName)
        : base(player, stateMachine,stateName)
    {
    }

   
    public override void Update()
    {
        base.Update();
        if (stateMachine.currentState != this) return;   // 父类可能已经切走了(起跳/走出平台)

        player.SetVelocity(player.moveSpeed * player.moveInput.x, rb.linearVelocity.y);

        if (player.moveInput.x == 0 )
        {
            stateMachine.ChangeState(player.idleState);
        }
    }

}