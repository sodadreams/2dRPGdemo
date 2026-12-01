using UnityEngine;

/// <summary>
/// 玩家专属特效：把 Entity_VFX 的通用原语组装成「游戏事件」（冲刺 / 落地 / 攻击……）。
///
/// 状态机只调这里的方法，不去碰粒子 / 残影的细节 ——
/// 这样以后想让冲刺换个颜色、加个爆点，只改这个文件，不碰已经调好的 Player_DashState。
///
/// 挂载要求：必须和 Player、Entity_VFX 以外的组件一样，直接挂在 Player 根物体上。
/// （Player_DashState 通过 player.vfx 调它，没挂会直接 NullReferenceException，这是故意的）
/// </summary>
public class Player_VFX : Entity_VFX
{
    [Header("冲刺")]
    [Tooltip("冲刺瞬间的一次性特效（尘土 / 爆气圈）")]
    public GameObject dashStartEffect;

    [Tooltip("起步特效用完多久销毁（秒），要比粒子总时长长一点")]
    public float dashStartEffectLifetime = 1f;





    [Header("完美格挡特效")]
    public GameObject perfectBlockEffect;

    [Tooltip("特效用完多久销毁（秒）")]
    public float perfectBlockEffectLifetime = 1f;

    [Tooltip("特效生成点（留空 = 挂在角色根节点上，再用下面的偏移往上顶）。\n" +
             "在 Player 下面建一个空物体拖进来，之后就能直接在 Scene 视图里拖动它调位置")]
    public Transform perfectBlockPoint;

    [Tooltip("在生成点基础上的局部微调偏移（米）")]
    public Vector2 perfectBlockOffset = Vector2.zero;

    private Player player;

    // 头顶上活着的那一个完美格挡特效。新的来了就把它顶掉，保证同一时间只有一个
    private GameObject perfectBlockInstance;

    protected override void Awake()
    {
        base.Awake();                       // 基类负责抓 entity 和 sr
        player = GetComponent<Player>();
    }

    /// 冲刺开始：留残影 + 播起步特效
    /// dir = 这一次冲刺锁死的方向（+1 右 / -1 左），由状态机传进来，不要自己猜 facingDir
    public void PlayDashStart(int dir)
    {
        StartGhosts();

        if (dashStartEffect == null) return;

        Vector3 spawnPos = sr != null ? sr.transform.position : transform.position;

        // 预制体默认朝右 → 朝左时绕 Y 轴转 180°。
        //如果预制体美术默认是朝左的，就把下面两个分支对调。
        Quaternion rotation = dir < 0 ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;

        SpawnVFX(dashStartEffect, spawnPos, rotation, dashStartEffectLifetime);
    }

    /// 冲刺结束（dash 状态 Exit 时调）
    public void PlayDashEnd()
    {
        StopGhosts();
    }

    /// <summary>
    /// 完美格挡特效：和血条一个思路 —— **当子物体挂在角色身上**，所以角色怎么移动、怎么转身，
    /// 特效都跟着走，而不是留在原地自己播完。
    ///
    /// 为什么不用 SpawnVFX：那个原语是"世界坐标一次性特效"（尘土 / 爆点），生成完就和角色脱钩了。
    /// </summary>
    public void PlayPerfectBlock()
    {
        if (perfectBlockEffect == null) return;

        // 新的顶掉旧的：同一时间头顶只留一个，连挡不会再叠成一团
        if (perfectBlockInstance != null)
            Destroy(perfectBlockInstance);

        // 挂在生成点下面（跟着角色）；没摆生成点就挂在角色根节点，靠局部偏移往上顶
        Transform parent = perfectBlockPoint != null ? perfectBlockPoint : transform;

        GameObject effect = Instantiate(perfectBlockEffect, parent);

        // Instantiate(prefab, parent) 会保留预制体自己的局部坐标，
        // 所以这里强制归位到生成点上，否则会带着预制体的偏移跑偏。
        // z 往镜头方向压一点点：Sorting Order 和角色精灵相同时，z 小的会画在上面，避免被身体挡住。
        effect.transform.localPosition = new Vector3(perfectBlockOffset.x, perfectBlockOffset.y, -0.05f);
        effect.transform.localRotation = Quaternion.identity;

        perfectBlockInstance = effect;

        Destroy(effect, perfectBlockEffectLifetime);
    }

}
