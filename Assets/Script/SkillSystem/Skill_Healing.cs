using UnityEngine;

/// <summary>
/// 回血：光环式持续治疗（Heal over Time），不占状态机、不锁移动。
///
/// 按下 Q（和格挡共用一键，两者互斥，见 Player_SkillManager.TryUnlock）之后，
/// 接下来 healDuration 秒里每帧回一点血 —— 这期间可以正常跑、跳、砍。
///
/// 为什么不做成 Player_HealState：
///   状态是"独占"的，进了 HealState，Player_MoveState.Update() 就不再跑了
///   → 回血时走不了路。而回血的设计意图恰恰是"边打边回"。
///   所以它是挂在玩家身上的一个计时器组件，不是姿态。
///
/// 表现全靠血条和特效，**不需要动 Animator**：
///   Entity_Health.Heal() 内部会触发 OnHealthChanged，血条 UI 自动跟着涨。
/// </summary>
public class Skill_Healing : Skill_Base
{
    [Header("数值")]
    [Tooltip("总共回多少血（平摊到 healDuration 秒里）")]
    public float healAmount = 30f;

    [Tooltip("持续多少秒")]
    public float healDuration = 5f;

    [Header("规则")]
    [Tooltip("回血期间挨打要不要中断？勾上 = 挨一下就停，紧张感更强")]
    public bool cancelOnDamage = false;

    [Tooltip("可选：回血期间跟着玩家的特效（留空就只看血条变化）")]
    public GameObject healVFX;

    /// <summary>现在正在回血吗（给 UI / 特效查询）</summary>
    public bool IsHealing { get; private set; }

    private float healPerSecond;
    private float endTime;
    private GameObject vfxInstance;

    // 延迟取值，不要在 Awake 里缓存：
    //   Entity.health 是在 Entity.Awake() 里才赋值的，Awake 阶段访问可能是 null。
    private Entity_Health Health => player != null ? player.health : null;

    protected override void Awake()
    {
        base.Awake();   // 里面会 GetComponentInParent<Player>() 找玩家

        // ⚠️ 这个组件挂在技能总管那个物体下（Player_SkillManager 里是用
        //    GetComponentInChildren<Skill_Healing>() 找它的），它不在 Player 层级里，
        //    所以基类往上面找 Player 一定失败 —— 这里兜一下。
        if (player == null) player = FindAnyObjectByType<Player>();

        if (player == null)
        {
            Debug.LogWarning("[技能] Skill_Healing 找不到 Player，回血不会生效", this);
            enabled = false;
        }
    }

    private void Start()
    {
        // 订阅受伤放 Start：到这一帧 health 一定已经赋值了
        if (cancelOnDamage && Health != null) Health.OnDamaged += HandleDamaged;
    }

    private void OnDestroy()
    {
        if (Health != null) Health.OnDamaged -= HandleDamaged;
    }

    private void OnDisable()
    {
        StopHealing();
    }

    /// <summary>
    /// 按下技能键时调用（由 Player.Update() 里那行 Player_SkillManager.TryUseHealing() 进来）。
    /// 内部会先检查"解锁了吗 + 冷却好了吗"，不满足直接返回。
    /// </summary>
    public override void TryUseSkill()
    {
        if (!CanUseSkill()) return;

        IsHealing = true;
        endTime = Time.time + healDuration;
        healPerSecond = healDuration > 0f ? healAmount / healDuration : healAmount;

        // 冷却从"按下的瞬间"开始算 —— 所以回血期间连点也不会无限续杯
        SetSkillOnCooldown();

        if (healVFX != null)
        {
            vfxInstance = Instantiate(healVFX, player.transform);
            vfxInstance.transform.localPosition = Vector3.zero;
        }
    }

    private void Update()
    {
        if (!IsHealing) return;

        Entity_Health h = Health;
        if (h == null || h.isDead)                // 半路死了就停
        {
            StopHealing();
            return;
        }

        h.Heal(healPerSecond * Time.deltaTime);   // Heal 自己会 clamp 到 maxHealth

        if (Time.time >= endTime) StopHealing();
    }

    private void StopHealing()
    {
        IsHealing = false;

        if (vfxInstance != null)
        {
            Destroy(vfxInstance);
            vfxInstance = null;
        }
    }

    private void HandleDamaged(Transform attacker)
    {
        if (cancelOnDamage) StopHealing();
    }
}
