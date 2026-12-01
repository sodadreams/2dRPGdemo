using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 死亡 → 结算黑幕 → 按"重开键"重开一局。
///
/// 键位不写死在代码里：走输入资产的 UI → ResetGame（现在绑的是 R）。
/// 想换键 / 加手柄键，去 Assets/InputSystem/PlayerInputSet.inputactions 里改，代码不用动。
///
/// 为什么是"重载场景"而不是"原地满血复活"：
/// 原地复活要手动把 input.Enable()、状态机、敌人仇恨、技能冷却、无敌帧全部还原一遍，
/// 少还原一样就是个难查的 bug（最常见的是复活瞬间又被砍死、或者死亡状态永远出不去）。
/// LoadScene 直接把整个场景重建，天然干净。
///
/// 挂在哪：不用挂。类里有 RuntimeInitializeOnLoadMethod，进 Play 会自动创建一个
/// [GameOverSequence] 物体（同 Unity 自动生成的 EventSystem）。场景里手动挂了一个也能用，
/// 那时自举会检测到已有的实例并且不重复创建。
///
/// 生命周期：这个物体是 DontDestroyOnLoad 的，必须活过场景重载。
/// RuntimeInitializeOnLoadMethod 只在"游戏启动时的第一次场景加载"跑一次，
/// LoadScene 之后不会重跑 —— 所以如果它随场景一起被销毁，重开一局之后
/// 按重开键没反应、再死一次也没有黑幕。
/// 场景重载后靠 SceneManager.sceneLoaded 重新订阅新场景里的 Player。
/// </summary>
public class GameOverSequence : MonoBehaviour
{
    [Header("时序（全部用不受 timeScale 影响的真实时间）")]
    [Tooltip("死亡后多久之内按重开键无效（秒）。留一点时间让人看清自己是怎么死的，也防手滑。")]
    public float restartLockTime = 0.8f;

    [Tooltip("没死的时候也能按重开键。演示 / 录像时很方便；不想要这个行为就关掉。")]
    public bool restartWhenAlive = true;

    [Tooltip("黑幕淡入时长（秒）")]
    public float fadeDuration = 0.7f;

    [Tooltip("提示文字比黑幕晚多久出现（秒）")]
    public float hintDelay = 0.35f;

    [Header("文字")]
    [Tooltip("注意保持英文或数字：默认的 LiberationSans SDF 字体没有汉字，写中文会显示成方块。")]
    public string deathTitle = "YOU DIED";

    public string restartHint = "PRESS  {key}  TO RESTART";

    [Header("配色")]
    public Color overlayColor = new Color(0.02f, 0.01f, 0.01f, 0.78f);
    public Color titleColor = new Color(0.74f, 0.13f, 0.13f, 1f);

    private Player player;
    private PlayerInputSet uiInput;     // 本组件专用的输入资产实例，只开 UI map
    private CanvasGroup overlay;        // 整个结算界面的透明度总闸
    private TextMeshProUGUI hintText;   // 单独存一份：它比黑幕晚出现

    private bool isDead;
    private bool isRestarting;          // 上锁：防止一次按键触发两次 LoadScene
    private float diedAt;

