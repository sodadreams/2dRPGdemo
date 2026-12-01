using UnityEngine;

/// 投掷物本体。
///
/// 它不认识敌人数值表：伤害由 Enemy_Launcher 在生成的那一刻算好塞进来。
/// 这样每个飞行物只拿着三个数，命中时也不用再碰 Entity_Stats。
public class Enemy_Projectile : MonoBehaviour
{
    [Header("飞行")]
    public float speed = 8f;
    [Tooltip("飞多久自动消失（秒）。防止一直飞到天荒地老")]
    public float lifetime = 3f;
    [Tooltip("0 = 直线飞；>0 = 抛物线（数值越大掉得越快）")]
    public float gravityScale = 0f;

    //=========================================================
    //  运行时数据（由 Setup 写入）
    //=========================================================
    private Rigidbody2D rb;
    private float physicalDamage;
    private float elementalDamage;
    private ElementType element;
    private Transform owner;
    private bool spent;             // 已经命中过，别重复结算

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
    }

    /// 由 Enemy_Launcher 调用。dir 是水平方向（+1 右 / -1 左）
    public void Setup(float physical, float elemental, ElementType el, float dir, Transform owner)
    {
        physicalDamage = physical;
        elementalDamage = elemental;
        element = el;
        this.owner = owner;

        if (rb == null)
        {
            Debug.LogError($"{name} 没有 Rigidbody2D，飞不起来", this);
            return;
        }

        rb.gravityScale = gravityScale;
        rb.linearVelocity = new Vector2(dir * speed, 0f);
    }

    private void Start()
    {
        // 临时诊断：确认速度真的写进去了。如果这里速度是 0，说明 Setup 没被调用或 rb 被物理约束住了
       
        Destroy(gameObject, lifetime);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (spent) return;

        // 别打到自己（包括自己身上的子碰撞体）
        if (owner != null && (other.transform == owner || other.transform.IsChildOf(owner)))
            return;

        // 玩家、敌人、可破坏物都实现了 IDamagable，这里统一问一句
        IDamagable damagable = other.GetComponentInParent<IDamagable>();

        // 穿透"只是检测用"的触发体：GroundCheck / WallCheck / 视野框 / 拾取范围之类。
        // 以前不看这个，"撞到任何碰撞体就自杀"会把飞过敌人头顶的子弹当场干掉
        if (damagable == null && other.isTrigger)
            return;

       

        if (damagable != null)
        {
            // 伤害公式不在这里算 —— Entity_Stats / AttackData 是唯一出口
            damagable.TakeDamage(physicalDamage, elementalDamage, element, owner);
        }

        // 打到人、或者砸到墙（非触发体的实体碰撞）都消失
        spent = true;
        Destroy(gameObject);
    }
}
