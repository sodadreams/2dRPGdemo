using UnityEngine;

/// <summary>
/// 技能的"唯一总管"：管数据、管解锁、管冷却，全放在这一个物体上。
/// 新手版：全是 bool / 几个 float + if，没有字典、没有事件、没有接口。
///
/// 放在这里的三个理由：
///   1. Player 只管状态机（怎么跳、怎么冲），不该同时是"技能配置表"
///   2. UI 技能树只管画和点，不该存玩法数据（面板一关 Awake 都不跑，靠不住）
///   3. 以后加技能，只改这一个文件 + Inspector 拖一个 SO
///
/// 挂在场景里的一个空物体上（和 Player 分开，删 Player 也不会丢数据）。
/// </summary>
public class Player_SkillManager : MonoBehaviour
{
    // 全局唯一：别的地方用 Player_SkillManager.skillManager 就能找到它
    public static Player_SkillManager skillManager;
    public Skill_Healing healing { get; private set; }

    [Header("技能数据（三个 SO 都拖进来，冷却秒数就是它们的 Cooldown）")]
    public Skill_DataSO dashData;
    public Skill_DataSO blockData;
    public Skill_DataSO healingData;

    [Header("技能点")]
    public int skillPoint = 5;

    [Header("已解锁的技能（运行时会被解锁流程改写，别手动乱勾）")]
    public bool dashUnlocked = true;    // 基础技能
    public bool blockUnlocked;          // 升级：格挡
    public bool healingUnlocked;        // 升级：回血

    [Header("运行时冷却（自己变，不用手填）")]
    [Tooltip("下一次允许冲刺的时间点。由 Player_DashState.Exit() 写入")]
    public float dashReadyTime;
    [Tooltip("下一次允许举盾的时间点。由 Player_BlockState.Exit() 写入")]
    public float blockReadyTime;

    private void Awake()
    {
        skillManager = this;
        healing = GetComponentInChildren<Skill_Healing>();
    }

    // ===== 给外面的"偷懒"写法：不用每处都判空 =====
    // 场景里没挂管理器时直接返回 false，而不是抛 NullReferenceException
    public static bool DashUnlocked => skillManager != null && skillManager.dashUnlocked;
    public static bool BlockUnlocked => skillManager != null && skillManager.blockUnlocked;
    public static bool HealingUnlocked => skillManager != null && skillManager.healingUnlocked;

    /// <summary>
    /// 按下技能键时调它 —— 回血的"偷懒"入口，和上面那批静态属性同一个风格。
    /// 解锁了没、冷却好了没，全在 Skill_Healing.TryUseSkill() 里检查，这里不重复判。
    /// </summary>
    public static void TryUseHealing()
    {
        if (skillManager == null || skillManager.healing == null) return;
        skillManager.healing.TryUseSkill();
    }

    /// <summary>冲刺冷却秒数：读 dashData.cooldown。没配 SO 就当 0（无冷却）。</summary>
    public static float DashCooldown =>
        (skillManager != null && skillManager.dashData != null) ? skillManager.dashData.cooldown : 0f;

    /// <summary>格挡冷却秒数：读 blockData.cooldown。</summary>
    public static float BlockCooldown =>
        (skillManager != null && skillManager.blockData != null) ? skillManager.blockData.cooldown : 0f;

    /// <summary>冲刺现在能用吗：解锁了、并且不在冷却里。</summary>
    public static bool CanUseDash =>
        DashUnlocked && skillManager != null && Time.time >= skillManager.dashReadyTime;

    /// <summary>格挡现在能用吗：解锁了、并且不在冷却里。</summary>
    public static bool CanUseBlock =>
        BlockUnlocked && skillManager != null && Time.time >= skillManager.blockReadyTime;

    /// <summary>从现在开始算冲刺冷却 —— 在 Player_DashState.Exit() 里调。</summary>
    public static void StartDashCooldown()
    {
        if (skillManager != null) skillManager.dashReadyTime = Time.time + DashCooldown;
    }

    /// <summary>把冲刺冷却清零，立刻能再用。</summary>
    public static void ResetDashCooldown()
    {
        if (skillManager != null) skillManager.dashReadyTime = 0f;
    }

    /// <summary>从现在开始算格挡冷却 —— 在 Player_BlockState.Exit() 里调。</summary>
    public static void StartBlockCooldown()
    {
        if (skillManager != null) skillManager.blockReadyTime = Time.time + BlockCooldown;
    }

