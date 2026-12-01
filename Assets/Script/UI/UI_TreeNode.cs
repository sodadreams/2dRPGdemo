using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 技能树上的一个节点。
///
/// 职责只有两件：
///   1. 把挂在上面的 Skill_DataSO 抄一份到自己身上（Refresh）—— 数据是数据，节点只负责显示
///   2. 处理鼠标事件：进入 → 弹提示框，离开 → 收提示框，点击 → 解锁
///
/// 它不知道提示框长什么样、放在哪 —— 那些都是 UI_ToolTip 自己的事。
/// </summary>
public class UI_TreeNode : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler
{
    [Header("数据来源")]
    public Skill_DataSO skillData;

    [Header("解锁细节")]
    [Tooltip("前置节点：这里的每一个都要先解锁，本节点才能点")]
    public UI_TreeNode[] neededNodes;
    [Tooltip("互斥节点：这里任意一个解锁了，本节点就再也解不了（配一边就行，代码会自动双向判定）")]
    public UI_TreeNode[] conflictNodes;
    public bool isUnlocked;
    [Tooltip("被前置/互斥卡住了（运行时算出来的，不要手勾）")]
    public bool isLocked;

    [Header("显示组件（拖子物体上的组件进来）")]
    [SerializeField] private string skillName;
    [SerializeField] private int skillCost;
    [SerializeField] private Image skillIcon;

    [Header("解锁前后的图标颜色")]
    [SerializeField] private Color lockedTint = new Color(0.35f, 0.35f, 0.35f, 1f);
    [SerializeField] private Color unlockedTint = Color.white;
    [SerializeField] private Color blockedTint = new Color(0.55f, 0.2f, 0.2f, 1f);

    [Header("提示框")]
    [Tooltip("留空则自动从父物体上的 UI 管理器里找")]
    [SerializeField] private UI_SkillToolTip skillToolTip;

    [Header("提示框参照物")]
    [Tooltip("提示框按这个矩形来摆位置。留空就用节点自己 —— 一般不用填")]
    public RectTransform tooltipAnchor;

    private UI ui;

    /// <summary>找提示框：优先用自己拖的，其次 UI 管理器上的</summary>
    private UI_SkillToolTip ToolTip
    {
        get
        {
            if (skillToolTip != null)
                return skillToolTip;

            if (ui != null)
                return ui.skillToolTip;

            return null;
        }
    }

    private void Awake()
    {
        ui = GetComponentInParent<UI>();
    }

    private void OnEnable()
    {
        Refresh();
    }

    //================= 鼠标事件 =================

    public void OnPointerEnter(PointerEventData eventData)
    {
        UI_SkillToolTip tip = ToolTip;
        if (tip == null) return;

        // 注意：这里传的是**节点自己的 RectTransform**，不是鼠标坐标。
        // 提示框以节点为参照物，所以同一个节点不管鼠标从哪个像素进去，框都停在同一处。
        RectTransform anchorRect = tooltipAnchor != null ? tooltipAnchor : (RectTransform)transform;
        tip.Show(skillData, anchorRect);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        UI_SkillToolTip tip = ToolTip;
        if (tip != null)
        {
            tip.Hide();
            return;
        }

        // 兜底：万一这个节点没配提示框，也把当前显示着的任何一个关掉，别让它留在屏幕上
        if (UI_ToolTip.Current != null)
            UI_ToolTip.Current.Hide();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        UnLock();
    }

    //================= 解锁条件（前置 / 互斥） =================

    /// <summary>
    /// 某个节点现在解锁了没。
    /// 优先问管理器（它是唯一真相），问不到才看节点自己记的 isUnlocked
    /// —— 编辑器里没有管理器，就靠 Inspector 上手动勾的值来预览颜色。
    /// </summary>
    private static bool IsNodeUnlocked(UI_TreeNode node)
    {
        if (node == null) return false;

        if (Player_SkillManager.skillManager != null && node.skillData != null)
            return Player_SkillManager.skillManager.IsUnlocked(node.skillData);

        return node.isUnlocked;
    }

    private static bool Contains(UI_TreeNode[] array, UI_TreeNode node)
    {
        if (array == null) return false;
        foreach (UI_TreeNode item in array)
            if (item == node) return true;
        return false;
    }

    /// <summary>拿整棵树上的所有节点（用来做双向互斥判定）。编辑器里可能拿到 null。</summary>
    private UI_TreeNode[] AllNodes()
    {
        if (ui == null) ui = GetComponentInParent<UI>();
        if (ui == null || ui.skillTree == null) return null;

        return ui.skillTree.GetComponentsInChildren<UI_TreeNode>(true);
    }

