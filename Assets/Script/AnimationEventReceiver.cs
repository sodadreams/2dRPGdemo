using UnityEngine;

/// 动画事件接收器。

public class AnimationEventReceiver : MonoBehaviour
{
    private Entity entity;
    private Entity_Combat entityCombat;


    private void Awake()
    {
        entity = GetComponentInParent<Entity>();   // 自动往上找父物体上的 Entity,不用手动拖
        entityCombat = GetComponentInParent<Entity_Combat>();   // 自动往上找父物体上的 Entity_Combat,不用手动拖

    }


    public void Anim_StartOver()
    {
        entity.AnimationStartOver();
    }

    public void Anim_EndOver()
    {
        entity.AnimationEndOver();
    }

    public void AttackTrigger()
    {
        // 没有 Entity_Combat 时不能直接 PerformAttack()，否则就是裸的 NullReferenceException，
        // 完全看不出是谁缺了组件
        if (entityCombat == null)
        {
            Debug.LogError($"{name} 的父级链上没有 Entity_Combat 组件，攻击动画事件打不出伤害", this);
            return;
        }

        entityCombat.PerformAttack();
    }

    /// 敌人投掷动画的"松手"关键帧调用。
    /// 动画播一次 → 这里被调一次 → 敌人扔一发。
    public void ThrowTrigger()
    {
        Enemy enemy = entity as Enemy;
        if (enemy == null)
        {
            Debug.LogError($"{name} 上的 ThrowTrigger 动画事件只能用在敌人身上", this);
            return;
        }

        enemy.ThrowProjectile();
    }


}
