using UnityEngine;


public class Entity_Stats : MonoBehaviour
{

    public Stats_OffenseGroup offense;//进攻属性组
    public Stats_DefenseGroup defense;//防御属性组




    public float GetArmorMitigation(float armorReductionPercent)//获取护甲减伤率
    {
        float armor = defense.armor.GetValue();//护甲值
        float effectiveArmor = armor * (1 - armorReductionPercent);//有效护甲值 = 护甲值 * (1 - 护甲穿透百分比)
        float Mitigation = effectiveArmor / (effectiveArmor + 100);//最终减伤率 = 有效护甲值 / (有效护甲值 + 100)
        float finalMitigation = Mathf.Clamp(Mitigation, 0, 0.75f);//最终减伤率限制在0~0.75之间

        return finalMitigation;

    }

    public float GetArmorReduction()//获取护甲穿透
    {
        float armorReductionPercent = offense.armorReductionPercent.GetValue();//护甲穿透百分比
        float finalArmorReductionPercent = Mathf.Clamp(armorReductionPercent, 0, 1);//最终护甲穿透限制在0~1之间

        return finalArmorReductionPercent;
    }


    public float GetElementalResistance(ElementType element)//获取元素抗性
    {
        float resistance = 0;

        switch (element)
        {
            case ElementType.Fire:
                resistance = defense.fireRes.GetValue();
                break;
            case ElementType.Ice:
                resistance = defense.iceRes.GetValue();
                break;
            case ElementType.Lightning:
                resistance = defense.lightningRes.GetValue();
                break;
            default:
                return 0;

        }
        float resistancePercent = resistance / 100f;//元素抗性百分比 = 元素抗性值 / 100

        // 要 clamp 的是百分比，不是原始值：之前写成 resistance，fireRes 填 20 会直接变成 0.75
        float finalResistancePercent = Mathf.Clamp(resistancePercent, 0f, .75f);//最终元素抗性限制在0~0.75之间

        return finalResistancePercent;
    }

    public float GetMaxHp()//获取最大血量
    {
        return defense.maxHp.GetValue();
    }


    /// 物理伤害 = 基础攻击力 * 总伤倍率 * 段倍率
        public float GetPhysicalDamage(float totalMultiplier = 1f, float stepMultiplier = 1f)
    {
        float basicPhysicalDamage = offense.physicalDamage.GetValue();
        float finalPhysicalDamage = basicPhysicalDamage * totalMultiplier * stepMultiplier;

        return finalPhysicalDamage;

    }
    //元素伤害 = (最高类的元素伤害 + 其他类元素伤害的50%) * 总伤倍率  
    //同时输出最高类元素类型
    //(如果最高元素伤害不唯一,则元素伤害不吃其他类元素伤害加成,同时元素伤害类型变为None,也不吃敌人元素抗性)
    public float GetElementalDamage(out ElementType element, float totalMutiplier = 1f)
    {
        float fireDamage = offense.fireDamage.GetValue();
        float iceDamage = offense.iceDamage.GetValue();
        float lightningDamage = offense.lightningDamage.GetValue();

        float highestDamage = fireDamage;
        element = ElementType.Fire;
        if (iceDamage > highestDamage)
        {
            highestDamage = iceDamage;
            element = ElementType.Ice;
        }

        if (lightningDamage > highestDamage)
        {
            highestDamage = lightningDamage;
            element = ElementType.Lightning;
        }

        if (highestDamage <= 0)
        {
            element = ElementType.None;
            return 0;
        }

        // 最高伤害不唯一（并列第一）→ 没有能拍板的元素，按"无元素"处理 ----
  
        int CountTime = 0;
        if (fireDamage >= highestDamage) CountTime++;
        if (iceDamage >= highestDamage) CountTime++;
        if (lightningDamage >= highestDamage) CountTime++;

        if (CountTime > 1)
        {
            element = ElementType.None;
            return highestDamage;
        }

        float bonusFire = (element == ElementType.Fire) ? 0 : fireDamage * .5f;
        float bonusIce = (element == ElementType.Ice) ? 0 : iceDamage * .5f;
        float bonusLightning = (element == ElementType.Lightning) ? 0 : lightningDamage * .5f;//非最高元素伤害的50%作为额外加成

        float weakerElementalDamage = bonusFire + bonusIce + bonusLightning;
        float finalDamage = (highestDamage + weakerElementalDamage) * totalMutiplier;

        return finalDamage;
    }

    

}