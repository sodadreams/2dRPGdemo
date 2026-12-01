using System;
using UnityEngine;
[Serializable]
public class Stats_OffenseGroup //进攻属性组
{
    public Stat physicalDamage;
    public Stat fireDamage;//火元素伤害
    public Stat iceDamage;//冰元素伤害
    public Stat lightningDamage;//雷元素伤害
    [Header("护甲穿透百分比，取值 0 ~ 1")]
    public Stat armorReductionPercent;//护甲穿透(0 ~ 1之间)
}
