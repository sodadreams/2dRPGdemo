public class Player_JumpState : Player_AiredState
{
    public Player_JumpState(Player player, StateMachine stateMachine, string stateName) : base(player, stateMachine, stateName)
    {
    }

    public override void Enter()
    {
        base.Enter();
        player.SetVelocity(rb.linearVelocity.x, player.jumpForce);
    }

    public override void Update()
    {
        base.Update();
        if (stateMachine.currentState != this) return;
        if (rb.linearVelocity.y < 0f)
            stateMachine.ChangeState(player.fallState);     // 上升结束→下落
        if (player.wallDetected && !player.groundDetected)
            stateMachine.ChangeState(player.wallSlideState); // 碰到墙→壁滑
        if (input.Player.Attack.WasPerformedThisFrame())
            stateMachine.ChangeState(player.jumpAttackState);
    }
}
