using UnityEngine;

public class Player_Combat : Entity_Combat
{
    private Player player;

    [Header("下坠攻击")]
    [Tooltip("下坠攻击用第几个检测框（从 1 开始数，对应 Entity_Combat 上 Target Check 数组的顺序）。\n" +
             "普通连击是 1~4 段各用一个框，所以这里一般填 5，再去 Target Check 数组里加第 5 个锚点")]
    [SerializeField] private int jumpAttackCheckNumber = 5;

    public override void Awake()
    {
        base.Awake();   
        player = GetComponentInParent<Player>();
    }

    protected override int GetCurrentAttackStep()
    {
        return player.basicAttackState.CurrentComboStep;//覆写父类的 GetCurrentAttackStep()，返回玩家当前打到第几段,1~4而不是从0开始,父类是返回0
    }

    /// 用哪个检测框：
    ///   下坠攻击（jumpAttack 状态）不是连击的一环，它有自己单独的一个框；
    ///   其它情况还是老规矩 —— 第几段就用第几个框。
    protected override int GetCheckIndex()
    {
        if (player != null && player.stateMachine.currentState == player.jumpAttackState)
            return Mathf.Max(0, jumpAttackCheckNumber - 1);

        return base.GetCheckIndex();
    }

    /// <summary>
    /// 领域展开期间：把"刀身那个方框"换成"领域这个圆"。
    ///
    /// 注意这里只换"打到了谁"，伤害和段倍率一个字都没动 ——
    /// 还是 Entity_Combat.PerformAttack 里那套 AttackData(stats, statMultiplier, currentStep)，
    /// 也就是"领域只改范围、不改倍率"。
    ///
    /// 返回 null = 现在没有领域，老老实实用方框。
    /// </summary>
    protected override Collider2D[] GetDetectedColliders(int i)
    {
        Collider2D[] domainTargets = Skill_DomainExpansion.TryGetDomainTargets();
        if (domainTargets != null) return domainTargets;

        return base.GetDetectedColliders(i);
    }
}
