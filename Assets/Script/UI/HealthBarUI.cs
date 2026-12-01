using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 通用血条。Player / Enemy 共用同一个脚本，血条挂在谁下面就跟谁。
///
/// 两种工作模式，脚本自己判断：
///
///   【挂载模式】血条是目标自己的子物体（挂在 Player 或 Enemy 下面）
///       → 位置：延用它进入 Play 那一刻的相对位置（你在编辑器里摆的样子）
///       → 始终写世界坐标 + 世界朝向，所以父级怎么翻都影响不到它：
///            · 父级用 localScale 取负翻转 → 负缩放传不下来
///            · 父级用 transform.Rotate(0,180,0) 翻转（这是 Entity.Flip 的做法）→ 旋转传不下来
///       → 不需要 Camera、不需要 Canvas
///
///   【跟随模式】血条不在目标下面（挂在 Canvas 上）
///       → 每帧把 target 的世界坐标转成屏幕坐标，血条跟着头顶跑
///       → 位置 = 目标位置 + World Offset
///
/// Target 留空时的自动查找顺序：
///   1. GetComponentInParent&lt;Entity_Health&gt;()  ← 血条挂在 Enemy 下面时自动绑到那个 Enemy
///   2. FindFirstObjectByType&lt;Player_Health&gt;()  ← 兜底找玩家
/// 所以敌人血条只需要把同一个预制体挂到 Enemy 下，Target 栏什么都不用填。
///
/// 填充显示支持两种写法：
///   - uGUI Slider（脚本自己会用 GetComponent&lt;Slider&gt; 找到）→ 走 slider.value
///   - 裸 Image，Type = Filled → 走 fillAmount
/// </summary>
public class HealthBarUI : MonoBehaviour
{
    [Header("绑定")]
    [Tooltip("留空则自动找：先找自己父级链上的 Entity_Health（挂敌人下面时用这个），再兜底找玩家")]
    [SerializeField] private Entity_Health target;
    [Tooltip("目标死亡后隐藏血条。敌人/prefab 建议勾上；玩家想一直显示就不勾")]
    [SerializeField] private bool hideOnDeath = true;

    [Header("显示")]
    [Tooltip("裸 Image 的填法：那条 Image，Type 必须设成 Filled。用 uGUI Slider 的话这一栏可以留空")]
    [SerializeField] private Image fillImage;
    [Tooltip("变化的平滑速度，越小越硬。0 = 瞬间跳")]
    [SerializeField] private float lerpSpeed = 10f;

    [Header("跟随（只有血条不在目标下面时才生效）")]
    [Tooltip("留空 = 自动跟随 Target 所在的物体")]
    [SerializeField] private Transform followAnchor;
    [Tooltip("相对锚点的世界坐标偏移。Y 一般取角色身高的一半再高一点点。挂载模式下这一项被忽略")]
    [SerializeField] private Vector3 worldOffset = new Vector3(0f, 1.6f, 0f);

    private float targetFill = 1f;   // 血条"应该"是多少
    private float currentFill = 1f;  // 屏幕上真正显示到多少，慢慢追上 targetFill
    private Slider slider;           // 用 uGUI Slider 做血条时不为 null
    private RectTransform rectTransform;
    private Canvas canvas;

    // ---- 挂载模式专用 ----
    private bool attachedToTarget;              // true = 血条是目标自己的子物体
    private Vector3 authoredWorldOffset;        // 进入 Play 时，血条相对锚点的世界偏移
    private Quaternion authoredWorldRotation;   // 进入 Play 时，血条的世界朝向

    private void Awake()
    {
        // 忘了拖 Image 时自己往下找一个
        if (fillImage == null)
            fillImage = GetComponentInChildren<Image>();

        // 用的是 uGUI Slider 就优先走它（它自己会算 Fill Area 的宽度）。
        // 注意：Slider 往往是血条预制体下面的一层子物体（HealthBar/Slider），
        // 只 GetComponent 会漏掉它 → 静默退化成 fillAmount，而 Image 又不是 Filled 类型，
        // 结果就是"数字变了但条子不动"。所以这里必须连子物体一起找。
        slider = GetComponent<Slider>();
        if (slider == null)
            slider = GetComponentInChildren<Slider>();

        rectTransform = transform as RectTransform;
        canvas = GetComponentInParent<Canvas>();
    }

