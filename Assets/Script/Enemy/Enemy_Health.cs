using System.Collections;
using UnityEngine;

/// 敌人血量。只加两样东西：转阶段无敌开关 + 受击闪白。
///
/// Entity_Health 已经把伤害结算、事件、死亡全都写好了，所以这里几乎不用动脑子，
/// 只覆写两个早就留好的 virtual 钩子。
public class Enemy_Health : Entity_Health
{
    [Tooltip("转阶段演出期间由 Enemy_PhaseTwoState 打开，期间不吃任何伤害")]
    [HideInInspector] public bool invulnerable;

    /// 基类 TakeDamage 第一步就会问它：这一下是不是无效了
    protected override bool AttackEvaded()
    {
        return invulnerable;
    }

    /// 基类在扣血之前调它。参数是"已经算过护甲/抗性"的物理伤害
    protected override void DamageEffect(Transform damageDealer, float damage)
    {
        StopAllCoroutines();            // 连续挨打时别叠一堆闪白协程
        StartCoroutine(FlashCoroutine());

        // TODO: 击退（damageDealer 有了，可以算方向）、受击特效、音效
    }

    private IEnumerator FlashCoroutine()
    {
        if (sr == null) yield break;

        Color original = sr.color;
        sr.color = Color.white;          // 闪白

        yield return new WaitForSeconds(.08f);

        sr.color = original;
    }
}
