using System;
using System.Collections;
using UnityEngine;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// プレイヤーのHP管理・被弾リアクション・無敵時間・リスポーン・ジャスト見切りを統括。
/// 
/// 主な担当機能：
/// 1. HPの増減と死亡判定、HUDへの通知
/// 2. 被弾時のノックバックと点滅無敵時間
/// 3. アーマー×アーマー同名特化シナジー：
///    ・常時スーパーアーマー（どんな被弾でも一切ノックバックしない！）
///    ・被ダメージ25%軽減（切り捨て計算で確実に小ダメージも軽減！）
/// 4. ジャスト見切り判定（justEvadeTimer）
/// =========================================================================================
/// </summary>
public class PlayerHealth : MonoBehaviour
{
    [Header("HP設定")]
    [SerializeField] private int maxHp = 10;
    [SerializeField] private float invincibleDuration = 1.5f;
    [SerializeField] private float damageReduction = 0.5f;
    [SerializeField] private Vector2 knockbackForce = new Vector2(5f, 6f);

    private int currentHp;
    private bool isInvincible = false;
    private Vector3 spawnPosition;

    private PlayerMover mover;
    private FighterCombat fighterCombat;
    private GearManager gearManager;
    private SpriteRenderer[] allRenderers;
    private Coroutine invincibilityCoroutine;

    private float justEvadeTimer = 0f;

    public bool IsJustEvadeActive => justEvadeTimer > 0f;
    public event Action<int, int> OnHpChanged;
    public event Action OnDied;

    public int CurrentHp => currentHp;
    public int MaxHp => maxHp;
    public bool IsInvincible => isInvincible;
    public bool IsContactDamageImmune { get; set; } = false;
    public bool IsSuperArmor { get; set; } = false;

    // コンポーネントの初期化とHPの初期値設定
    void Awake()
    {
        mover = GetComponent<PlayerMover>();
        fighterCombat = GetComponentInChildren<FighterCombat>();
        gearManager = GetComponent<GearManager>();
        allRenderers = GetComponentsInChildren<SpriteRenderer>();
        currentHp = maxHp;
    }

    // 開始位置の記録と初期HPの通知
    void Start()
    {
        spawnPosition = transform.position;
        OnHpChanged?.Invoke(currentHp, maxHp);
    }

    // 見切りタイマーの毎フレーム減算
    void Update()
    {
        if (justEvadeTimer > 0f)
        {
            justEvadeTimer -= Time.deltaTime;
        }
    }

    // ステップ開始時に指定時間だけ見切り受付を開始する
    public void TriggerJustEvadeWindow(float duration = 0.18f)
    {
        justEvadeTimer = duration;
    }

    // ダッシュ攻撃やステップ終了時に見切り受付を終了する
    public void CancelJustEvadeWindow()
    {
        justEvadeTimer = 0f;
    }

    // 敵の弾に当たった際に見切り成否を判定して処理する
    public void HandleIncomingBullet(EnemyBullet bullet, int damage, Vector2 hitPos)
    {
        if (IsJustEvadeActive)
        {
            Transform target = bullet.ShooterTransform != null ? bullet.ShooterTransform : bullet.transform;
            Destroy(bullet.gameObject);

            if (fighterCombat == null) fighterCombat = GetComponentInChildren<FighterCombat>();
            if (fighterCombat != null) fighterCombat.TriggerJustEvadeSuccess(target);

            justEvadeTimer = 0f;
            return;
        }

        TakeDamage(damage, hitPos);
        Destroy(bullet.gameObject);
    }

