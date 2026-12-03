using UnityEngine;

/// <summary>
/// 领域展开（按 E）：以玩家为中心长出一个圆 —— 展开 → 停留 → 收缩消失。
///
/// 它只负责两件事：
///   1. **半径的唯一真相**：视觉圆圈和攻击判定都读同一个 CurrentDiameter，
///      不会出现"看起来还在圈里，其实打不到"这种两套数据对不上的问题。
///   2. 展开期间告诉 Player_Combat：「攻击判定别用刀身那个方框，用我这个圆」
///      —— 在 Player_Combat.GetDetectedColliders 里覆写。伤害公式、段倍率一个字都不用改。
///
/// 尺寸单位统一是**直径**（= 你在 Scene 里看到的圆圈大小），
/// 所以 maxDomainSize = 10 就是一个 10 个世界单位的圆，半径 5。
/// </summary>
public class Skill_DomainExpansion : Skill_Base
{
    [Header("领域设置（尺寸都是直径）")]
    [Tooltip("最大直径。10 = 10 个世界单位（大概 3 个角色高）")]
    public float maxDomainSize = 10f;

    [Tooltip("展开速度：每秒长多少个单位的直径。10 ÷ 3 ≈ 3.3 秒展开完")]
    public float expandSpeed = 3f;

    [Tooltip("长到最大之后停留几秒")]
    public float domainDuration = 3f;

    [Tooltip("收缩速度：每秒缩多少个单位的直径。填 0 = 用 expandSpeed × 1.5（收得比展开快一点，手感更利落）")]
    public float shrinkSpeed = 0f;

    [Header("判定")]
    [Tooltip("领域内哪个层算敌人（勾 Enemy）。留空 = 打不到任何人，按下 E 会报错提醒你")]
    public LayerMask whatIsEnemy;

    [Header("视觉（可选）")]
    [Tooltip("自己做的圆圈预制体，上面挂 SkillObject_UnlimitedVoid。留空 = 自动生成一个圆，先看效果")]
    public GameObject domainPrefab;

    [Tooltip("自动生成的圆用什么颜色")]
    public Color autoColor = new Color(0.55f, 0.15f, 0.75f, 0.55f);

    [Header("渲染层次")]
    [Tooltip("勾上 = 自动跟玩家用同一个 Sorting Layer，并排在玩家后面 1 位。\n" +
             "为什么不让你自己填：跨 Sorting Layer 时，层的顺序优先于 order，\n" +
             "你填再小的 order 也可能因为层排在后面而被整层盖住。")]
    public bool autoBehindPlayer = true;

    [Tooltip("相对玩家精灵的 order 偏移：-1 = 在玩家身后（推荐）。想让圆圈盖在人身上就填 +1")]
    public int sortingOffset = -1;

    [Header("音效（可选）")]
    [Tooltip("音频数据 SO 里 player 列表中的 audioName（比如 domain）。留空 = 不播")]
    public string castSoundName = "";

    // 全局唯一：Player_Combat 通过它问"现在有没有领域"
    public static Skill_DomainExpansion active;

    public bool IsActive { get; private set; }

    /// <summary>当前直径（世界单位）。视觉和判定都读它。</summary>
    public float CurrentDiameter { get; private set; }

    public float CurrentRadius => CurrentDiameter * 0.5f;

    /// <summary>领域的中心：跟着玩家走。想让领域定在原地，把这里改成固定一个点。</summary>
    public Vector3 CenterPosition => player != null ? player.transform.position : transform.position;

    private enum Phase { Idle, Expand, Hold, Shrink }

    private Phase phase = Phase.Idle;
    private float holdTimer;
    private SkillObject_UnlimitedVoid visual;

    protected override void Awake()
    {
        base.Awake();

        // 这个组件挂在技能总管下面（Skills_Holder），不在 Player 的层级里，
        // 所以 GetComponentInParent<Player>() 一定失败 —— 必须用 FindAnyObjectByType 兜底。
        if (player == null) player = FindAnyObjectByType<Player>();

        if (player == null)
        {
            Debug.LogWarning($"[领域] {name} 找不到 Player，领域不会响应按键", this);
            enabled = false;
        }
    }

