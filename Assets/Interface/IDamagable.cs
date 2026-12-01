using UnityEngine;

public interface IDamagable
{
    public bool TakeDamage(float physicalDamage,float elementalDamage,ElementType elementType, Transform damageDealer);

}
