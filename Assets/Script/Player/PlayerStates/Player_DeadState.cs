using UnityEngine;

/// 死亡：停输入、尸体躺地上。进来之后不会再出去。
public class Player_DeadState : PlayerState
{
    public Player_DeadState(Player player, StateMachine stateMachine, string stateName) : base(player, stateMachine, stateName)
    {
    }

    public override void Enter()
    {
        base.Enter();   // EntityState.Enter 会把 Animator 的 isDead 参数置 true，动画器自己切到死亡

        // 停输入：之后所有 Player.* 的 WasPressedThisFrame 都不会再亮。
        //
        // 注意这里是 input.Player.Disable()（只停玩法 map），不是 input.Disable()（整个资产）。
        // 区别：asset 级的 Disable 会把 UI map 也一起关掉 —— 如果哪天有人用 Player 这份
        // 输入实例去监听"重开/暂停"这类系统键，玩家一死就再也按不动了。
        // 死亡状态的意图本来就是"关掉玩法输入"，不是"关掉这个资产里的所有东西"。
        input.Player.Disable();

        // 尸体要"躺在地上"，所以物理千万不能关。
        // rb.simulated = false 会让死于半空的人直接挂在天上（重力、碰撞全停）。
        // 只把水平速度清掉：别带着跑步/冲刺的惯性滑出去。
        player.SetVelocity(0f, rb.linearVelocity.y);

        // 敌人踩不到、推不动尸体（只影响物理接触，不影响攻击判定）
        if (rb != null)
            rb.excludeLayers = LayerMask.GetMask("Enemy");
    }

    public override void Update()
    {
        // 故意不调 base.Update()：
        // PlayerState.Update 里是唯一的冲刺入口，死了不该再响应任何输入。
        // 也不用在这里切状态 —— 死亡状态不离开。
    }
}
