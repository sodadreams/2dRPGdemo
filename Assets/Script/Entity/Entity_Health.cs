using System;
using UnityEngine;

public class Entity_Health : MonoBehaviour, IDamagable
{



    /// 当前血量。外面只能读，只有自己和子类能写 —— 这样每次变化都必然走下面那几个方法，
    /// 也就必然发 OnHealthChanged、必然 clamp、必然触发死亡。
    ///
    /// 注意：自动属性不参与 Unity 序列化，所以它不会出现在 Inspector 里，运行时看不到实时数字。
    /// 想在运行时看值，就在查的地方临时 Debug.Log，或者给 TakeDamage 打断点。

    public float currentHealth;
    public float maxHealth => entityStats.GetMaxHp(); //最大血量，外面只能读，不能写
    public bool isDead { get; protected set; }

    // 三个事件：表现层（血条/闪白/音效/死亡）都订阅这里
    public event Action<Transform> OnDamaged;            // 参数：攻击者的 Transform
    public event Action<float, float> OnHealthChanged;   // 参数：当前血量, 最大血量
    public event Action OnDeath;//死亡事件

    protected Entity entity;
    protected Entity_Stats entityStats;
    protected Rigidbody2D rb;
    protected SpriteRenderer sr;
    protected float lastDamageTime;

    protected virtual void Awake()
    {
        entity = GetComponent<Entity>();
        entityStats = GetComponent<Entity_Stats>();   // 同一个物体上，没有就是 null
        rb = GetComponent<Rigidbody2D>();
        sr = GetComponentInChildren<SpriteRenderer>();

        // 下面这一句背后是一条三环链条：
        //   maxHealth → entityStats.GetMaxHp() → defense.maxHp.GetValue()
        // 任何一环是 null 都会炸成"不知道出在哪个物体上"的 NullReferenceException，
        // 所以这里提前检查，把问题变成一句人话。检查不过就 return，免得后面继续用 0 血量跑。
        if (entityStats == null)
        {
            Debug.LogError($"{name} 上没有 Entity_Stats 组件，读不到最大血量。给这个物体加一个 Entity_Stats，并在 Inspector 里填 defense.maxHp", this);
            return;
        }

        if (entityStats.defense == null || entityStats.defense.maxHp == null)
        {
            Debug.LogError($"{name} 的 Entity_Stats 里 defense 或 maxHp 是空的（Inspector 里把 defense 这一组和 maxHp 填上）", this);
            return;
        }

        currentHealth = maxHealth;   // 注意：这里只给初值，不发事件
    }

    public virtual bool TakeDamage(float damage, float elementalDamage, ElementType element, Transform damageDealer)
    {
        if (isDead) return false;

        if (AttackEvaded())          // 子类重写：闪避 / 无敌帧
            return false;

        // ---- 从双方属性表读数值 ----
        Entity_Stats attackerStats = damageDealer != null ? damageDealer.GetComponentInParent<Entity_Stats>() : null;// 读取攻击者的属性表（可能是 null）

        float armorReductionPercent = attackerStats != null ? attackerStats.GetArmorReduction() : 0f;// 读取攻击者的护甲穿透（可能是 null）
        float mitigation = entityStats != null ? entityStats.GetArmorMitigation(armorReductionPercent) : 0f;// 读取受击者的护甲减伤（可能是 null）
        float resistance = entityStats != null ? entityStats.GetElementalResistance(element) : 0f;// 读取受击者的元素抗性（可能是 null）

        float physicalTaken = damage * (1f - mitigation);// 物理伤害 = 原始伤害 * (1 - 护甲减伤)
        float elementalTaken = elementalDamage * (1f - resistance);// 元素伤害 = 原始元素伤害 * (1 - 元素抗性)

        DamageEffect(damageDealer, physicalTaken);       // 传入物理伤害，子类重写：受击表现
        ReduceHealth(physicalTaken + elementalTaken);// 扣血

        OnDamaged?.Invoke(damageDealer);// 通知所有订阅者：我受伤了
        return true;
    }

    /// 子类重写：这一刀是否没生效（闪避 / 无敌帧）
    protected virtual bool AttackEvaded() => false; //等价于 { return false; }

    /// 子类重写：击退、闪白、音效等受击表现
    protected virtual void DamageEffect(Transform damageDealer, float damage)
    {
    }


    protected virtual void ReduceHealth(float amount)
    {
        if (amount <= 0f) return;

        currentHealth = Mathf.Max(0f, currentHealth - amount);// 不能低于 0
        lastDamageTime = Time.time;
        OnHealthChanged?.Invoke(currentHealth, maxHealth);

        if (currentHealth <= 0f) Die();
    }

    protected virtual void Die()
    {
        if (isDead) return;
        isDead = true;
        OnDeath?.Invoke(); // 通知所有订阅者：我死了
    }

    /// 回血（以后做药水/回复用）
    public virtual void Heal(float amount)
    {
        if (isDead || amount <= 0f) return;
        currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }
}