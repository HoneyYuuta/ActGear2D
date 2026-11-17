using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// 近接攻撃（剣・拳）の当たり判定を制御するクラス。
/// 
/// 主な担当機能：
/// 1. 雑魚敵およびボスへのダメージ・ヒットストップ付与
/// 2. 弾消しフラグ（canCutBullets）有効時の敵弾（EnemyBullet）両断消滅処理
/// 3. アニメーションイベント等に応じたコライダーの有効化・無効化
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

    private Collider2D col;

    // コンポーネント参照の取得と初期化
    void Awake()
    {
        col = GetComponent<Collider2D>();
        col.isTrigger = true;
        col.enabled = false;
    }

    // ダメージ値の設定
    public void SetDamage(int newDamage) => damage = newDamage;

    // 弾消し能力の有効フラグ設定
    public void SetCanCutBullets(bool enable) => canCutBullets = enable;

    // 無敵無視フラグの設定
    public void SetIgnoreInvincible(bool enable) => ignoreInvincible = enable;

    // 敵に付与する無敵時間の設定（-1なら敵本来の無敵時間を使用）
    public void SetCustomInvincibleTime(float duration) => customInvincibleTime = duration;

    // 当たり判定の有効化
    public void Activate()
    {
        col.enabled = false;
        col.enabled = true;
    }

    // 当たり判定の無効化
    public void Deactivate()
    {
        if (col != null) col.enabled = false;
    }

    // 敵および敵弾との接触判定（個別無敵時間をEnemyBaseへ伝達）
    void OnTriggerEnter2D(Collider2D other)
    {
        var enemy = other.GetComponent<EnemyBase>();
        if (enemy != null)
        {
            enemy.TakeDamage(damage, hitStopDuration, ignoreInvincible, customInvincibleTime);
            return;
        }

        // 敵の弾を切り落とす弾消し処理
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