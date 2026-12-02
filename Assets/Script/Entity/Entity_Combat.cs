using System;
using UnityEngine;

public class Entity_Combat : MonoBehaviour
{

    private Entity_Stats stats;


    [Header("Target detection")]
    [Tooltip("每段的检测框锚点。拖 Player 下的子物体进来，数组长度 = 段数。\n子物体自身的 Z 旋转 = 判定框的倾斜角")]
    [SerializeField] private Transform[] targetCheck;

    [Tooltip("每段的检测框尺寸（宽 × 高，世界单位，全宽全高）。长度自动跟随上面的数组")]
    [SerializeField] private Vector2[] targetCheckSize;

    [Tooltip("能被攻击到的层，勾 Enemy。留空(0) = 什么都打不到，而且不会报错")]
    [SerializeField] private LayerMask whatIsTarget;

    [Header("Debug")]
    [Tooltip("在 Scene 视图里画出所有检测框")]
    [SerializeField] private bool drawGizmos = true;

    //=========================================================
    //  攻击执行
    //=========================================================
    [SerializeField] protected StatMultiplierData statMultiplier;   // 每个战斗组件自己持有一份配置

    /// 现在打的是第几段：玩家覆写成 1~4；敌人不覆写就是 0（0 走 GetBasicAttackMultiplier 的 default，倍率 1）
    protected virtual int GetCurrentAttackStep() => 0;

    /// 这次攻击该用第几个检测框（下标从 0 开始）。
    /// 默认按连击段号走：第 1 段用框 0、第 2 段用框 1……
    /// 段号是 1~4，数组是 0~3，所以减 1；敌人 step 是 0，减 1 得 -1，用 Max 兜回框 0。
    /// 不属于连击的招式（比如玩家的下坠攻击）在子类里覆写它，指到自己那个框。
    protected virtual int GetCheckIndex() => Mathf.Max(0, GetCurrentAttackStep() - 1);

    public virtual void Awake()
    {
        stats = GetComponent<Entity_Stats>();
    }



    public virtual void PerformAttack()
    {
        if (stats == null)
        {
            Debug.LogError($"{name} 没有 Entity_Stats 组件，打不出伤害", this);
            return;
        }

        if (statMultiplier == null)
        {
            Debug.LogError($"{name} 的 StatMultiplierData 是空的，打不出伤害", this);
            return;
        }

        int currentStep = GetCurrentAttackStep();

        // 用哪个检测框由 GetCheckIndex() 决定：
        // 普通连击 = 段号 - 1；下坠攻击这类特殊招式由 Player_Combat 覆写成固定框。
        int checkIndex = GetCheckIndex();

        AttackData AttackData = new AttackData(stats, statMultiplier, currentStep);

        float physicalDamage = AttackData.physicalDamage;
        float elementalDamage = AttackData.elementalDamage;
        ElementType elementType = AttackData.elementType;

        foreach (var target in GetDetectedColliders(checkIndex))
        {
            IDamagable damagable = target.GetComponentInParent<IDamagable>();
            if (damagable == null) continue;


            damagable.TakeDamage(physicalDamage,elementalDamage,elementType,transform);
        }
    }




    // virtual：子类可以换掉"打到了谁"的算法（玩家在领域展开期间换成圆盘判定），
    // 但伤害计算仍然只有下面 PerformAttack 这一条路，不重复、不跑偏。
protected virtual Collider2D[] GetDetectedColliders(int i)
    {
        if (!HasValidCheck(i)) return Array.Empty<Collider2D>();//表示没有这个段的检测框，返回空数组（不是 null，避免外面 foreach 报错）

        return Physics2D.OverlapBoxAll(
            targetCheck[i].position,   // 框的中心
            GetSafeSize(i),            // 全宽全高
            GetBoxAngle(i),            // 倾斜角（度）
            whatIsTarget);
    }


    //  检测框的三个读数
    /// 尺寸：负数按 0 处理，避免奇葩数据
    private Vector2 GetSafeSize(int i)
    {
        Vector2 size = targetCheckSize[i];
        return new Vector2(Mathf.Max(0f, size.x), Mathf.Max(0f, size.y));
    }

