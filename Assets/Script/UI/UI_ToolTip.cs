using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 提示框【基类】—— 只管"怎么摆、怎么显隐、什么时候量尺寸"，不管"显示什么内容"。
///
/// 想加一种新提示框（背包物品、告示牌……）就继承它，只做三件事：
///   1. 加自己那套 TextMeshProUGUI / Image 字段
///   2. 写一个 public 的 Show(自己的数据类型 data, RectTransform anchor) 方法，存下 data 再调 ShowAt(anchor)
///   3. 重写 FillContent()，把 data 抄到字段上
///
/// 摆位、翻转、夹屏幕、关射线、量尺寸、强制排版 —— 这些全在基类里，子类一行都不用写。
///
/// 挂载说明：这是**抽象类**（abstract），Unity 不允许把它挂到场景物体上 —— 它没有内容可显示。
/// 想用提示框就挂它的子类，比如 `UI_SkillToolTip`。
/// </summary>
public abstract class UI_ToolTip : MonoBehaviour
{
    /// <summary>当前正在显示的那个提示框（可能有多种提示框，同时只显示一个）</summary>
    public static UI_ToolTip Current { get; private set; }

    [Header("摆放（相对参照物，单位 = 像素）")]
    [Tooltip(
        "X：框和参照物之间的左右距离。正数 = 框在参照物右边；翻到左边时也按这个距离。\n" +
        "Y：框顶边相对参照物顶边的上下偏移。正数往上，负数往下。\n" +
        "改这里只移动提示框，不会移动节点，可以边跑边微调。")]
    [SerializeField] protected Vector2 offset = new Vector2(16f, 0f);

    [Tooltip("离屏幕边缘至少留多少像素")]
    [SerializeField] protected float screenPadding = 12f;

    protected RectTransform SelfRect { get; private set; }   // 自己的矩形（子类偶尔要用）

    private Canvas canvas;              // 自己所在的 Canvas（取最外层）
    private Camera uiCamera;            // Overlay 模式下是 null，其它模式才有值
    private TMP_Text[] texts;           // 缓存所有文字组件，显示时强制它们排版
    private bool initialised;           // 初始化只做一次（Awake 和 ShowAt 都可能来调）
    private bool activatingForShow;     // 正在被 ShowAt 激活，Awake 看到它就别藏

    // 存放参照物四个世界坐标角点的临时数组（避免每次显示都 new）
    private static readonly Vector3[] corners = new Vector3[4];

    //================= 生命周期 =================

    protected virtual void Awake()
    {
        Init();

        // 场景启动时提示框万一是开着的，先藏起来。
        // 但 ShowAt 里的 SetActive(true) 也会触发 Awake，那种情况绝对不能藏 ——
        // 否则第一次悬停就是"激活 → Awake 里又关掉"，屏幕上看不到任何东西。
        if (!activatingForShow)
            Hide();
    }

