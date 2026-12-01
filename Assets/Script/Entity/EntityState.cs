using UnityEngine;

public abstract class EntityState
{
    protected StateMachine stateMachine;
    protected string stateName;

    protected Animator anim;
    protected Rigidbody2D rb;
    protected float stateTimer;//状态计时器
    
   
    protected bool animStartOver;
    protected bool animEndOver;

    public EntityState(StateMachine stateMachine, string stateName)
    {
        this.stateMachine = stateMachine;
        this.stateName = stateName;
    }

    public virtual void Enter()
    {
        anim.SetBool(stateName, true);
        // 进入状态时清掉上一次残留的动画事件标记
        // 两个都要清,否则上一轮的 true 会漏进来

        animEndOver = false;
        animStartOver = false;
    }

    public virtual void Update()
    {
        stateTimer -= Time.deltaTime;
        UpdateAnimationParameters();//调用的这个方法,如果子类中有重写,就会调用子类的重写方法

    }

    public virtual void Exit()
    {

        anim.SetBool(stateName, false);
    }





   

   
   
    public void AnimStartOver()//动画事件调用的方法
    {
        animStartOver = true;
    }

    public void AnimEndOver()//动画事件调用的方法
    {
        animEndOver = true;
    }


    public virtual void UpdateAnimationParameters()
    {

    }

}