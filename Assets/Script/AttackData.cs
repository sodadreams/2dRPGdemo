using System;
using UnityEngine;
[Serializable]
public class AttackData
{
    public float physicalDamage;
    public float elementalDamage;
    public ElementType elementType;

    public  AttackData(Entity_Stats entityStats, StatMultiplierData statMultiplier,int step)
    {
        float basicAttackMutiplier = statMultiplier.GetBasicAttackMultiplier(step);
        physicalDamage = entityStats.GetPhysicalDamage(statMultiplier.phyiscal,basicAttackMutiplier);
        elementalDamage = entityStats.GetElementalDamage( out elementType, statMultiplier.elemental);
    }
}