    /// <summary>把格挡冷却清零 —— 完美格挡的奖励就是调它。</summary>
    public static void ResetBlockCooldown()
    {
        if (skillManager != null) skillManager.blockReadyTime = 0f;
    }

    /// <summary>
    /// 基础技能（SkillType）解锁了吗。
    /// 现在只有 dash 一个；以后加新的基础技能，在这里加一行就行。
    /// </summary>
    public bool IsSkillUnlocked(SkillType type)
    {
        if (type == SkillType.Dash) return dashUnlocked;
        return false;
    }

    /// <summary>
    /// 这个节点解锁了吗？UI 节点刷新时调它。
    ///
    /// 判定顺序很关键：**先看 upgradeType，再看 skillType**。
    /// 因为 block / healing 两个节点的 skillType 也是 Dash（表示"我属于 dash 这条线"），
    /// 如果先看 skillType，它们会被误判成"基础 dash 已解锁" —— 于是点它们时永远返回
    /// "已经解锁过了"，技能树就点不动了。
    /// </summary>
    public bool IsUnlocked(Skill_DataSO data)
    {
        if (data == null) return false;

        switch (data.upgradeType)
        {
            case SkillUpgradeType.Block: return blockUnlocked;
            case SkillUpgradeType.Healing: return healingUnlocked;
        }

        // upgradeType 是 None → 这是一个"基础技能"节点（dash 自己）
        return IsSkillUnlocked(data.skillType);
    }

    /// <summary>
    /// 尝试解锁。成功（扣了点、记了状态）返回 true，失败返回 false。
    /// 每条失败原因都会在 Console 打一行，方便查"为什么点了没反应"。
    /// </summary>
    public bool TryUnlock(Skill_DataSO data)
    {
        if (data == null) return false;

        // 0) 数据没配好：两个标识都是 None，谁也不知道这是哪个技能。
        //    这种时候必须直接返回，否则会白白扣掉技能点、还什么都记不住。
        if (data.skillType == SkillType.None && data.upgradeType == SkillUpgradeType.None)
        {
            Debug.LogWarning($"[技能] {data.name}：Skill Type 和 Upgrade Type 都是 None，" +
                             "去 Inspector 里选一个才能解锁", data);
            return false;
        }

        if (IsUnlocked(data))
        {
            Debug.Log($"[技能] {data.skillName} 已经解锁过了");
            return false;                               // 1) 已经解锁过了
        }

        if (skillPoint < data.costPoint)
        {
            Debug.Log($"[技能] 点数不够：需要 {data.costPoint}，只剩 {skillPoint}");
            return false;                               // 2) 点数不够
        }

        // 3) 升级节点：它属于哪条线（skillType），那条线的基础技能就得先解锁
        if (data.upgradeType != SkillUpgradeType.None && !IsSkillUnlocked(data.skillType))
        {
            Debug.Log($"[技能] {data.skillName} 属于 {data.skillType} 这条线，要先解锁 {data.skillType}");
            return false;
        }

        // 3.5) Q 槽互斥：Block 和 Healing 共用 Q 这一个键 —— 同一个键在不同解锁阶段代表不同技能。
        //      共用键本身没问题（手柄上每个键都这么用），但前提是"两者不可能同时存在"，
        //      否则 Q 会同时触发两个 action：格挡永远赢，回血变成按了没反应的哑巴技能，
        //      而且不报任何错 —— 最难查的那种 bug。
        //      所以这条互斥必须由代码保证，不能只写在设计文档里。
        if (data.upgradeType == SkillUpgradeType.Block && healingUnlocked)
        {
            Debug.Log($"[技能] {data.skillName}：Q 键已被「回血」占用，这两个技能不能同时解锁");
            return false;
        }
        if (data.upgradeType == SkillUpgradeType.Healing && blockUnlocked)
        {
            Debug.Log($"[技能] {data.skillName}：Q 键已被「格挡」占用，这两个技能不能同时解锁");
            return false;
        }

        skillPoint -= data.costPoint;                   // 扣点

        // 4) 记状态：升级记在 upgradeType 上，基础技能记在 skillType 上
        switch (data.upgradeType)
        {
            case SkillUpgradeType.Block:
                blockUnlocked = true;
                break;
            case SkillUpgradeType.Healing:
                healingUnlocked = true;
                break;
            default:                                    // upgradeType == None → 基础技能
                if (data.skillType == SkillType.Dash) dashUnlocked = true;
                break;
        }

        Debug.Log($"[技能] 解锁 {data.skillName}，剩余点数 {skillPoint}");
        return true;
    }
}
