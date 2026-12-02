using UnityEngine;

/// <summary>
/// 技能组件的基类：只管两件事 —— "现在能不能用" 和 "用完开始冷却"。
///
/// 冷却时间不写在 Player 上了，而是从 Skill_DataSO.cooldown 读。
/// 好处：调平衡只改 SO 里的一个数字，不用改代码、也不用去场景里改 Player 的参数。
///
/// 注意：dash 和 block 现在**不走这个组件**（它们就连在 Player 状态机里，
/// 冷却直接由技能总管按 SO 算：Player_SkillManager.CanUseDash / StartDashCooldown()。
/// 这个基类是留给"有实际行为、需要单独挂一个组件"的技能用的，比如 Skill_Healing。
/// </summary>
public class Skill_Base : MonoBehaviour
{
    [Header("技能数据（拖对应的技能 SO 进来）")]
    public Skill_DataSO data;

    [Header("所属玩家（留空会自动往上面找）")]
    public Player player;

    // 上次用掉的时间点。设成很远以前 = 一开局就能用
    private float lastTimeUsed = -9999f;

    /// <summary>冷却秒数：直接读 SO。SO 没接就当作 0（没有冷却）</summary>
    public float Cooldown => data != null ? data.cooldown : 0f;

    /// <summary>现在是不是还在冷却里</summary>
    public bool OnCooldown => Time.time < lastTimeUsed + Cooldown;
    public Player_Health playerHealth => GetComponentInParent<Player_Health>();
    protected virtual void Awake()
    {
        if (player == null) player = GetComponentInParent<Player>();

        if (data == null)
            Debug.LogWarning($"[技能] {name} 没接 Skill Data（把对应的技能 SO 拖进来），冷却会按 0 算", this);
    }

    /// <summary>能不能用：解锁了、并且不在冷却里。两个条件都过了才返回 true。</summary>
    public virtual bool CanUseSkill()
    {
        if (!IsUnlocked()) return false;
        if (OnCooldown) return false;
        return true;
    }

    /// <summary>
    /// 解锁了吗。没挂管理器、或者没配 SO 的时候一律当作"能用"，
    /// 免得做测试场景的时候连 dash 都按不出来。
    /// </summary>
    protected bool IsUnlocked()
    {
        if (Player_SkillManager.skillManager == null) return true;
        if (data == null) return true;

        return Player_SkillManager.skillManager.IsUnlocked(data);
    }

    /// <summary>子类将来实现"真正放技能"。现在没人调用，先占个位。</summary>
    public virtual void TryUseSkill()
    {
    }

    /// <summary>从现在开始算冷却 —— 在"技能真的用完了"的那一刻调（比如 Exit 里）</summary>
    public void SetSkillOnCooldown() => lastTimeUsed = Time.time;

    /// <summary>把冷却清掉，立刻就能再用。完美格挡的"奖励"就是调它。</summary>
    public void ResetCooldown() => lastTimeUsed = -9999f;
}
