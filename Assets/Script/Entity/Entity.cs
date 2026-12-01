using System;
using UnityEngine;

public class Entity : MonoBehaviour
{
    public Rigidbody2D rb { get; private set; }
    public Animator anim { get; private set; }
    public Entity_Stats stats { get; private set; }
    public Entity_Health health { get; private set; }

    public event Action OnFlipped;
    public StateMachine stateMachine { get; private set; }
    private bool facingRight = true;
    public int facingDir { get; private set; } = 1;

    [Header("Ground Check")]
    public Transform groundCheck;
    public Transform wallCheck_1;
    public Transform wallCheck_2;
    public LayerMask whatIsGround;      // 检查器 里勾上 Ground
    [SerializeField] private float groundCheckDistance = .5f;
    [SerializeField] private float wallCheckDistance = .5f;
    public bool groundDetected { get; private set; }
    public bool wallDetected { get; private set; }

    public void HandleCollisionDetection()
    {

        groundDetected = Physics2D.Raycast(groundCheck.position, Vector2.down, groundCheckDistance, whatIsGround); // 检测地面
        bool wallCheck1 = Physics2D.Raycast(wallCheck_1.position, new Vector2(facingDir, 0), wallCheckDistance, whatIsGround); // 检测墙壁
        bool wallCheck2 = Physics2D.Raycast(wallCheck_2.position, new Vector2(facingDir, 0), wallCheckDistance, whatIsGround); // 检测墙壁

        wallDetected = wallCheck1 && wallCheck2;// 两个点都检测到才算碰到墙壁
    }



    public virtual void Awake()
    {
        // 忘了在检查器里勾 LayerMask 时,默认用 Ground 层,免得永远检测不到地面
        if (whatIsGround.value == 0)
        {
            int groundIndex = LayerMask.NameToLayer("Ground");
            if (groundIndex >= 0)
                whatIsGround = 1 << groundIndex;
        }

        anim = GetComponentInChildren<Animator>();

        rb = GetComponent<Rigidbody2D>();
        stateMachine = new StateMachine();
        stats = GetComponent<Entity_Stats>();
        health = GetComponent<Entity_Health>();

    }


    protected virtual void Update()       //update里的函数在unity运行时,每帧都会被调用一次
    {
        HandleCollisionDetection();//检测地面等

    }

    public void SetVelocity(float xVelocity, float yVelocity)
    {
        rb.linearVelocity = new Vector2(xVelocity, yVelocity);
        HandleFlip(xVelocity);
    }

    public void HandleFlip(float xVelocity)
    {
        if (xVelocity > 0 && facingRight == false)
            Flip();
        else if (xVelocity < 0 && facingRight)
            Flip();
    }


    public void Flip()
    {
        transform.Rotate(0, 180, 0);
        facingRight = !facingRight;
        //相当于转换器
        //等于号前面是true就转换为false,
        //相反,前面是false就转换为true
        facingDir = facingDir * -1;

        OnFlipped?.Invoke(); //触发事件   
    }


    protected virtual void OnDrawGizmos()//绘制出检测地面和墙壁的射线,方便调试
    {
        Gizmos.DrawLine(groundCheck.position, groundCheck.position + new Vector3(0, -groundCheckDistance));

        Gizmos.DrawLine(wallCheck_1.position, wallCheck_1.position + new Vector3(facingDir * wallCheckDistance, 0));
        Gizmos.DrawLine(wallCheck_2.position, wallCheck_2.position + new Vector3(facingDir * wallCheckDistance, 0));


    }
    //=========================动画到达某一帧代码主动触发的方法=========================
    
   

   

    public void AnimationStartOver()
    {
        stateMachine.currentState.AnimStartOver();
    }

    public void AnimationEndOver()
    {
        stateMachine.currentState.AnimEndOver();
    }

    //=================================================================================
}
