using System;
using UnityEngine;

[Serializable]
public class Stats_DefenseGroup //防御属性组
{
    public Stat armor;//护甲值
    public Stat maxHp;


    [Header("元素抗性，取值 0~100")]
    public Stat fireRes;//火元素抗性
    public Stat iceRes;//冰元素抗性
    public Stat lightningRes;//雷元素抗性

}
