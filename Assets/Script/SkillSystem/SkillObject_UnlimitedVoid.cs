using UnityEngine;

/// <summary>
/// 领域的"皮"：就是一个圆圈贴图。
///
/// 它不算判定、不造成伤害 —— 半径的唯一真相在 Skill_DomainExpansion.CurrentDiameter 里，
/// 这里只做两件事：把圆圈缩放到那个直径、跟着玩家走。
///
/// 为什么不在这里自己算展开/收缩：一旦视觉自己算、判定另外算，两边就会越变越不一致
/// （典型的症状是"肉眼还在圈里，可是打不到"，而且极难查）。所以让它当纯显示。
/// </summary>
public class SkillObject_UnlimitedVoid : SkillObject_Base
{
    private Skill_DomainExpansion domainManager;
    private SpriteRenderer sr;

    /// 预制体缩放为 1 时，这张贴图在世界里的直径（用来把"直径"换算成 localScale）
    private float sizeAtScaleOne = 1f;

    /// 你在 Inspector 里给的颜色透明度，淡出时要乘在它上面，别把它覆盖掉
    private float baseAlpha = 1f;

    protected override void Awake()
    {
        base.Awake();

        sr = GetComponentInChildren<SpriteRenderer>();

        if (sr != null && sr.sprite != null)
            sizeAtScaleOne = Mathf.Max(0.01f, sr.sprite.bounds.size.x * Mathf.Abs(transform.localScale.x));

        if (sr != null)
            baseAlpha = sr.color.a;
    }

    public void SetupDomain(Skill_DomainExpansion manager)
    {
        domainManager = manager;
        Sync();
    }

    // LateUpdate：等玩家这一帧先走完，圆圈才不会抖
    private void LateUpdate() => Sync();

    private void Sync()
    {
        if (domainManager == null) return;

        transform.position = domainManager.CenterPosition;

        float scale = domainManager.CurrentDiameter / sizeAtScaleOne;
        transform.localScale = Vector3.one * Mathf.Max(0f, scale);

        // 两头淡入淡出：刚展开时半径小 → 淡、缩到快没时 → 淡，
        // 比"缩成一个点然后啪地消失"干净得多
        if (sr != null)
        {
            Color c = sr.color;
            c.a = baseAlpha * Mathf.Clamp01(transform.localScale.x);
            sr.color = c;
        }
    }
}
