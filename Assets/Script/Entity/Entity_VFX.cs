using System.Collections;
using UnityEngine;

/// <summary>
/// 通用特效工具箱：挂在 Entity 根物体上（Player / Enemy 共用）。
///
/// 铁律：这里只负责「怎么播」，不负责「什么时候播」。
/// 什么时候播由状态机的 Update() / 动画事件决定 —— 和血条、闪白一样，表现层不参与决策。
///
/// 现在提供两个原语：
///   · 残影（Ghosts）  —— 给高速移动留影子，不需要任何美术资源
///   · 一次性特效（SpawnVFX）—— 生成一个预制体，到点自动销毁（尘土 / 刀光 / 爆点都走这个）
/// </summary>
public class Entity_VFX : MonoBehaviour
{
    [Header("残影")]
    [Tooltip("每隔多久留一个残影（秒）。0.02~0.05 比较好看，越小越密")]
    public float ghostInterval = 0.04f;

    [Tooltip("一个残影活多久（秒），也就是淡出的总时长")]
    public float ghostLifetime = 0.25f;

    [Tooltip("残影起始颜色，A 通道 = 起始透明度")]
    public Color ghostColor = new Color(0.45f, 0.85f, 1f, 0.5f);

    [Tooltip("残影相对精灵的偏移，一般往身后压一点点就行")]
    public Vector2 ghostOffset = Vector2.zero;

    protected Entity entity;
    protected SpriteRenderer sr;

    private Coroutine ghostRoutine;

    protected virtual void Awake()
    {
        entity = GetComponent<Entity>();

        // 精灵画在 Animator 子物体上，所以必须用 InChildren（和 Entity 抓 anim 的方式一致）
        sr = GetComponentInChildren<SpriteRenderer>();
    }

    //================= 残影：给「高速移动」留影子 =================

    /// 开始连续留残影。谁 Start 谁负责 Stop —— 状态的 Exit() 里一定要停。
    public void StartGhosts()
    {
        StopGhosts();                       // 防止重复开两条协程，否则影子会翻倍
        ghostRoutine = StartCoroutine(GhostRoutine());
    }

    public void StopGhosts()
    {
        if (ghostRoutine == null) return;

        StopCoroutine(ghostRoutine);
        ghostRoutine = null;
    }

    private IEnumerator GhostRoutine()
    {
        while (true)//永循环
        {
            SpawnGhost();
            yield return new WaitForSeconds(ghostInterval);
        }
    }

    /// 抓当前这一帧的贴图，复制一份「会淡出、会自己销毁」的精灵。
    protected void SpawnGhost()//dash的人物残影
    {
        if (sr == null || sr.sprite == null) return;

        GameObject ghost = new GameObject("Ghost");

        // 位置 / 旋转直接抄世界值：角色翻转是父级绕 Y 转 180°，抄旋转就等于抄了朝向
        ghost.transform.SetPositionAndRotation(sr.transform.position + (Vector3)ghostOffset, sr.transform.rotation);

        // 缩放取绝对值：180° 旋转会让 lossyScale 变成负数，负数 × 已经翻过的旋转 = 翻两次
        Vector3 scale = sr.transform.lossyScale;
        ghost.transform.localScale = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));

        SpriteRenderer ghostSr = ghost.AddComponent<SpriteRenderer>();
        ghostSr.sprite = sr.sprite;                    // 抓的是「此刻正在播的那一帧」
        ghostSr.flipX = sr.flipX;
        ghostSr.flipY = sr.flipY;
        ghostSr.sortingLayerID = sr.sortingLayerID;
        ghostSr.sortingOrder = sr.sortingOrder - 1;    // 压在本体后面

        // 本体材质丢了（粉红）时不要跟着抄，让残影用默认精灵材质，至少是能看出形状的
        if (sr.sharedMaterial != null)
            ghostSr.sharedMaterial = sr.sharedMaterial;

        ghostSr.color = ghostColor;

        StartCoroutine(FadeAndDestroy(ghostSr));
    }

    private IEnumerator FadeAndDestroy(SpriteRenderer ghostSr)//销毁人物dash的残影
    {
        Color start = ghostSr.color;   // 记住出生时的颜色，之后每帧都从它重新算，不叠加
        float time = 0f;

        while (time < ghostLifetime)
        {
            // 先算 t 再走时间：Clamp01 保证 t 永远落在 0~1，alpha 永远不会变成负数
            float t = Mathf.Clamp01(time / ghostLifetime);

            Color color = start;
            color.a = start.a * (1f - t);   // 线性淡出；想更柔和就换成 start.a * (1f - t * t)
            ghostSr.color = color;
            // (.a 是透明度：1 = 不透明，0 = 全透明)

            yield return null;              // 等下一帧
            time += Time.deltaTime;
        }

        // 收尾：最后一帧可能还留着一丢丢 alpha，彻底清零再销毁，避免闪一下
        ghostSr.color = new Color(start.r, start.g, start.b, 0f);
        Destroy(ghostSr.gameObject);
    }

    //================= 一次性特效（尘土 / 刀光 / 爆点）=================

    /// 在指定位置生成一次性特效，lifetime 秒后自动销毁。(拖prefab)
    public GameObject SpawnVFX(GameObject prefab, Vector3 position, Quaternion rotation, float lifetime = 1f)
    {
        if (prefab == null) return null;

        GameObject effect = Instantiate(prefab, position, rotation);//生成prefab
        Destroy(effect, lifetime);                 // 和粒子自己的 Stop Action 撞了就撞了，Destroy 两次不报错
        return effect;
    }
}
