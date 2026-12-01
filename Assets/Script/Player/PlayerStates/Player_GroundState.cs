public class Player_GroundedState : PlayerState
{
    public Player_GroundedState(Player player, StateMachine stateMachine,string stateName)
        : base(player, stateMachine,stateName)
    {

    }


    public override void Update()
    {
        base.Update();
        if (stateMachine.currentState != this) return;

        if (input.Player.Jump.WasPressedThisFrame())//决定了只有在站在地上按跳跃键才会进入跳跃状态
        {
            stateMachine.ChangeState(player.jumpState);
            return;
        }
        if (!player.groundDetected)
        {
            stateMachine.ChangeState(player.fallState);
            return;
        }

        // 站在地上按攻击键 -> 进入攻击状态(从第 1 段开始)
        if (input.Player.Attack.WasPerformedThisFrame())
            stateMachine.ChangeState(player.basicAttackState);

       
    }
}