using System;
using UnityEngine;

[CreateAssetMenu(menuName = " 游戏设置/技能默认数值", fileName = "_____技能基础数值")]
public class Skill_DataSO : ScriptableObject
{
    [Header("技能标识（二选一，另一个保持 None）")]
    [Tooltip("基础技能（比如 dash）填这里")]
    public SkillType skillType = SkillType.None;

    [Tooltip("升级（比如 healing / block）填这里")]
    public SkillUpgradeType upgradeType = SkillUpgradeType.None;

    [Header("技能描述")]
    public string skillName;

    [TextArea]
    public string description;
    public Sprite icon;

    [Header("技能数值")]
    [Tooltip("冷却秒数。dash / block 用这个；healing 以后也能用。\n" +
             "改这里就改了整个游戏的冷却，不用去碰 Player 或状态代码。")]
    public float cooldown = 0.1f;

    [Header("技能解锁条件")]
    public int costPoint = 0;
}
