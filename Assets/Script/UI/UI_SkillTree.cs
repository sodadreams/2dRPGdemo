using TMPro;
using UnityEngine;

/// <summary>
/// 技能树面板的开关。挂在这个面板的根物体上（比如 Canvas/SkillTreePanel）。
///
/// 初始状态不用代码管：直接在 Hierarchy 里把面板根物体取消勾选就行。
/// 顺便负责把"剩余技能点"写到面板上的文字里。
/// </summary>
public class UI_SkillTree : MonoBehaviour
{
    [Header("剩余技能点显示（留空会自动找面板里的第一个 TMP 文本）")]
    public TextMeshProUGUI pointText;

    public bool IsOpen => gameObject.activeSelf;//是否打开

    public void Toggle() => gameObject.SetActive(!IsOpen);
    public void Open() => gameObject.SetActive(true);
    public void Close() => gameObject.SetActive(false);

    // 面板被打开时（SetActive(true) 会触发 OnEnable）刷新一次
    private void OnEnable()
    {
        RefreshPointText();
    }

    /// <summary>
    /// 刷新"技能点：N"。解锁成功之后由 UI_TreeNode 调一次 ——
    /// 那时候面板正开着，OnEnable 不会重跑。
    /// </summary>
    public void RefreshPointText()
    {
        if (pointText == null)
            pointText = GetComponentInChildren<TextMeshProUGUI>(true);   // true：文字可能是禁用状态

        if (pointText == null) return;

        if (Player_SkillManager.skillManager == null)
        {
            pointText.text = "技能点：-";    // 场景里没挂管理器
            return;
        }

        pointText.text = "技能点：" + Player_SkillManager.skillManager.skillPoint;
    }

    /// <summary>
    /// 把树上所有节点重新刷一遍。
    /// 解锁成功后由 UI_TreeNode 调 —— 因为我解锁之后，跟我互斥的那个节点要从
    /// "能点"变成"锁死"，它自己不会知道。
    /// </summary>
    public void RefreshAllNodes()
    {
        UI_TreeNode[] nodes = GetComponentsInChildren<UI_TreeNode>(true);
        foreach (UI_TreeNode node in nodes)
            node.Refresh();
    }
}
