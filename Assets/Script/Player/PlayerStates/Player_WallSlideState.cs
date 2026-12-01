using UnityEngine;
using UnityEngine.PlayerLoop;

public class Player_WallSlideState : PlayerState
{
    private SpriteRenderer spriteRenderer;

    public Player_WallSlideState(Player player, StateMachine stateMachine, string stateName) : base(player, stateMachine, stateName)
    {
        spriteRenderer = player.GetComponentInChildren<SpriteRenderer>();
    }

   
    private const string WallSlideStartOver = "wallSlideContactOver"; // start 播完了 → 进 loop

    // 壁滑贴图里人物在帧内比 pivot 偏左 8.5px，flipX 之后变成偏右，就会嵌进墙里。
    // 8.5px ÷ 128 PPU × 2（Animator 子物体缩放）≈ 0.13，把动画子物体反向挪回来对齐碰撞体。
    private const float SpritePivotFix = 0.13f;// 贴图偏移修正量(ai改的)

    public override void Enter()
    {
        base.Enter();
        //=============================================================
        // 壁滑贴图是挂在“左边”墙上画的，和其余动画朝向相反，进状态镜像回来
        //ai帮忙修改的精灵贴图,别动,省的自己去拖中心轴点
        spriteRenderer.flipX = true;
        spriteRenderer.transform.localPosition = new Vector3(-SpritePivotFix, 0f, 0f);
        //=============================================================
    }

    public override void Update()
    {
        base.Update();
        HandleWallSlide();



        if (player.groundDetected)
        {
            stateMachine.ChangeState(player.idleState);
        }
        else if (!player.wallDetected)
        {
            stateMachine.ChangeState(player.fallState);
        }
        else if(input.Player.Jump.WasPressedThisFrame())
        {
            stateMachine.ChangeState(player.wallJumpState);
        }


        if (animStartOver)
        {
           
            anim.SetBool(WallSlideStartOver, true);
        }
            



    }


    public override void Exit()
    {
        base.Exit();
        spriteRenderer.flipX = false;
        spriteRenderer.transform.localPosition = Vector3.zero;
        animStartOver = false;
        anim.SetBool(WallSlideStartOver, false);

    }




    private void HandleWallSlide()
    {

        if (player.moveInput.y < 0)
            player.SetVelocity(player.moveInput.x, rb.linearVelocity.y);
        else
            player.SetVelocity(player.moveInput.x, rb.linearVelocity.y * player.wallSlideSlowMultiplier);
        

        
    }
}

