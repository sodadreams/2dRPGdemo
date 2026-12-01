using UnityEngine;

/// 敌人状态的基类。
/// 和 PlayerState 一样：把 enemy / rb / anim 三样东西在构造时抓一次，
/// 子类就不用每个状态都 GetComponent 一遍。
public class EnemyState : EntityState
{
    protected Enemy enemy;

    public EnemyState(Enemy enemy, StateMachine stateMachine, string stateName)
        : base(stateMachine, stateName)
    {
        this.enemy = enemy;
        rb = enemy.rb;
        anim = enemy.anim;
    }

    public override void Enter()
    {
        base.Enter();

        // 调试用：每次进状态打一行。排查"敌人不动了/不攻击了"最快的手段
        // 就是看它到底卡在哪个状态里。稳定后可以关掉 Enemy 上的「输出状态日志」
        if (enemy.debugStateLog)
            Debug.Log($"[{enemy.name}] 进入状态：{stateName}", enemy);
    }

    public override void Update()
    {
        base.Update();          // stateTimer 在这里自己减

        // ---- 决策点 1：死亡 ----
        // 死亡优先级最高，任何状态都会被这里抓去播死亡。
        // 注意不是从 Entity_Health 的回调里直接 ChangeState —— 那会在动画事件/伤害结算
        // 执行到一半的时候切状态，Exit() 和回调打架。回调只改 isDead，由这里决定什么时候切。
        if (enemy.health.isDead)
        {
            if (stateMachine.currentState != enemy.deathState)
                stateMachine.ChangeState(enemy.deathState);
            return;
        }

        // ---- 决策点 2：玩家死了就收手 ----
        // 不在这里切的话，敌人会对着尸体继续扔子弹（玩家只是 isDead，物体还在场景里）。
        // 和死亡一样是全项目唯一入口，别在每个状态里各写一遍。
        if (enemy.TargetIsDead && stateMachine.currentState != enemy.idleState)
        {
            stateMachine.ChangeState(enemy.idleState);
            return;
        }

        // ---- 决策点 3：转阶段 ----
        // 全项目唯一的转阶段入口。别在每个状态里各写一遍，漏一个就永远不转。
        // 三个条件缺一不可：
        //   phaseTwoPending  血量到线了（由 Enemy.HandleHealthChanged 置位）
        //   phase == 1       还没进过二阶段，防止重复触发
        //   不是本状态      防止转阶段演出自己被自己再拉一次
        if (enemy.phaseTwoPending && enemy.phase == 1
            && stateMachine.currentState != enemy.phaseTwoState)
        {
            stateMachine.ChangeState(enemy.phaseTwoState);
        }
    }
}
