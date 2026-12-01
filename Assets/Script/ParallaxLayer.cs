using UnityEngine;

[System.Serializable]//让 Layer 在 Inspector 里可以展开
public class ParallaxLayer
{
    [Tooltip("这一层的根：它自己是 3 张图里的一张，另外 2 张挂在它下面")]
    public Transform rootLayers;

    [Range(0f, 1f)]
    [Tooltip("0 = 和地面同速（最近），1 = 贴住镜头（最远）")]
    public float parallaxRate = 0.5f;
}
