using UnityEngine;

public class UI : MonoBehaviour
{
    public UI_SkillToolTip skillToolTip;
    public UI_TreeNode treeNode;
    public UI_SkillTree skillTree;

    private void Awake()
    {
        // includeInactive 一定要给 true：
        // 提示框在 Awake 里会把自己 SetActive(false)，否则这里可能找不到它（Awake 顺序不定）
        skillToolTip = GetComponentInChildren<UI_SkillToolTip>(true);
        treeNode = GetComponentInChildren<UI_TreeNode>(true);

        // 技能树面板开局是禁用状态，所以这里同样必须有 true
        skillTree = GetComponentInChildren<UI_SkillTree>(true);
    }
}
