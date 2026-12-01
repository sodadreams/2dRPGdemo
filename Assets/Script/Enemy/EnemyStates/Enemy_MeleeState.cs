using UnityEngine;

/// 近战：原地转身出手，动画播完回 Move。
///
/// 伤害不写在这里：在攻击动画的关键帧上挂 AnimationEvent → AttackTrigger()，
/// 它会走 AnimationEventReceiver → Entity_Combat.PerformAttack()，
/// 判定框用的是敌人身上 Entity_Combat 里配的 targetCheck / whatIsTarget。
public class Enemy_MeleeState : EnemyState
{
    /// 最短停留时间（秒）。低于它任何理由都不许离开：
    /// 动画来不及重播时 Anim_EndOver 会提前到达，状态会被瞬间弹走，攻击事件根本来不及触发
    private const float MinStateTime = .45f;

    /// 动画事件没挂 / 没触发时的兜底时长（秒）
    private const float FallbackTime = 1.2f;

    private float elapsed;      // 进状态后过了多久

    public Enemy_MeleeState(Enemy enemy, StateMachine stateMachine, string stateName)
        : base(enemy, stateMachine, stateName)
    {
    }

    public override void Enter()
    {
        base.Enter();

        enemy.StartAttackCooldown();               // 出手就记账，别忘了
        enemy.FaceDirection(enemy.DirToTarget());  // 原地也要先面向玩家，否则会背对着打
        enemy.SetVelocity(0f, enemy.HoverVelocity());

        elapsed = 0f;
    }

    public override void Update()
    {
        base.Update();

        // 每帧重新面向玩家：玩家绕到背后，下一帧就转过来。
        // 只在 Enter 里转向的话，玩家绕过去就永远只看到它的后背
        enemy.FaceDirection(enemy.DirToTarget());
        enemy.SetVelocity(0f, enemy.HoverVelocity());   // 打一半飘走会很蠢

        elapsed += Time.deltaTime;

        // 最短停留时间没到，不许走。动画没播完就能被弹走，就会出现"挥了但不掉血"
        if (elapsed < MinStateTime)
            return;

        // 正常结束靠动画里的 Anim_EndOver 事件；没挂事件时靠兜底时间脱身
        if (animEndOver || elapsed >= FallbackTime)
            stateMachine.ChangeState(enemy.moveState);
    }
}
