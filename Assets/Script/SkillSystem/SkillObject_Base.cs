using UnityEngine;

public class SkillObject_Base : MonoBehaviour
{
    [SerializeField] private GameObject onHitVfx;
    [Space]
    [SerializeField] protected LayerMask whatIsEnemy;
    [SerializeField] protected Transform targetCheck;
    [SerializeField] protected float checkRadius = 1;
    protected StatMultiplierData statMultiplier;
    protected int step;
    protected Rigidbody2D rb;
    protected Animator anim;
    protected Entity_Stats playerStats;
    protected ElementType elementype;




    protected virtual void Awake()
    {
        anim = GetComponentInChildren<Animator>();
        rb = GetComponent<Rigidbody2D>();
    }

    protected void DamageEnemiesInRadius(Transform t, float ridus)
    {
        foreach (var target in GetEnemiesAround(t, ridus))
        {
            IDamagable damagable = target.GetComponent<IDamagable>();

            AttackData attackData = new AttackData(playerStats, statMultiplier, step);
            float physDamage = attackData.physicalDamage;
            float elemDamage = attackData.elementalDamage;

            damagable.TakeDamage(physDamage, elemDamage, elementype, transform);
        }



    }


    protected Collider2D[] GetEnemiesAround(Transform t, float radius)
    {
        return Physics2D.OverlapCircleAll(t.position, radius, whatIsEnemy);//返回一个Collider2D数组,包含所有在指定位置和半径内的敌人
    }

    protected virtual void OnDrawGizmosSelected()
    {
        if (targetCheck == null)
            targetCheck = transform;

        Gizmos.DrawWireSphere(targetCheck.position, checkRadius);
    }
}