    /// <summary>
    /// 缓存引用、关射线、设 pivot。可以重复调用，只有第一次有效果。
    ///
    /// 为什么不能只写在 Awake 里：如果这个物体在场景里是**禁用**状态，
    /// 游戏开始时 Unity 根本不会执行 Awake，要等第一次 SetActive(true) 才补跑。
    /// 所以 ShowAt 里也得先调一次，保证在任何情况下引用都已经就绪。
    /// </summary>
    private void Init()//初始要干的东西：缓存引用、关射线、设 pivot。可以重复调用，只有第一次有效果。
    {
        if (initialised) return;
        initialised = true;

        SelfRect = (RectTransform)transform;

        canvas = GetComponentInParent<Canvas>();
        if (canvas != null)
            canvas = canvas.rootCanvas;     // 嵌套 Canvas 的坐标系不一样，统一用最外层的

        // 坐标换算需要"画这个 Canvas 的相机"：Overlay 没有相机（null），其余模式才有
        uiCamera = (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
            ? canvas.worldCamera
            : null;

        // 关键：提示框不能接收鼠标射线。
        // 否则它一冒出来就盖住节点 → 触发 OnPointerExit → 隐藏 → 又触发 OnPointerEnter → 疯狂闪烁
        foreach (Graphic graphic in GetComponentsInChildren<Graphic>(true))
            graphic.raycastTarget = false;

        texts = GetComponentsInChildren<TMP_Text>(true);

        // 以"左上角"为锚点，后面算坐标时最直观：给的就是框的左上角该放哪
        SelfRect.pivot = new Vector2(0f, 1f);
    }

    //================= 给子类用的入口 =================

    /// <summary>
    /// 显示提示框，并把它摆到 anchor 旁边。
    /// 顺序是固定的：先激活 → 子类填内容 → 重新量尺寸 → 再摆位置。
    /// 顺序错了框会按上一帧的尺寸摆，位置偏。
    /// </summary>
    protected void ShowAt(RectTransform anchor)
    {
        Init();                         // 场景里被禁用过的话，Awake 到这一步还没跑，先补上

        activatingForShow = true;
        gameObject.SetActive(true);     // 如果 Awake 还没跑过，它会在这行里同步执行
        activatingForShow = false;

        // 画在所有兄弟物体之上：UI 按层级顺序绘制，提示框若排在节点前面就会被节点盖住。
        // 直接挪到最后，保证它永远在最上层。
        SelfRect.SetAsLastSibling();

        FillContent();          // 子类实现：把数据抄到自己的 Text / Image 上
        RebuildLayout();        // 内容变了，尺寸可能也变了，重新量
        PlaceAt(anchor);        // 摆位置

        Current = this;
    }

    public virtual void Hide()
    {
        if (Current == this)
            Current = null;

        gameObject.SetActive(false);
    }

    //================= 给子类重写的钩子 =================

    /// <summary>把数据填到 UI 上。子类必须实现（基类没有内容可填）</summary>
    protected abstract void FillContent();

    /// <summary>
    /// 内容变了之后重新排版 / 量尺寸。
    /// 默认行为：让所有 TMP 文字立刻排版，再重建布局 —— 这样读到的宽高才是本帧的真实值。
    /// 如果你的提示框里有"动态生成子物体"之类的特殊尺寸逻辑，可以重写它。
    /// </summary>
    protected virtual void RebuildLayout()
    {
        if (texts != null)
        {
            foreach (TMP_Text text in texts)
            {
                // TMP 的文字尺寸是"懒算"的：改了 .text 之后它不会立刻知道新的首选宽高
                if (text != null)
                    text.ForceMeshUpdate();
            }
        }

        LayoutRebuilder.ForceRebuildLayoutImmediate(SelfRect);
    }

    /// <summary>提示框当前的尺寸（子类想用固定尺寸可以重写）</summary>
    protected virtual Vector2 MeasureSize()
    {
        return SelfRect.rect.size;
    }

    //================= 摆放（基类包了，子类不用管） =================

    /// <summary>
    /// 把框摆到参照物旁边：
    ///   · 默认贴在参照物右边，框顶边对齐参照物顶边 + offset.y
    ///   · 右边放不下 → 翻到左边
    ///   · 下面放不下 → 往上挪
    ///   · 最后兜底夹取，保证任何情况下都留在屏幕里
    /// </summary>
    private void PlaceAt(RectTransform anchor)
    {
        if (canvas == null) return;

        RectTransform canvasRect = (RectTransform)canvas.transform;

        // 参照物的矩形（转换到 Canvas 的局部坐标系里）。没有参照物就当它是个 (0,0) 的点
        Rect anchorRect;
        if (anchor == null)
            anchorRect = default;
        else if (!TryGetRectInCanvas(anchor, canvasRect, out anchorRect))
            return;

        Vector2 size = MeasureSize();
        Vector2 halfCanvas = canvasRect.rect.size * 0.5f;

        float leftLimit = -halfCanvas.x + screenPadding;
        float rightLimit = halfCanvas.x - screenPadding;
        float bottomLimit = -halfCanvas.y + screenPadding;
        float topLimit = halfCanvas.y - screenPadding;

        // 目标 = 框的"左上角"坐标（因为 Awake 里把 pivot 设成了左上）

        // 1) 默认：贴在参照物右边，顶边对齐（再按 offset.y 上下挪）
        Vector2 target = new Vector2(anchorRect.xMax + offset.x, anchorRect.yMax + offset.y);

        // 2) 右边放不下 → 翻到参照物左边（同样留 offset.x 的间距）
        if (target.x + size.x > rightLimit)
            target.x = anchorRect.xMin - offset.x - size.x;

        // 3) 下面放不下 → 往上提，让框底边贴住参照物底边
        if (target.y - size.y < bottomLimit)
            target.y = anchorRect.yMin + offset.y + size.y;

        // 4) 兜底夹取：参照物贴近屏幕边缘时，也不能把框挤出去
        target.x = Mathf.Clamp(target.x, leftLimit, rightLimit - size.x);
        target.y = Mathf.Clamp(target.y, bottomLimit + size.y, topLimit);

        // 用世界坐标写回去：这样不依赖提示框自己的 anchors 怎么设，父物体在哪也不会算错
        SelfRect.position = canvasRect.TransformPoint(target);
    }

    /// <summary>
    /// 把目标物体的矩形换算到 Canvas 的局部坐标系里。
    /// 先取世界坐标的四个角（不假设 pivot 在中心），再转屏幕坐标，最后转 Canvas 局部坐标。
    /// </summary>
    private bool TryGetRectInCanvas(RectTransform targetRect, RectTransform canvasRect, out Rect result)
    {
        result = default;

        
        targetRect.GetWorldCorners(corners);

        Vector2 topLeftScreen = RectTransformUtility.WorldToScreenPoint(uiCamera, corners[1]);
        Vector2 bottomRightScreen = RectTransformUtility.WorldToScreenPoint(uiCamera, corners[3]);

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                canvasRect, topLeftScreen, uiCamera, out Vector2 topLeft))
            return false;

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                canvasRect, bottomRightScreen, uiCamera, out Vector2 bottomRight))
            return false;

        result = Rect.MinMaxRect(topLeft.x, bottomRight.y, bottomRight.x, topLeft.y);
        return true;
    }
}