    /// <summary>
    /// 是不是被互斥节点堵死了。
    /// 双向判定：我在 conflictNodes 里写了对方，或者对方在它的 conflictNodes 里写了我，都算互斥
    /// —— 这样 Inspector 里只配一条线也不会出现"单向互斥"的怪事。
    /// </summary>
    public bool IsConflicted()
    {
        UI_TreeNode[] all = AllNodes();

        // 拿不到整棵树（比如编辑器里还没接 UI）：只能按自己这边配的算
        if (all == null)
        {
            if (conflictNodes == null) return false;
            foreach (UI_TreeNode other in conflictNodes)
                if (other != this && IsNodeUnlocked(other)) return true;
            return false;
        }

        foreach (UI_TreeNode other in all)
        {
            if (other == null || other == this) continue;
            if (!IsNodeUnlocked(other)) continue;                      // 对方还没解锁，不构成互斥

            if (Contains(conflictNodes, other) || Contains(other.conflictNodes, this))
                return true;
        }

        return false;
    }

    /// <summary>前置节点是不是还没凑齐（neededNodes 里只要有一个没解锁就算没凑齐）。</summary>
    public bool IsMissingNeeded()
    {
        if (neededNodes == null) return false;

        foreach (UI_TreeNode node in neededNodes)
        {
            if (node == null || node == this) continue;    // 数组里留空的槽不算条件
            if (!IsNodeUnlocked(node)) return true;
        }

        return false;
    }

    /// <summary>整棵树的规则允许解锁吗（还没算够不够技能点）。</summary>
    public bool CanUnlockByTree()
    {
        return !IsConflicted() && !IsMissingNeeded();
    }

    //================= 解锁 =================

    /// <summary>
    /// 点击节点时调用。节点自己不做判断，全部交给 Player_SkillManager，
    /// 这里只负责把结果反映到自己的显示上。
    ///
    /// 返回 true 表示这次真的解锁成功了（将来可以拿它来播音效 / 飘字）。
    /// </summary>
    public bool UnLock()
    {
        if (skillData == null) return false;
        if (Player_SkillManager.skillManager == null) return false;

        if (isUnlocked)
        {
            Debug.Log("[技能树] " + skillData.skillName + " 已经解锁过了");
            return false;
        }

        // 先过"树"的规则（前置 + 互斥），再过"账本"的规则（点数）
        if (IsConflicted())
        {
            Debug.Log("[技能树] " + skillData.skillName + " 和已经解锁的技能互斥，解不了");
            return false;
        }

        if (IsMissingNeeded())
        {
            Debug.Log("[技能树] " + skillData.skillName + " 的前置技能还没解锁，解不了");
            return false;
        }

        // 能不能解锁、扣多少点，全在管理器里判断
        if (!Player_SkillManager.skillManager.TryUnlock(skillData)) return false;

        if (ui != null && ui.skillTree != null)
        {
            // 整棵树刷一遍：我自己从"能点"变"已解锁"，
            // 被我互斥的那个节点要反过来从"能点"变"锁死"
            ui.skillTree.RefreshAllNodes();
            // 面板上的"技能点：N"也要跟着变（面板正开着，OnEnable 不会重跑）
            ui.skillTree.RefreshPointText();
        }
        else
        {
            Refresh();
        }

        return true;
    }

    //================= 数据 → 显示 =================

    /// <summary>
    /// 每次显示时现读 Skill_DataSO。
    /// 不要在 OnValidate 里"抄完就存起来"，因为改了 SO 里的数值不会触发这里的 OnValidate。
    /// </summary>
    public void Refresh()
    {
        if (skillData == null) return;

        // 解锁状态以 Player_SkillManager 为准。
        // 编辑器里（instance 为 null）就保留 Inspector 上手动勾的值，方便布关卡。
        if (Player_SkillManager.skillManager != null)
            isUnlocked = Player_SkillManager.skillManager.IsUnlocked(skillData);

        // "被卡住"和"解锁没解锁"是两件事：
        // 已解锁的节点不算被卡住（不然颜色会被后加的互斥规则弄乱）
        isLocked = !isUnlocked && !CanUnlockByTree();

        skillName = skillData.skillName;
        skillCost = skillData.costPoint;

        if (skillIcon != null)
        {
            skillIcon.sprite = skillData.icon;

            // 三种颜色，一眼看出这格子是什么状态：
            //   白 = 已解锁   灰 = 还没解锁但能点   暗红 = 被前置/互斥锁死了
            if (isUnlocked)
                skillIcon.color = unlockedTint;
            else if (isLocked)
                skillIcon.color = blockedTint;
            else
                skillIcon.color = lockedTint;
        }

        // 物体名也跟着数据走：在层级里一眼就能看出这个节点是哪个技能。
        // 改名之前先比一下，避免每次 OnValidate 都产生一次"无意义的改名"（会让场景标脏刷屏）
        string targetName = "UI_TreeNode - " + skillData.skillName;
        if (gameObject.name != targetName)
            gameObject.name = targetName;
    }

    // 编辑器里改了 Data 立刻能看到效果
    private void OnValidate()
    {
        Refresh();
    }
}