    private void OnDisable()
    {
        // 场景重载 / 组件被关掉时，把已经生成的圆圈收掉，别留在下一个场景里
        if (IsActive) EndDomain();
    }

    private void Update()
    {
        if (player == null) return;

        // 按键从输入资产读（Player/Ultimate → <Keyboard>/e），不写死按键。
        // 按键检测放在技能自己身上，Player.cs 一行都不用改。
        if (player.input.Player.Ultimate.WasPressedThisFrame())
            TryUseSkill();

        if (!IsActive) return;

        // 玩家死了就把领域强制收掉，免得尸体上还挂着一个圈
        if (player.health != null && player.health.isDead)
        {
            EndDomain();
            return;
        }

        switch (phase)
        {
            case Phase.Expand:
                CurrentDiameter = Mathf.MoveTowards(CurrentDiameter, maxDomainSize, expandSpeed * Time.deltaTime);
                if (CurrentDiameter >= maxDomainSize - 0.001f)
                {
                    CurrentDiameter = maxDomainSize;
                    phase = Phase.Hold;
                    holdTimer = domainDuration;
                }
                break;

            case Phase.Hold:
                holdTimer -= Time.deltaTime;
                if (holdTimer <= 0f)
                    phase = Phase.Shrink;
                break;

            case Phase.Shrink:
                CurrentDiameter = Mathf.MoveTowards(CurrentDiameter, 0f, GetShrinkSpeed() * Time.deltaTime);
                if (CurrentDiameter <= 0.001f)
                    EndDomain();
                break;
        }
    }

    private float GetShrinkSpeed() => shrinkSpeed > 0f ? shrinkSpeed : expandSpeed * 1.5f;

    /// <summary>按下 E 时调这里。不能重复展开，也不会在冷却里展开。</summary>
    public override void TryUseSkill()
    {
        if (IsActive) return;

        if (!CanUseSkill())
        {
            Debug.Log($"[领域] 还在冷却里（{Cooldown} 秒），再等等");
            return;
        }

        if (whatIsEnemy.value == 0)
        {
            // 和 Entity_Combat 的 whatIsTarget 一样，留空不会报错、只会静默打不到人。
            // 这里故意吼一声，省得你对着"按 E 没伤害"猜半小时。
            Debug.LogError("[领域] whatIsEnemy 没勾任何层，领域内打不到任何敌人（勾 Enemy）", this);
        }

        CurrentDiameter = 0f;
        phase = Phase.Expand;
        IsActive = true;
        active = this;

        SpawnVisual();

        // 音效放在这里而不是按键处：只有"真的展开成功"才响，
        // 冷却中、已经开着的时候按 E 是静音的（否则玩家会以为技能放出去了）
        //=============================================================================================================
        //============================血量低于50%时播放雨爱,会赢的,五条老师===========================
        //if (!string.IsNullOrEmpty(castSoundName) && playerHealth.currentHealth/playerHealth.maxHealth <.5)
        //    AudioManager.PlayPlayer(castSoundName);
        //=============================================================================================================

        Debug.Log($"[领域] 展开：最大 {maxDomainSize} / 停留 {domainDuration}s");
    }

    /// <summary>收工：清掉圆圈、清静态引用、这时才开始算冷却。</summary>
    private void EndDomain()
    {
        if (!IsActive) return;

        IsActive = false;
        phase = Phase.Idle;
        CurrentDiameter = 0f;

        if (active == this) active = null;

        if (visual != null) Destroy(visual.gameObject);
        visual = null;

        // 冷却从"领域消失"那一刻算：一放出去就该有整段冷却，
        // 而不是展开 3 秒就把冷却吃掉一半。
        SetSkillOnCooldown();
    }

    // ==================== 给 Player_Combat 用 ====================

    /// <summary>
    /// 领域内的所有敌人。Player_Combat 用它替换掉原来的方框判定。
    /// 返回 null 表示"现在没有领域，按老规矩用方框"。
    /// </summary>
    public static Collider2D[] TryGetDomainTargets()
    {
        if (active == null || !active.IsActive || active.CurrentRadius <= 0f) return null;

        return Physics2D.OverlapCircleAll(active.CenterPosition, active.CurrentRadius, active.whatIsEnemy);
    }