    private void Start()
    {
        if (target == null)
            target = GetComponentInParent<Entity_Health>();      // 挂在敌人下面时，自动绑到那个敌人

        if (target == null)
            target = FindFirstObjectByType<Player_Health>();     // 兜底：玩家

        if (target == null || (slider == null && fillImage == null))
        {
            Debug.LogWarning($"{name}: 血条缺少 Target（或既没有 Slider 也没有 Fill Image），已停止更新", this);
            enabled = false;
            return;
        }

        // 走 fillAmount 这条路时，Image 的 Type 必须是 Filled，否则写进去不会有任何视觉变化
        if (slider == null && fillImage != null && fillImage.type != Image.Type.Filled)
        {
            Debug.LogWarning($"{name}: 血条的 Image「{fillImage.name}」Type 是 {fillImage.type}，" +
                             "只有 Filled 才会响应 fillAmount。请把 Type 改成 Filled，" +
                             "或者在血条下面放一个 Slider 让脚本自动接管", this);
        }

        if (followAnchor == null)
            followAnchor = target.transform;

        // 血条挂在目标下面 → 挂载模式。
        // 例外：如果它躺在 Screen Space - Overlay 的 Canvas 上，那把本地坐标算来算去没有意义，
        //       因为 Overlay Canvas 根本不参与世界变换，这种情况一律走屏幕换算。
        attachedToTarget = followAnchor != null
                           && transform.IsChildOf(followAnchor)
                           && !(canvas != null && canvas.renderMode == RenderMode.ScreenSpaceOverlay);

        if (attachedToTarget)
        {
            // 记住"你现在摆的样子"，之后每帧按这个相对世界位置/朝向摆回去
            authoredWorldOffset = transform.position - followAnchor.position;
            authoredWorldRotation = transform.rotation;
        }

        // 初始值直接读，不靠事件 ——
        // 因为 Start 的时候血还没掉过，事件永远不会发；而血条自己必须一开始就是满的。
        targetFill = target.maxHealth > 0f ? target.currentHealth / target.maxHealth : 0f;
        currentFill = targetFill;
        ApplyFill(currentFill);

        target.OnHealthChanged += HandleHealthChanged;
        target.OnDeath += HandleDeath;
    }

    private void OnDestroy()
    {
        // 必须退订：目标销毁后事件还持有这个 UI 的引用，再触发就是空引用
        if (target == null) return;

        target.OnHealthChanged -= HandleHealthChanged;
        target.OnDeath -= HandleDeath;
    }

    private void Update()
    {
        // 平滑追。lerpSpeed = 0 时直接跳变
        if (lerpSpeed <= 0f)
            currentFill = targetFill;
        else
            currentFill = Mathf.Lerp(currentFill, targetFill, lerpSpeed * Time.deltaTime);

        ApplyFill(currentFill);
    }

    // 位置放在 LateUpdate：等角色移动、Animator、相机(Cinemachine)这一帧都算完再更新，否则血条会抖
    private void LateUpdate()
    {
        if (followAnchor == null) return;

        if (attachedToTarget)
            StayAttachedToAnchor();
        else
            FollowTarget();
    }


    /// 挂载模式：把血条钉在世界空间里的固定相对位置，并且保持世界朝向不变。
    ///
    /// 为什么这样写就翻不动了：
    ///   transform.position / transform.rotation 都是"世界"属性，赋值时会自己反算出 local 值。
    ///   所以父级是 localScale = -2 也好，是 Rotate(0,180,0) 也好，都只影响它自己的 local，
    ///   我们每帧重新写一遍世界值，血条就等于完全脱离了父级的翻转。
    ///
    /// 注意：只在 LateUpdate 里改，不用管 Start 之前；打开场景编辑时也不会动你摆的位置。
    private void StayAttachedToAnchor()
    {
        transform.position = followAnchor.position + authoredWorldOffset;
        transform.rotation = authoredWorldRotation;
    }

    /// 跟随模式：血条不在目标下面，自己把自己摆到目标头顶。
    private void FollowTarget()
    {
        Vector3 worldPoint = followAnchor.position + worldOffset;

        // 挂在 Canvas 上的 UI：需要转成 Canvas 的坐标系
        if (canvas != null)
        {
            Camera worldCamera = Camera.main;
            if (worldCamera == null) return;

            Vector3 screenPoint = worldCamera.WorldToScreenPoint(worldPoint);

            // z < 0 表示目标在相机背后，这时候转换出来的坐标是反的，血条会飞到屏幕另一边
            if (screenPoint.z < 0f) return;

            if (canvas.renderMode == RenderMode.ScreenSpaceOverlay)
            {
                // Overlay：canvas 的世界坐标就是像素坐标，直接给
                if (rectTransform != null) rectTransform.position = screenPoint;
                return;
            }

            // Screen Space - Camera：先投到 canvas 所在的那个平面上
            Camera uiCamera = canvas.worldCamera != null ? canvas.worldCamera : worldCamera;
            float planeDistance = Mathf.Max(0.01f, canvas.planeDistance);
            Vector3 pos = uiCamera.ScreenToWorldPoint(
                new Vector3(screenPoint.x, screenPoint.y, planeDistance));

            if (rectTransform != null) rectTransform.position = pos;
            else transform.position = pos;
            return;
        }

        // 纯世界空间的血条（用 Sprite 拼的，没有 Canvas）
        transform.position = worldPoint;
    }

    /// <summary>
    /// 把 0~1 的比例真正写进 UI。Slider 和裸 Image 两种写法都支持。
    /// </summary>
    private void ApplyFill(float value01)
    {
        value01 = Mathf.Clamp01(value01);

        if (slider != null)
        {
            // uGUI Slider：交给它自己算，Fill Area 的宽度它会处理
            slider.value = Mathf.Lerp(slider.minValue, slider.maxValue, value01);
        }
        else if (fillImage != null)
        {
            fillImage.fillAmount = value01;
        }
    }

    private void HandleHealthChanged(float current, float max)
    {
        targetFill = max > 0f ? Mathf.Clamp01(current / max) : 0f;
    }

    private void HandleDeath()
    {
        if (hideOnDeath)
            gameObject.SetActive(false);
    }
}
