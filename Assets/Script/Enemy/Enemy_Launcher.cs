using UnityEngine;

/// 投掷出口。敌人身上挂一个，指向一个飞行物预制体；投掷状态只负责"什么时候扔"。
///
/// 伤害怎么算不归这里管：走 AttackData（和近战、玩家攻击完全同一条路），
/// 算好一次塞给飞行物，飞行物命中时直接把这几个数交出去。
public class Enemy_Launcher : MonoBehaviour
{
    [Header("预制体")]
    [Tooltip("必须挂 Enemy_Projectile + Rigidbody2D(Trigger) + 一个 Trigger 碰撞体")]
    public Enemy_Projectile projectilePrefab;

    [Header("出口位置")]
    [Tooltip("相对 Enemy 根物体的偏移。敌人朝左时会自动水平镜像")]
    public Vector2 spawnOffset = new Vector2(.6f, .6f);

    [Header("伤害")]
    [Tooltip("这一招的倍率配置。和 Entity_Combat 用的是同一个类，敌人近战/远程可以各配一份")]
    [SerializeField] private StatMultiplierData statMultiplier;
    [Tooltip("临时微调用。1 = 完全按数值表算出来的伤害")]
    [SerializeField] private float damageScale = 1f;

    private void Awake()
    {
        // 最常见的坑：拖进来的是"场景里的那个 Bullet 实例"，而不是 Project 窗口里的预制体资产。
        // 场景实例会被 Enemy_Projectile.Start() 里的 Destroy(gameObject, lifetime) 在几秒后销毁，
        // 一销毁，这个引用就变成 null，后面所有投掷都报"没拖 projectilePrefab"。
        if (projectilePrefab != null && projectilePrefab.gameObject.scene.IsValid())
        {
            Debug.LogError(
                $"{name} 的 projectilePrefab 指向的是场景里的实例「{projectilePrefab.name}」，不是预制体资产。" +
                $"它会在 {projectilePrefab.lifetime} 秒后被自己销毁，之后这个引用就变空了。" +
                "把场景里的 Bullet 删掉，改从 Project 窗口把 Bullet.prefab 拖进来", this);
        }

        // 子弹能生成但看不见，最常见的就是预制体上没图
        if (projectilePrefab != null && projectilePrefab.gameObject.scene.IsValid() == false)
        {
            SpriteRenderer prefabSr = projectilePrefab.GetComponentInChildren<SpriteRenderer>();
            if (prefabSr == null || prefabSr.sprite == null)
                Debug.LogWarning($"{name} 的子弹预制体没有 Sprite，生成出来是看不见的", projectilePrefab);
        }
    }

    /// 由 Enemy_ThrowState 调用。dir = +1 右 / -1 左
    public void Throw(float dir)
    {
        if (projectilePrefab == null)
        {
            Debug.LogError($"{name} 的 Enemy_Launcher 没拖 projectilePrefab", this);
            return;
        }

        Entity_Stats stats = GetComponent<Entity_Stats>();
        if (stats == null)
        {
            Debug.LogError($"{name} 没有 Entity_Stats，投掷物算不出伤害", this);
            return;
        }

        if (statMultiplier == null)
        {
            Debug.LogError($"{name} 的 Enemy_Launcher 没配 StatMultiplierData", this);
            return;
        }

        // 敌人固定用第 0 段（走 default 倍率），和 Entity_Combat 里 GetCurrentAttackStep() 返回 0 是同一个约定
        AttackData attackData = new AttackData(stats, statMultiplier, 0);

        // 偏移要跟着朝向镜像，否则朝左扔的时候飞行物会从背后的位置冒出来
        Vector3 offset = spawnOffset;
        offset.x *= dir;
        Vector3 spawnPos = transform.position + offset;

        Enemy_Projectile projectile = Instantiate(projectilePrefab, spawnPos, Quaternion.identity);

        // 临时诊断日志：确认"确实生成了"、生成在哪里。
        // 如果控制台有这行但屏幕上看不到子弹，问题就在子弹预制体本身（Sprite 没图 / 层被挡住）
       

        projectile.Setup(
            attackData.physicalDamage * damageScale,
            attackData.elementalDamage * damageScale,
            attackData.elementType,
            dir,
            transform);

        // TODO: 音效 / 手上冒个粒子
    }
}