    // ==================== 视觉 ====================

    private void SpawnVisual()
    {
        GameObject go = domainPrefab != null
            ? Instantiate(domainPrefab, CenterPosition, Quaternion.identity)
            : BuildFallbackVisual();

        visual = go.GetComponent<SkillObject_UnlimitedVoid>();
        if (visual == null) visual = go.GetComponentInChildren<SkillObject_UnlimitedVoid>();

        // 不管圆是代码生成的还是你自己的预制体，层次都在这里统一修正一遍
        ApplySortingTo(go.GetComponentInChildren<SpriteRenderer>(true));

        if (visual != null)
            visual.SetupDomain(this);
        else
            Debug.LogWarning("[领域] 预制体上没有 SkillObject_UnlimitedVoid，圆圈不会跟着半径缩放", go);
    }

    /// <summary>
    /// 把圆圈排到玩家精灵的后面。
    ///
    /// 为什么不让你在 Inspector 里选 Sorting Layer：
    /// 跨 Sorting Layer 时**层的顺序优先于 order**，你 order 填 -100 也可能整层被盖住；
    /// 而玩家的层叫什么、order 是几，是这个项目的历史决定的，写死任何名字都会错。
    /// 所以直接读玩家的 SpriteRenderer，复制它的层，再往后挪一位 —— 永远不会错。
    /// </summary>
    private void ApplySortingTo(SpriteRenderer rend)
    {
        if (rend == null || !autoBehindPlayer || player == null) return;

        SpriteRenderer playerSR = player.GetComponentInChildren<SpriteRenderer>(true);
        if (playerSR == null) return;

        rend.sortingLayerID = playerSR.sortingLayerID;
        rend.sortingOrder = playerSR.sortingOrder + sortingOffset;
    }

    /// <summary>没拖预制体时用的占位圆圈：运行时生成一张圆环贴图，不用美术资源也能看到效果。</summary>
    private GameObject BuildFallbackVisual()
    {
        GameObject go = new GameObject("[领域视觉]");

        SpriteRenderer rend = go.AddComponent<SpriteRenderer>();
        rend.sprite = GetCircleSprite(128);
        rend.color = autoColor;

        go.AddComponent<SkillObject_UnlimitedVoid>();
        return go;
    }

    private static Sprite cachedCircle;

    /// <summary>
    /// 生成一张"边缘亮环 + 中心完全透明"的圆贴图，世界直径正好 1 个单位。
    ///
    /// 为什么中心要透明：2D 动作游戏里，任何光环/领域类特效都不能用一个实心圆，
    /// 因为玩家必须**永远看得见自己的角色**。中心透明 + 边缘亮环，
    /// 一方面让角色不被压暗，另一方面就算以后层次又排错了，也顶多是"有点脏"，不至于看不见人。
    /// 这是双保险的第二层（第一层是上面的 ApplySortingTo）。
    /// </summary>
    private static Sprite GetCircleSprite(int size)
    {
        if (cachedCircle != null) return cachedCircle;

        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;

        float center = (size - 1) * 0.5f;
        float outer = size * 0.5f - 1f;
        float ring = Mathf.Max(2f, size * 0.035f);   // 亮环厚度

        Color32[] pixels = new Color32[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = new Vector2(x - center, y - center).magnitude;

                float alpha;
                if (d > outer)
                {
                    alpha = 0f;                                        // 圆外
                }
                else
                {
                    float ringAlpha = Mathf.Clamp01((d - (outer - ring)) / ring);   // 边缘：0→1 的亮环
                    float t = Mathf.Clamp01(d / outer);                             // 0 中心 → 1 边缘
                    float glowAlpha = Mathf.Pow(t, 3f) * 0.25f;                     // 中心几乎透明，越靠边越亮
                    alpha = Mathf.Max(ringAlpha, glowAlpha);
                }

                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.Clamp(alpha * 255f, 0f, 255f));
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply();

        // pixelsPerUnit = size → 这张贴图在世界里正好 1 个单位宽
        cachedCircle = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return cachedCircle;
    }
}
