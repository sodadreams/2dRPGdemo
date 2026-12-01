using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 技能提示框 —— 挂在技能树节点的提示框面板上。
///
/// 它只负责"技能要显示什么"：
///   名字、描述、消耗、图标，以及"消耗为 0 就不显示消耗那一行"这种只属于技能的规则。
///
/// 摆在哪、怎么翻转、怎么夹屏幕全在父类 UI_ToolTip 里，这里一行都不用写。
/// 以后要加背包物品提示框，照这个文件的形状再写一个 UI_ItemToolTip 就行。
/// </summary>
public class UI_SkillToolTip : UI_ToolTip
{
    [Header("技能提示框的内容组件（把子物体上的组件拖进来）")]
    [SerializeField] private TextMeshProUGUI nameText;
    [SerializeField] private TextMeshProUGUI descriptionText;
    [SerializeField] private TextMeshProUGUI costText;
    [SerializeField] private Image iconImage;

    /// <summary>最近一次显示的数据。以后要加"点数不足显示红色"之类的逻辑，从这里读</summary>
    public Skill_DataSO CurrentData { get; private set; }

    /// <summary>显示某个技能。anchor 传技能节点自己的 RectTransform</summary>
    public void Show(Skill_DataSO data, RectTransform anchor)
    {
        if (data == null) return;

        CurrentData = data;

        // ShowAt 是父类的流程：激活 → FillContent() → 重新量尺寸 → 摆位置
        ShowAt(anchor);
    }

    /// <summary>子类实现：把 Skill_DataSO 抄到 UI 组件上</summary>
    protected override void FillContent()
    {
        if (CurrentData == null) return;

        if (nameText != null)
            nameText.text = CurrentData.skillName;

        if (descriptionText != null)
            descriptionText.text = CurrentData.description;

        // 消耗是 0 就不显示这一行，免得出现"消耗 0"
        if (costText != null)
            costText.text = CurrentData.costPoint > 0 ? "解锁消耗技能点：" + CurrentData.costPoint : string.Empty;

        if (iconImage != null)
        {
            iconImage.sprite = CurrentData.icon;
            iconImage.enabled = CurrentData.icon != null;   // 没图就整块隐藏，不留一个白方块
        }
    }
}
