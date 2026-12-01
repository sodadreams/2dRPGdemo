using UnityEngine;

/// 远程：播一次投掷动画，动画播到"松手"那一帧才真正把东西扔出去，播完回 Move。
///
/// 出手时机由动画事件 ThrowTrigger 决定（enemyRangedAttack.anim 第 0.333 秒那一帧）：
/// 动画播一次 → 事件触发一次 → Enemy.ThrowProjectile() → 这里 OnThrowEvent() → 一发子弹。
/// 这样"画面扔出去"和"子弹飞出去"永远同一帧，改动画速度也不用回来调代码。
///
/// 注意 enemyRangedAttack 这个片段必须关掉 Loop Time，否则播完会回到第 0 帧重播、事件也再触发一次。
public class Enemy_ThrowState : EnemyState
{
    /// 最短停留时间（秒）。低于它，任何理由都不许离开这个状态。
    /// 动画本身 0.56 秒，加上 0.25 秒过渡，小于这个值动画根本来不及播出来；
    /// 且没有它会让"进状态→下一帧就被残留的 Anim_EndOver 弹走"，动画一闪而过甚至看不见。
    private const float MinStateTime = .65f;

    /// 一直等不到 Anim_EndOver 时的兜底时长（秒）。防止动画事件没挂导致永久卡死
    private const float FallbackTime = 1.5f;

    private float elapsed;      // 进状态后过了多久
    private bool thrown;        // 这一次已经扔过了

    public Enemy_ThrowState(Enemy enemy, StateMachine stateMachine, string stateName)
        : base(enemy, stateMachine, stateName)
    {
    }

    public override void Enter()
    {
        base.Enter();

        enemy.StartAttackCooldown();
        enemy.FaceDirection(enemy.DirToTarget());
        enemy.SetVelocity(0f, enemy.HoverVelocity());

        elapsed = 0f;
        thrown = false;
    }

    public override void Update()
    {
        base.Update();

        // 每帧重新面向玩家（玩家绕到背后也能跟上），同时站定不飘
        enemy.FaceDirection(enemy.DirToTarget());
        enemy.SetVelocity(0f, enemy.HoverVelocity());

        elapsed += Time.deltaTime;

        // 最短停留时间没到，不许走。动画没播完就被弹走 = "没看到扔的动作，子弹却飞出来了"
        if (elapsed < MinStateTime)
            return;

        // 正常结束靠动画末尾的 Anim_EndOver 事件；没挂事件时靠兜底时间脱身
        if (animEndOver || elapsed >= FallbackTime)
            stateMachine.ChangeState(enemy.moveState);
    }

    /// 动画播到"松手"那一帧时，由 Enemy.ThrowProjectile() 调过来。
    /// thrown 这个锁保证一次状态只出一发——事件万一挂了两帧也只有第一帧生效。
    public void OnThrowEvent()
    {
        if (thrown) return;

        thrown = true;
        Throw();
    }

    public override void Exit()
    {
        // 动画里没有 ThrowTrigger 事件（或这一轮被死亡/转阶段打断）时，扔不出去就该响一声，
        // 不要默默吞掉——否则表现就是"敌人抬手了但没子弹"，很难查
        if (!thrown && !enemy.health.isDead)
            Debug.LogWarning($"{enemy.name} 这一轮投掷没有触发 ThrowTrigger 动画事件，没扔出东西。" +
                             "检查 enemyRangedAttack 片段里有没有这个事件", enemy);

        base.Exit();
    }

    private void Throw()
    {
        if (enemy.launcher == null)
        {
            Debug.LogError($"{enemy.name} 没有 Enemy_Launcher 组件，扔不出东西", enemy);
            return;
        }

        // 方向是"玩法事实"，由状态机算好传下去。
        // 不要读 enemy.facingDir：转身是 SetVelocity → HandleFlip 干的，
        // 出招这一帧它可能还是旧值（dash 特效踩过同一个坑）。
        enemy.launcher.Throw(enemy.DirToTarget());

        // TODO: 二阶段想"一次扔三发扇形"，就在这里循环三次并改角度
    }
}
