using UnityEngine;

/// 转阶段演出：定住 + 无敌 + 播一段变身动画，播完进二阶段。
///
/// 触发靠 EnemyState.Update 里那句统一检查，它不会重复触发：
///   Enter 里立刻消费掉 phaseTwoPending，phase 等到 Exit 才改成 2。
///   两个动作分开写，是为了让"演出中"和"已进入二阶段"是两个明确不同的时刻。
public class Enemy_PhaseTwoState : EnemyState
{
    public Enemy_PhaseTwoState(Enemy enemy, StateMachine stateMachine, string stateName)
        : base(enemy, stateMachine, stateName)
    {
    }

    public override void Enter()
    {
        base.Enter();

        enemy.phaseTwoPending = false;      // 消费标志，免得基类检查再拉一次

        // 演出期间不掉血。Enemy_Health.AttackEvaded() 读的就是这个开关
        if (enemy.enemyHealth != null)
            enemy.enemyHealth.invulnerable = true;

        enemy.FaceDirection(enemy.DirToTarget());
        enemy.SetVelocity(0f, 0f);          // 定在空中

        // TODO: 想加震屏 / 红光 / 音效，都放这里
    }

    public override void Update()
    {
        base.Update();

        enemy.SetVelocity(0f, 0f);          // 演出期间不许飘走

        // 动画里没挂 Anim_EndOver 事件时靠兜底时间脱身，否则会永远定在这里
        if (animEndOver || stateTimer <= -1.5f)
            stateMachine.ChangeState(enemy.idleState);
    }

    public override void Exit()
    {
        // 先收无敌，再改数值，最后 base.Exit() 关掉动画 bool
        if (enemy.enemyHealth != null)
            enemy.enemyHealth.invulnerable = false;

        enemy.phase = 2;
        enemy.attackCooldown = enemy.phaseTwoCooldown;
        enemy.nextAttackTime = Time.time + enemy.attackCooldown;

        base.Exit();
    }
}
