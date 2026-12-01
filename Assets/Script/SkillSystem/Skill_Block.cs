using UnityEngine;

/// <summary>
/// 已废弃 —— 别再往 Player 上挂这个组件了。
///
/// block 的冷却现在是技能总管直接读 SO 算的：
///   · 判断：PlayerState.Update() 里 Player_SkillManager.CanUseBlock
///   · 起算：Player_BlockState.Exit() 里（完美格挡 → ResetBlockCooldown()；否则 StartBlockCooldown()）
///   · 数值：BlockCooldown → Player_SkillManager.blockData.cooldown（block 的 Skill_DataSO）
///
/// 这个文件留着只是为了不让已经挂在场景里的旧组件变成 "Missing Script"。
/// 想清理干净：Unity 的 Project 窗口里右键删掉本文件，并把 Player 上的这个组件 Remove Component。
/// </summary>
public class Skill_Block : MonoBehaviour
{
}
