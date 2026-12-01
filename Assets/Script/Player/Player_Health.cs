using System.Collections;
using UnityEngine;

public class Player_Health : Entity_Health
{
    [Header("无敌帧")]
    [Tooltip("受伤后多久内免疫伤害（秒）。0 = 不无敌")]
    public float invincibleDuration = 1f;

    [Header("受击击退")]
    public float knockbackForceX = 5f;
    public float knockbackForceY = 8f;

    [Header("受击闪白")]
    public Color flashColor = new Color(1f, 0.35f, 0.35f, 1f);
    public float flashDuration = 0.12f;

    [Header("格挡")]
    [Tooltip("格挡成功之后的无敌时长（秒）：只为了挡住同一刀的第 2、3 个 Collider。\n" +
             "千万别用上面那个 1 秒，否则举盾就等于无敌。")]
    public float blockInvincibleDuration = 0.15f;

    private float invincibleUntil;      // 无敌截止时间戳
    private Color baseColor = Color.white;   // 精灵原本的颜色，闪完要还原
    private Coroutine flashRoutine;    // 正在跑的闪白协程，连续受伤时要先停掉上一个
    private Player player;             // 同一个物体上的 Player：用来问"现在是不是在格挡"
    private bool hitWasBlocked;        // 这一刀是被格挡吃下来的（DamageEffect 里换成格挡的表现）

    protected override void Awake()
    {
        base.Awake();   // 父类负责找 entity / entityStats / rb / sr，以及 currentHealth = maxHealth

        player = GetComponent<Player>();
        if (player == null)
            player = GetComponentInParent<Player>();

        if (sr != null)
            baseColor = sr.color;   // 记住原色，否则闪完回不来
    }

    protected override bool AttackEvaded()// 子类重写：这一刀是否没生效（闪避 / 无敌帧）
    {
        return Time.time < invincibleUntil;     // 无敌中，这一刀不生效
    }


    //=======  格挡判定写在这里  =======
    // 为什么不写在 AttackEvaded()：它只能"把整刀免掉"，区分不了完美/普通，也改不了伤害数字。
    // 为什么不写在 DamageEffect()：它在扣血之后才调用，改不了已经扣掉的伤害。
    public override bool TakeDamage(float damage, float elementalDamage, ElementType element, Transform damageDealer)
    {
        if (isDead) return false;

        if (player != null && player.IsInBlockState)
        {
            Player_BlockState block = player.blockState;

            // ---- 完美格挡：一点血都不掉 ----
            if (block.IsPerfectBlock)
            {
                block.NotifyBlockedHit(true);
                player.vfx.PlayPerfectBlock();   // 播完美格挡特效
                Debug.Log("完美格挡！");
                return false;   // 不走 base：所以不扣血、不闪红、不击退、也不进那 1 秒无敌
            }

            // ---- 普通格挡：照样扣血，只是扣得少 ----
            if (block.IsBlocked)
            {
                block.NotifyBlockedHit(false);

                damage *= player.blockDamageMultiplier;
                elementalDamage *= player.blockDamageMultiplier;

                // 伤害公式仍然只有 Entity_Stats 一个出口：这里只把"打进来的数字"改小，其余原样交给父类走完
                hitWasBlocked = true;
                bool result = base.TakeDamage(damage, elementalDamage, element, damageDealer);
                hitWasBlocked = false;
                Debug.Log("普通格挡，伤害减免");
                return result;
            }
        }

        return base.TakeDamage(damage, elementalDamage, element, damageDealer);
    }


    // 子类重写：击退、闪白、音效等受击之后的表现
    protected override void DamageEffect(Transform damageDealer, float damage)
    {
        // ---- 被格挡吃下来的那一刀：不击退、不闪红 ----
        if (hitWasBlocked)
        {
            // 只给一点点无敌，挡住同一刀剩下的 Collider（多 Collider 会重复结算）
            invincibleUntil = Time.time + blockInvincibleDuration;
            // 以后要做格挡火花/音效，就加在这里
            return;
        }

        // 一受伤就开始算无敌，注意这行在 AttackEvaded() 之后才走到
        invincibleUntil = Time.time + invincibleDuration;

        // ---- 击退：从攻击者指向自己的方向推开 ----
        if (damageDealer != null && rb != null)
        {
            float dir = Mathf.Sign(transform.position.x - damageDealer.position.x);//击退方向：从攻击者指向自己的方向

            rb.linearVelocity = new Vector2(dir * knockbackForceX, knockbackForceY);
        }

        // ---- 闪白 ----
        if (sr != null)
            Flash();
    }

    //受击闪白
    private void Flash()
    {
        if (!isActiveAndEnabled) return;

        if (flashRoutine != null)
            StopCoroutine(flashRoutine);   // 连续挨打时重来，别让多个协程抢着改颜色

        flashRoutine = StartCoroutine(FlashRoutine());
    }

    //受击闪白协程
    private IEnumerator FlashRoutine()
    {
        float t = 0f;

        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(0.01f, flashDuration);
            sr.color = Color.Lerp(flashColor, baseColor, t);// 线性插值，t=0 时是 flashColor，t=1 时是 baseColor
            yield return null;
        }

        sr.color = baseColor;
        flashRoutine = null;
    }
}