    // 被弾ダメージの計算、アーマー軽減、無敵時間および死亡処理を行う
    public void TakeDamage(int damage, Vector2 hitSourcePos, bool isContactDamage = false)
    {
        if (isContactDamage && IsContactDamageImmune) return;

        if (IsJustEvadeActive)
        {
            Transform target = FindNearestEnemy();

            if (fighterCombat == null) fighterCombat = GetComponentInChildren<FighterCombat>();
            if (fighterCombat != null) fighterCombat.TriggerJustEvadeSuccess(target);

            justEvadeTimer = 0f;
            return;
        }

        if (isInvincible || currentHp <= 0) return;

        // アーマー×アーマー同名特化なら、被ダメージを25%軽減（切り捨てで確実にカット、最低1ダメージ）
        if (gearManager != null && gearManager.IsSynergy(GearType.Armor, GearType.Armor))
        {
            damage = Mathf.Max(1, Mathf.FloorToInt(damage * damageReduction));
        }

        currentHp -= damage;
        currentHp = Mathf.Max(0, currentHp);
        GameSessionData.DamageTaken += damage;
        OnHpChanged?.Invoke(currentHp, maxHp);

        HitStopManager.Play(0.06f);

        if (currentHp <= 0)
        {
            Die();
            return;
        }

        // アーマー×アーマー時は常時スーパーアーマー
        bool hasSuperArmor = IsSuperArmor || (gearManager != null && gearManager.IsSynergy(GearType.Armor, GearType.Armor));

        if (mover != null && !hasSuperArmor)
        {
            float knockDir = (transform.position.x > hitSourcePos.x) ? 1f : -1f;
            Vector2 force = new Vector2(knockDir * knockbackForce.x, knockbackForce.y);
            mover.ApplyKnockback(force, 0.2f);
        }

        TriggerInvincible(invincibleDuration);
    }

    public void TakeDamage(int damage, Vector2 hitSourcePos) => TakeDamage(damage, hitSourcePos, false);

    // 距離計算により現在地から最も近い敵オブジェクトを特定する
    private Transform FindNearestEnemy()
    {
        Transform nearest = null;
        float minDistance = float.MaxValue;
        Vector3 myPos = transform.position;

        var enemies = FindObjectsByType<DummyEnemy>(FindObjectsSortMode.None);
        foreach (var e in enemies)
        {
            float dist = Vector3.Distance(myPos, e.transform.position);
            if (dist < minDistance)
            {
                minDistance = dist;
                nearest = e.transform;
            }
        }

        var boss = FindFirstObjectByType<SimpleBoss>();
        if (boss != null)
        {
            float dist = Vector3.Distance(myPos, boss.transform.position);
            if (dist < minDistance)
            {
                minDistance = dist;
                nearest = boss.transform;
            }
        }

        return nearest;
    }

    // 指定時間だけ被弾無敵の点滅を開始する
    public void TriggerInvincible(float duration)
    {
        if (invincibilityCoroutine != null) StopCoroutine(invincibilityCoroutine);
        invincibilityCoroutine = StartCoroutine(InvincibilityRoutine(duration));
    }

    // スプライトを一定間隔で半透明点滅させる無敵コルーチン
    private IEnumerator InvincibilityRoutine(float duration)
    {
        isInvincible = true;

        float timer = 0f;
        float blinkInterval = 0.08f;
        bool isVisible = true;

        while (timer < duration)
        {
            isVisible = !isVisible;
            SetRenderersAlpha(isVisible ? 1f : 0.3f);
            yield return new WaitForSeconds(blinkInterval);
            timer += blinkInterval;
        }

        SetRenderersAlpha(1f);
        isInvincible = false;
        invincibilityCoroutine = null;
    }

    // 全てのスプライトレンダラーの透明度を一括変更する
    private void SetRenderersAlpha(float alpha)
    {
        if (allRenderers == null) return;
        foreach (var sr in allRenderers)
        {
            if (sr != null)
            {
                Color c = sr.color;
                sr.color = new Color(c.r, c.g, c.b, alpha);
            }
        }
    }

    // 死亡演出を実行し初期位置へ全回復リスポーンする
    private void Die()
    {
        OnDied?.Invoke();

        transform.DOScale(Vector3.zero, 0.2f).OnComplete(() =>
        {
            transform.position = spawnPosition;
            currentHp = maxHp;
            transform.localScale = Vector3.one;
            OnHpChanged?.Invoke(currentHp, maxHp);
            TriggerInvincible(invincibleDuration);
        });
    }
}