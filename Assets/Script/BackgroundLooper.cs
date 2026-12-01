using UnityEngine;

// ===========================================================
// 无限滚动背景（带视差）
//
// 做法（一句话）：
//   一层背景 = 一个父物体 + 它下面 3 张一模一样的图。
//   每帧只要把整个父物体摆到"起始位置 + 镜头位移 × 视差系数"，
//   再按一张图的宽度把多出来的整数张挪掉（取模），
//   这层背景就永远待在镜头旁边，看起来是无限长的。
//
// 为什么"按一张图取模"不会露缝：
//   3 张图长得一模一样，把整层平移"一张图的宽度"画面完全不变。
//   所以可以放心地把整层往左/往右挪整数张，既不会挪丢，也不会出现接缝。
//
// 用法：
//   1. 挂在一个物体上（比如 Background），Layers 里一层一条。
//   2. Root 拖这一层的父物体（它自己是 3 张里的一张，另外 2 张挂在它下面）。
//   3. Parallax Rate：0 = 和地面同速（最近）；1 = 完全贴住镜头（最远，屏幕上不动）。
//      参考：天空 0.8~1，城镇 0.4~0.5。
// ===========================================================
// 执行顺序排到 1000：让本脚本的 LateUpdate 在摄像机的 LateUpdate 之后再跑。
// 否则读到的会是"上一帧"的镜头位置，背景会慢半帧，动起来像抖。
[DefaultExecutionOrder(1000)]
public class BackgroundLooper : MonoBehaviour
{
   

    [Header("每层一条：天空一条、城镇一条")]
    [SerializeField] private ParallaxLayer[] layers = new ParallaxLayer[0];

    [Header("跟着谁走？留空 = 主摄像机")]
    [SerializeField] private Transform target;

    private float[] baseX;        // 每层一开始摆在哪
    private float[] imageWidth;   // 每层一张图有多宽（用来取模）
    private float startCamX;      // 镜头一开始在哪
    private Camera cam;

    private void Start()
    {
        cam = Camera.main;
        if (cam == null)
        {
            Debug.LogWarning("BackgroundLooper：场景里找不到 MainCamera，脚本已关闭。", this);
            enabled = false;
            return;
        }

        if (target == null) target = cam.transform;

        if (layers == null || layers.Length == 0)
        {
            Debug.LogWarning("BackgroundLooper：Layers 是空的，脚本已关闭。", this);
            enabled = false;
            return;
        }

        baseX = new float[layers.Length];
        imageWidth = new float[layers.Length];

        for (int i = 0; i < layers.Length; i++)
        {
            Transform root = layers[i].rootLayers;
            if (root == null)
            {
                Debug.LogWarning("BackgroundLooper：第 " + i + " 层的 Root 没填，脚本已关闭。", this);
                enabled = false;
                return;
            }

            SpriteRenderer[] sprites = root.GetComponentsInChildren<SpriteRenderer>();
            if (sprites.Length == 0)
            {
                Debug.LogWarning("BackgroundLooper：" + root.name + " 下面找不到 SpriteRenderer，脚本已关闭。", this);
                enabled = false;
                return;
            }

            // 一张图的宽度：取这一层里最宽的那张（3 张应该一样大）
            float width = 0f;
            float[] centers = new float[sprites.Length];
            for (int s = 0; s < sprites.Length; s++)
            {
                centers[s] = sprites[s].bounds.center.x;// 记录每张图的中心点 x 坐标，用来检查是不是等距铺开
                if (sprites[s].bounds.size.x > width)
                    width = sprites[s].bounds.size.x;// 取最宽的那张
            }

            imageWidth[i] = width;
            baseX[i] = root.position.x;

            if (sprites.Length < 3)
                Debug.LogWarning("BackgroundLooper：" + root.name + " 下面只有 " + sprites.Length +
                                 " 张图，建议铺 3 张（首尾相接），否则挪动时会露空边。", this);

            // 检查是不是等距铺开：不等距的话，每次循环挪一张会"跳"一下
            System.Array.Sort(centers);
            for (int s = 1; s < centers.Length; s++)
            {
                float gap = centers[s] - centers[s - 1];
                if (Mathf.Abs(gap - width) > 0.1f)
                    Debug.LogWarning("BackgroundLooper：" + root.name + " 里两张图的间距是 " +
                                     gap.ToString("F2") + "，但图宽是 " + width.ToString("F2") +
                                     "，对不上。请把 3 张摆成等距（间距 = 图宽），否则每次循环会跳一下。", this);
            }
        }

        startCamX = target.position.x;// 记录镜头一开始在哪,target是摄像机的transform
    }

    // 用 LateUpdate：摄像机是在 LateUpdate 里跟着玩家走完的，这里再算，背景才不会抖。
    private void LateUpdate()
    {
        float camX = target.position.x;// 镜头现在在哪

        for (int i = 0; i < layers.Length; i++)
        {
            float w = imageWidth[i];

            // 这一层"应该"在哪：起始位置 + 镜头移动的距离 × 视差系数
            float desired = baseX[i] + (camX - startCamX) * layers[i].parallaxRate;

            // 平移整数张图画面不变，所以把整层挪到离镜头最近的那个位置（相当于取模）
            float k = Mathf.Round((desired - camX) / w);//Mathf.Round 在 | x | ≥ 0.5 时进位，也就是：这层中心离镜头中心超过半张图宽（w / 2）的那一刻，k 跳 1，整层瞬移 w。

            Vector3 pos = layers[i].rootLayers.position;
            pos.x = desired - k * w;//整层瞬移 w，保证整层离镜头最近。这样就不会露缝了。
            layers[i].rootLayers.position = pos;
        }
    }
}
