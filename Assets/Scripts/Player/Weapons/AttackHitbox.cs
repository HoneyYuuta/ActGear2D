using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// 近接攻撃（剣・拳）の当たり判定を制御するクラス。
/// EnemyBaseへダメージ・ヒットストップ・無敵無視・個別無敵時間・攻撃属性・プレイヤー座標を伝達。
/// =========================================================================================
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class AttackHitbox : MonoBehaviour
{
    [SerializeField] private int damage = 1;
    [SerializeField] private float hitStopDuration = 0.08f;
    [SerializeField] private bool canCutBullets = false;

    private bool ignoreInvincible = false;
    private float customInvincibleTime = -1f;
    private AttackProperty attackProperty = AttackProperty.Normal;
    private EffectType? customEffectType = null;
    private float baseEffectAngle = 0f;
    private float randomAngleRange = 0f;
    private bool applyLaunchOnHit = false;
    private Vector2 launchVelocityOnHit = Vector2.zero;
    private Collider2D col;
    private Transform playerRoot;
    private float defaultHitStopDuration;
    private System.Action<EnemyBase, DamageResult> onHitCallback;

    // コンポーネント初期化とプレイヤー本体座標・既定ヒットストップの記憶
    void Awake()
    {
        col = GetComponent<Collider2D>();
        col.isTrigger = true;
        col.enabled = false;
        defaultHitStopDuration = hitStopDuration;

        var player = GetComponentInParent<PlayerController>();
        playerRoot = player != null ? player.transform : transform.root;
    }

    public float DefaultHitStopDuration => defaultHitStopDuration;
    public void SetDamage(int newDamage) => damage = newDamage;
    public void SetHitStopDuration(float duration) => hitStopDuration = Mathf.Max(0f, duration);
    public void SetCanCutBullets(bool enable) => canCutBullets = enable;
    public void SetIgnoreInvincible(bool enable) => ignoreInvincible = enable;
    public void SetCustomInvincibleTime(float duration) => customInvincibleTime = duration;
    public void SetAttackProperty(AttackProperty prop) => attackProperty = prop;
    public void SetOnHitCallback(System.Action<EnemyBase, DamageResult> callback) => onHitCallback = callback;

    // ヒット時（ダメージ成立時）に敵へ打ち上げ・叩きつけ速度を与える設定
    public void SetLaunchOnHit(bool enable, Vector2 velocity)
    {
        applyLaunchOnHit = enable;
        launchVelocityOnHit = velocity;
    }

    // ヒット時に再生する固有エフェクトの種類・基準角度・揺らぎ幅を設定
    public void SetHitEffect(EffectType? type, float angle = 0f, float randomRange = 0f)
    {
        customEffectType = type;
        baseEffectAngle = angle;
        randomAngleRange = randomRange;
    }

    // 判定有効化
    public void Activate()
    {
        col.enabled = false;
        col.enabled = true;
    }

    // 判定無効化
    public void Deactivate()
    {
        if (col != null) col.enabled = false;
        onHitCallback = null;
    }

    // 敵および敵弾との接触判定
    void OnTriggerEnter2D(Collider2D other)
    {
        var enemy = other.GetComponent<EnemyBase>();
        if (enemy != null)
        {
            Vector2 sourcePos = playerRoot != null ? (Vector2)playerRoot.position : (Vector2)transform.position;
            Vector2 effectPos = other.ClosestPoint(transform.position);
            float finalAngle = baseEffectAngle + Random.Range(-randomAngleRange, randomAngleRange);
            DamageResult result = enemy.TakeDamage(damage, hitStopDuration, ignoreInvincible, customInvincibleTime, sourcePos, attackProperty, effectPos, customEffectType, finalAngle);

            if (result == DamageResult.Hit || result == DamageResult.GuardBroken)
            {
                onHitCallback?.Invoke(enemy, result);
            }

            if (result == DamageResult.Hit && applyLaunchOnHit && enemy.CanBeLaunched)
            {
                float dirX = (playerRoot != null) ? Mathf.Sign(playerRoot.localScale.x) : 1f;
                enemy.ApplyLaunch(new Vector2(dirX * launchVelocityOnHit.x, launchVelocityOnHit.y));
            }
            return;
        }

        if (canCutBullets)
        {
            var bullet = other.GetComponent<EnemyBullet>();
            if (bullet != null)
            {
                Destroy(other.gameObject);
            }
        }
    }
}