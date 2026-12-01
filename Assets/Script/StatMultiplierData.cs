using System;
using UnityEngine;
[Serializable]
public class StatMultiplierData 
{
    [Header("基础攻击")]
    public float basicAttackStep_1 = .7f;
    public float basicAttackStep_2 = .9f;
    public float basicAttackStep_3 = 1.1f;
    public float basicAttackStep_4 = 1.3f;

    [Header("总伤")]
    public float phyiscal = 1;
    public float elemental = 1;

    public float GetBasicAttackMultiplier(int step)
    {
        switch (step)
        {
            case 1: return basicAttackStep_1;
            case 2: return basicAttackStep_2;
            case 3: return basicAttackStep_3;
            case 4: return basicAttackStep_4;
            default: return 1f;   // 敌人/未知段数 → 不打折
        }
    }
}
