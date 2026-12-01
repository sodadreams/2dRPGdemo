using UnityEngine;

public class Player_JumpAttackState : PlayerState
{
    public Player_JumpAttackState(Player player, StateMachine stateMachine, string stateName) : base(player, stateMachine, stateName)
    {
    }

    private bool jumpAttackFinished = false;
    private const string jumpAttackPerformed = "jumpAttackPerformed";
    private const string jumpAttackStartOver = "jumpAttackStartOver";

    public override void Enter()
    {
        base.Enter();
        jumpAttackFinished = false;
        player.SetVelocity(player.jumpAttackVelocity.x * player.facingDir, player.jumpAttackVelocity.y);
    }

    public override void Update()
    {
        base.Update();

        if (player.groundDetected &&jumpAttackFinished == false)
        {
            jumpAttackFinished = true;
            anim.SetTrigger(jumpAttackPerformed);
            player.SetVelocity(0, rb.linearVelocity.y);
        }

        if ( player.groundDetected && animEndOver)
            stateMachine.ChangeState(player.idleState);

        if (animStartOver)
        {
            animStartOver = false;
            anim.SetBool(jumpAttackStartOver, true);
        }

    }

    public override void Exit()
    {
        base.Exit();
        anim.SetBool(jumpAttackStartOver, false);
    }

}
