using UnityEngine;

/// 移动：靠近玩家 + 决定下一步打什么。
/// 这个状态同时是敌人的"大脑"，攻击决策放在这里而不是每个攻击状态里，
/// 和 Player_IdleState 决定"该不该动"是同一个道理。
///
/// 走位规则（刻意做得简单）：比 keepDistance 远就压上去，进了就站住等出手。
/// 没有后撤——早期版本有"贴脸且冷却中会后撤"，会让敌人像在躲，打起来很别扭。
public class Enemy_MoveState : EnemyState
{
    public Enemy_MoveState(Enemy enemy, StateMachine stateMachine, string stateName)
        : base(enemy, stateMachine, stateName)
    {
    }

    public override void Update()
    {
        base.Update();

        if (!enemy.HasTarget)
        {
            enemy.SetVelocity(0f, enemy.HoverVelocity());
            return;
        }

        float dist = enemy.DistanceXToTarget();
        float dx = enemy.target.position.x - enemy.transform.position.x;

        // ---- 1. 先决定要不要出手。攻击的优先级必须高于走位 ----
        // 顺序反了的话：玩家一靠近，它先"后撤"把距离拉开，等判断时又不够近了 → 永远进不了近战
        if (enemy.CanAttack)
        {
            if (dist <= enemy.meleeRange)
            {
                stateMachine.ChangeState(enemy.meleeState);
                return;
            }

            if (dist <= enemy.throwRange)
            {
                stateMachine.ChangeState(enemy.throwState);
                return;
            }
        }

        // ---- 2. 再决定往哪走：只往前压，不后退 ----
        // 距离超过 keepDistance 就朝玩家走；进了 keepDistance 之内就站住等出手。
        // 想让它更"莽"，把 Inspector 里的 Keep Distance 调小到 meleeRange 附近（比如 1.5）即可。
        float dir = 0f;
        if (dist > enemy.keepDistance)
            dir = Mathf.Sign(dx);

        enemy.SetVelocity(dir * enemy.moveSpeed, enemy.HoverVelocity());

        // ---- 3. 玩家跑出视野就回家 ----
        if (dist > enemy.sightRange)
            stateMachine.ChangeState(enemy.idleState);

        // TODO: 想加"被打断/绕到玩家背后/二阶段换行为"，都在这个状态里加
    }
}