    /// <summary>
    /// 自举：场景加载完成后如果还没有 GameOverSequence，就自己建一个。
    /// 好处是不用去 Canvas 上拖组件（这个项目已经有过"忘了拖 UI 槽位"导致静默失灵的历史）。
    /// 想改成手动挂：把下面这个方法整段删掉，然后在场景里放一个带本组件的空物体。
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindAnyObjectByType<GameOverSequence>() != null) return;

        GameObject go = new GameObject("[GameOverSequence]");
        go.AddComponent<GameOverSequence>();

        // 这一句是"重开能重开第二次"的关键：LoadScene 会把当前场景里的所有物体销毁，
        // 而 Bootstrap 只会在游戏启动时跑一次，不会在每次 LoadScene 后重跑。
        // 不加 DontDestroyOnLoad 的话，第一次重开后本组件就没了 ——
        // 表现就是：按 R 重开一次，之后就再按也没反应；而且第二局死了不会出黑幕。
        DontDestroyOnLoad(go);
    }

    private void Awake()
    {
        // 自己 new 一份输入资产实例（Player.cs 也是这么干的），而不是共用 Player 那一份。
        //
        // 理由：死亡时 Player_DeadState 会停掉玩法输入。如果共用实例，那边只要用了一次
        // asset 级的 input.Disable()，UI map 就跟着一起关掉 —— 重开键正好卡在最需要它的时候失灵。
        //
        // 这里是双保险：
        //   ① 独立实例（只开 UI map）→ 别人怎么开关都波及不到；
        //   ② Player_DeadState 那边也改成只停 Player map（见 Player_DeadState.cs）。
        // 常驻 UI / 暂停菜单都是这个路子：UI 输入的启停自己说了算。
        uiInput = new PlayerInputSet();

        BuildOverlay();     // 要在 uiInput 之后：界面上的按键提示是从输入资产里读的
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;

        if (uiInput == null) return;

        uiInput.UI.Enable();                                        // 只开 UI，Player map 归 Player 自己管
        uiInput.UI.ResetGame.performed += OnRestartPressed;         // 键位在 .inputactions 里，代码不写死
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;

        if (uiInput == null) return;

        uiInput.UI.ResetGame.performed -= OnRestartPressed;
        uiInput.UI.Disable();
    }

    /// <summary>
    /// 订阅死亡事件放在 Start 而不是 Awake：player.health 是 Entity.Awake() 里才赋值的，
    /// 而两个物体的 Awake 执行顺序不确定 —— 在 Awake 里订阅有可能拿到 null。
    /// Start 一定在所有 Awake 之后跑，这样就与顺序无关了。
    /// </summary>
    private void Start()
    {
        BindPlayer();
    }

    /// <summary>
    /// 每次场景加载完成后重新绑一次。重开是"重载场景"，旧 Player 连同它身上的事件
    /// 一起被销毁了，不重新订阅的话第二局死了就没有黑幕。
    /// </summary>
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ResetForNewScene();
        BindPlayer();
    }

    private void BindPlayer()
    {
        // 先退掉旧引用（旧 Player 通常已经随场景销毁，这里是为了不留下悬空订阅）
        if (player != null && player.health != null)
            player.health.OnDeath -= HandlePlayerDeath;

        player = FindAnyObjectByType<Player>();

        if (player == null)
        {
            Debug.LogWarning("GameOverSequence：场景里找不到 Player，死亡结算不会生效", this);
            return;
        }

        if (player.health == null)
        {
            Debug.LogWarning("GameOverSequence：Player 上没有 Entity_Health，死亡结算不会生效", this);
            return;
        }

        player.health.OnDeath += HandlePlayerDeath;
    }

    /// <summary> 场景重载后把结算界面和几个状态位全部归零 </summary>
    private void ResetForNewScene()
    {
        StopAllCoroutines();

        isDead = false;
        isRestarting = false;   // 忘了这一行，重开之后 Update 会一直 return，R 键永远没反应
        diedAt = 0f;

        if (overlay != null)
        {
            overlay.alpha = 0f;
            overlay.blocksRaycasts = false;
            if (overlay.gameObject.activeSelf) overlay.gameObject.SetActive(false);
        }

        if (hintText != null)
        {
            Color hint = hintText.color;
            hint.a = 0f;
            hintText.color = hint;
        }
    }

    private void OnDestroy()
    {
        // 退订：不留悬空引用（本物体是 DontDestroyOnLoad 的，所以这行通常只在退出游戏时跑到）
        if (player != null && player.health != null)
            player.health.OnDeath -= HandlePlayerDeath;

        // 自己 new 出来的 InputActionAsset 要自己销毁，否则退出 Play 时 Input System 会报泄漏
        uiInput?.Dispose();
        uiInput = null;
    }

    /// <summary>
    /// 重开键的响应。走的是输入资产 UI/ResetGame 的 performed 事件，
    /// 所以键位、手柄键、要不要长按，全都改 .inputactions 就行，这个文件不用动。
    /// </summary>
    private void OnRestartPressed(InputAction.CallbackContext context)
    {
        if (isRestarting) return;                    // 已经在重开了，别再响应

        if (isDead)
        {
            // 死后留一点时间让人看清自己是怎么死的，也防手滑
            if (Time.unscaledTime - diedAt < restartLockTime) return;
        }
        else if (!restartWhenAlive)
        {
            return;                                  // 没死就不许重开（可在 Inspector 里关掉）
        }

        Restart();
    }

    private void HandlePlayerDeath()
    {
        if (isDead) return;

        isDead = true;
        diedAt = Time.unscaledTime;
        StartCoroutine(ShowRoutine());
    }

    /// <summary>
    /// 从输入资产里读出重开键的显示名（比如 "R"），让屏幕提示与实际绑定永远一致。
    /// 在 .inputactions 里把键改掉，界面文字会自动跟着变 —— 代码和 Inspector 都不用碰。
    /// 读不到就退回 "R"，不至于显示成空白。
    /// </summary>
    private string RestartKeyName()
    {
        if (uiInput == null) return "R";

        string key = uiInput.UI.ResetGame.GetBindingDisplayString();
        return string.IsNullOrEmpty(key) ? "R" : key;
    }

    private void Restart()
    {
        isRestarting = true;

        // 这一行很关键：以后如果加了命中顿帧 / 死亡慢动作 / 暂停菜单，
        // Time.timeScale 可能停在 0 或者 0.2，不还原的话重开之后整局游戏都是慢放。
        Time.timeScale = 1f;
        AudioListener.pause = false;

        // 用当前场景重载。buildIndex 为 -1 说明这个场景没进 Build Settings，
        // 那种情况下只能按名字加载（编辑器里点 Play 没问题，打包会失败，所以下面会提醒）。
        Scene current = SceneManager.GetActiveScene();
        if (current.buildIndex >= 0)
            SceneManager.LoadScene(current.buildIndex);
        else
            SceneManager.LoadScene(current.name);
    }

    //=========================  以下都是界面搭建  =========================

    private IEnumerator ShowRoutine()
    {
        overlay.gameObject.SetActive(true);

        // 黑幕 + 标题一起淡入
        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / Mathf.Max(0.01f, fadeDuration);
            overlay.alpha = Mathf.Clamp01(t);
            yield return null;
        }
        overlay.alpha = 1f;

        // 提示文字晚一点再淡进来，视线自然从标题移到"怎么继续"
        yield return new WaitForSecondsRealtime(hintDelay);

        if (hintText == null) yield break;

        t = 0f;
        Color target = hintText.color;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / 0.4f;
            Color c = target;
            c.a = Mathf.Clamp01(t) * 0.6f;
            hintText.color = c;
            yield return null;
        }
    }

    /// <summary>
    /// 用代码搭界面，不依赖场景里的预制体。
    /// 好处：拷到别的场景也能直接跑；坏处：想换美术就得改代码。
    /// 以后想换成手摆的界面，把 BuildOverlay 里创建的东西换成 [SerializeField] 引用就行。
    /// </summary>
    private void BuildOverlay()
    {
        GameObject root = new GameObject("GameOverOverlay", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        root.transform.SetParent(transform, false);

        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;      // 要盖在所有游戏内 UI（技能树、血条）之上

        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        overlay = root.GetComponent<CanvasGroup>();
        overlay.alpha = 0f;
        overlay.interactable = false;
        overlay.blocksRaycasts = false;   // 纯展示，别吃掉鼠标事件

        // ---- 黑幕 ----
        GameObject backdrop = new GameObject("Backdrop", typeof(Image));
        backdrop.transform.SetParent(root.transform, false);
        Image image = backdrop.GetComponent<Image>();
        image.color = overlayColor;
        image.raycastTarget = false;
        Stretch(image.rectTransform);

        // ---- 标题 ----
        MakeText(root.transform, deathTitle, 130f, titleColor, new Vector2(0f, 70f));

        // ---- 提示（初始透明，ShowRoutine 里再淡入）----
        hintText = MakeText(root.transform, restartHint.Replace("{key}", RestartKeyName()), 40f, new Color(1f, 1f, 1f, 0.6f), new Vector2(0f, -110f));
        Color hint = hintText.color;
        hint.a = 0f;
        hintText.color = hint;

        root.SetActive(false);   // 先藏起来，死了再亮
    }

    private static TextMeshProUGUI MakeText(Transform parent, string content, float size, Color color, Vector2 anchoredPos)
    {
        GameObject go = new GameObject("Text", typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);

        TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();
        text.text = content;
        text.fontSize = size;
        text.color = color;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;

        // 运行时创建的 TMP 文字不会自己去拿默认字体，这里补一句，免得显示成一片空白
        if (TMP_Settings.defaultFontAsset != null)
            text.font = TMP_Settings.defaultFontAsset;

        RectTransform rt = text.rectTransform;
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(1600f, 320f);
        rt.anchoredPosition = anchoredPos;

        return text;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }
}
