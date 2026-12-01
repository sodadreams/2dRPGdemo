using UnityEngine;

/// 死亡：停住、放手让尸体落地、播死亡动画，然后销毁。
///
/// 注意它和别的状态不一样：一旦进来就不会再出去，
/// 所以退出这件事不用跟谁竞争，销毁时间由这里自己定。
public class Enemy_DeathState : EnemyState
{
    // 播完（或超时）之后再等多久销毁，给死亡特效留时间。普通 C# 类，Inspector 里看不到
    public float destroyDelay = 10f;

    private bool scheduled;   // 已经安排销毁了，别重复调
    private float elapsed;    // 进状态后过了多久

    public Enemy_DeathState(Enemy enemy, StateMachine stateMachine, string stateName)
        : base(enemy, stateMachine, stateName)
    {
    }

    public override void Enter()
    {
        base.Enter();

        enemy.SetVelocity(0f, 0f);

        // 浮空的敌人死了就别再飘着，让它掉下去。不想让它掉就删掉这一行
        if (enemy.isFlying)
            enemy.rb.gravityScale = 1f;

        // 尸体只和地面碰撞，不再挡玩家、也不再挡自己人。
        //
        // 为什么不用 col.enabled = false：关掉整个碰撞体 = 连地板都碰不到，
        // 尸体直接穿过地面掉出场景。
        //
        // 为什么不用"关碰撞体 + 重力 0，等 destroyDelay 再恢复重力"：
        // 那样尸体是停在半空中的（敌人本来就浮空），比掉下去更怪。
        //
        // excludeLayers = "这几层和我之间不产生物理接触，其它照旧"：
        //   玩家 → 穿过去；地面 → 照常接住；敌人 → 互不挤压。
        // 只影响物理碰撞，不影响 OverlapBox 查询（玩家挥刀还能碰到尸体，但已死无结算）。
        if (enemy.rb != null)
            enemy.rb.excludeLayers = LayerMask.GetMask("Player", "Enemy");

        elapsed = 0f;
        scheduled = false;

        // TODO: 死亡音效 / 爆炸特效 / 掉落物
    }

    public override void Update()
    {
        base.Update();

        elapsed += Time.deltaTime;

        if (scheduled) return;

        // 优先等动画播完；动画里没挂 Anim_EndOver 就 1 秒后强制走。
        // 用 elapsed 而不是 stateTimer：stateTimer 是上一个状态带过来的，不一定从 0 开始。
        if (animEndOver || elapsed > 1f)
        {
            scheduled = true;
            Object.Destroy(enemy.gameObject, destroyDelay);
        }
    }
}
