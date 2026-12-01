using UnityEngine;

/// 待机：原地悬停，看见玩家就进 Move。
public class Enemy_IdleState : EnemyState
{
    public Enemy_IdleState(Enemy enemy, StateMachine stateMachine, string stateName)
        : base(enemy, stateMachine, stateName)
    {
    }

    public override void Update()
    {
        base.Update();

        // 待机也要悬停，否则会像块砖头一样挂在天上
        enemy.SetVelocity(0f, enemy.HoverVelocity());

        if (!enemy.HasTarget) return;

        // 玩家已经死了就老实待着。
        // 少了这一句会和 EnemyState.Update 里"玩家死了回 idle"打乒乓球：
        // 这里把它推去 move，下一帧 move 又被推回 idle，每帧来回切一次。
        if (enemy.TargetIsDead) return;

        // TODO: 想加"发现玩家先停顿一下/播一个警觉动画"就放这里
        if (enemy.DistanceXToTarget() <= enemy.sightRange)
            stateMachine.ChangeState(enemy.moveState);
    }
}