    /// 角度：取检测点世界空间的 +X 轴方向。
    /// 不能直接用 eulerAngles.z —— 角色翻转后它给的是 θ，而实际需要的是 180-θ（见下面的说明）
    private float GetBoxAngle(int i)
    {
        Vector2 axis = targetCheck[i].right;
        if (axis.sqrMagnitude < 0.0001f) return 0f;
        return Mathf.Atan2(axis.y, axis.x) * Mathf.Rad2Deg;
    }


    /// 数组本身可能为 null、两个数组长度可能不一致、元素可能留空 —— 所有判断收口在这里
    private bool HasValidCheck(int i)//有效的检测框：数组本身不为 null、两个数组长度一致、元素不为 null
    {
        if (targetCheck == null || targetCheckSize == null) return false;
        if (i < 0 || i >= targetCheck.Length || i >= targetCheckSize.Length) return false;
        return targetCheck[i] != null;
    }



    //  编辑器：尺寸数组自动跟随锚点数组
    private void OnValidate()//unity自带的函数：Inspector 里值被修改时会调用（包括拖拽、手动输入、Reset、AddComponent、Prefab 还原等）
    {
        if (targetCheck == null) return;

        // 长度已经一致就什么都不做，避免反复生成数组
        if (targetCheckSize != null && targetCheckSize.Length == targetCheck.Length) return;

        Vector2[] resized = new Vector2[targetCheck.Length];

        for (int i = 0; i < resized.Length; i++)
        {
            // 原有的值原样保留；新增的位置给一个默认的刀身尺寸
            resized[i] = (targetCheckSize != null && i < targetCheckSize.Length) ? targetCheckSize[i] : new Vector2(1.5f, 1f);
        }

        targetCheckSize = resized;
    }



    //  调试绘制：把所有段的检测框一次画出来
    private static readonly Color[] CheckColors =
    {
        new Color(1.00f, 0.35f, 0.35f),   // 第 1 段 红
        new Color(1.00f, 0.75f, 0.20f),   // 第 2 段 橙
        new Color(0.40f, 1.00f, 0.40f),   // 第 3 段 绿
        new Color(0.40f, 0.70f, 1.00f),   // 第 4 段 蓝
    };

    private void OnDrawGizmos()
    {
        if (!drawGizmos) return;
        if (targetCheck == null || targetCheckSize == null) return;
        if (targetCheck.Length == 0) return;

        int count = Mathf.Min(targetCheck.Length, targetCheckSize.Length);

        for (int i = 0; i < count; i++)
        {
            if (targetCheck[i] == null) continue; // 这个位置没拖 Transform,继续

            Vector2 size = GetSafeSize(i);// 负数按 0 处理
            if (size.x <= 0f || size.y <= 0f) continue; // 尺寸 0 画不出来，跳过

            Vector3 center = targetCheck[i].position;// 世界坐标（子物体翻转后自动跟着走）
            Color color = CheckColors[i % CheckColors.Length];// 按段号循环取色

            // Gizmos.DrawWireCube 本身不支持旋转，靠 Gizmos.matrix 把坐标系转过去,Gizmos.matrix 一旦设置，之后所有 Gizmos. 绘制都会被这个矩阵变换一遍。
            Matrix4x4 oldMatrix = Gizmos.matrix;
            Gizmos.matrix = Matrix4x4.TRS(center, Quaternion.Euler(0f, 0f, GetBoxAngle(i)), Vector3.one);//Matrix4x4.TRS = Translate（平移）Rotate（旋转）Scale（缩放），三个参数

            Vector3 drawSize = new Vector3(size.x, size.y, 0f);

            // 半透明填充：几个框重叠时分不清边界，填充能看出重叠区域
            Gizmos.color = new Color(color.r, color.g, color.b, 0.12f);
            Gizmos.DrawCube(Vector3.zero, drawSize);// 实心方块 (12% 不透明度)

            Gizmos.color = color;
            Gizmos.DrawWireCube(Vector3.zero, drawSize);//画「轴对齐」的盒子

            Gizmos.matrix = oldMatrix;   // 必须还原，否则后面的 gizmo 全被旋转


#if UNITY_EDITOR
            UnityEditor.Handles.Label(center + Vector3.up * (size.y * 0.5f + 0.2f), $"#{i + 1}");//在场景里画出编号，方便调试。+0.2f 是偏移，让数字不贴在框上
#endif
        }
    }
}