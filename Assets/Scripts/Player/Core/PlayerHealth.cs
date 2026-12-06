using System;
using System.Collections;
using UnityEngine;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// プレイヤーのHP管理・被弾リアクション・無敵時間・リスポーン・ジャスト見切りを統括するクラス。
/// 
/// 主な担当機能：
/// 1. HPの増減と死亡判定、HUDへの通知
/// 2. 被弾時のノックバックと点滅無敵時間
/// 3. スーパーアーマーの統合判定（HasSuperArmor）：
///    ・アーマー×アーマー：常時スーパーアーマー
///    ・バランス×アーマー：移動時スーパーアーマー（地上歩行・ダッシュ中・空中左右入力中）
///    ・ファイター×アーマー：全攻撃モーション中スーパーアーマー（メイン格闘・チャージ技・ダッシュ攻撃・サブ攻撃）
/// 4. 無敵解除時の重なり即時検知（CheckOverlappingDamage）：
///    ・敵の体内に留まって棒立ちしていても、無敵が切れた瞬間に確実に連続ダメージを受ける
/// 5. アーマー×アーマー時の被ダメージ軽減
/// 6. ジャスト見切り判定（justEvadeTimer）
/// =========================================================================================
/// </summary>
public class PlayerHealth : MonoBehaviour
{
    [Header("HP設定")]
    [SerializeField] private int maxHp = 10;
    [SerializeField] private float invincibleDuration = 1.5f;
    [SerializeField] private float damageReduction = 0.5f;
    [SerializeField] private Vector2 knockbackForce = new Vector2(5f, 6f);

    [Header("被弾やられ画像設定")]
    [SerializeField] private Sprite damagedSprite;
    [SerializeField] private float damagedSpriteDuration = 0.2f;

    private int currentHp;
    private bool isInvincible = false;
    private Vector3 spawnPosition;

    private PlayerMover mover;
    private FighterCombat fighterCombat;
    private FighterCounter fighterCounter;
    private FighterSubWeapon fighterSubWeapon;
    private GearManager gearManager;
    private IPlayerInput playerInput;
    private SpriteRenderer[] allRenderers;
    private SpriteRenderer bodySr;
    private Sprite normalSprite;
    private Coroutine invincibilityCoroutine;
    private Coroutine damagedSpriteCoroutine;

    private float justEvadeTimer = 0f;
    private float actionInvincibleTimer = 0f;
    private bool isContinuousActionInvincible = false;

    public bool IsJustEvadeActive => justEvadeTimer > 0f;
    public bool IsActionInvincible => actionInvincibleTimer > 0f || isContinuousActionInvincible;
    public event Action<int, int> OnHpChanged;
    public event Action OnDied;

    public int CurrentHp => currentHp;
    public int MaxHp => maxHp;
    public bool IsInvincible => isInvincible;
    public bool IsContactDamageImmune { get; set; } = false;
    public bool IsSuperArmor { get; set; } = false;

    // コンポーネント参照の取得とHP初期値の設定
    void Awake()
    {
        mover = GetComponent<PlayerMover>();
        fighterCombat = GetComponentInChildren<FighterCombat>(true);
        fighterCounter = GetComponentInChildren<FighterCounter>(true);
        fighterSubWeapon = GetComponentInChildren<FighterSubWeapon>(true);
        gearManager = GetComponent<GearManager>();
        playerInput = GetComponent<IPlayerInput>();
        allRenderers = GetComponentsInChildren<SpriteRenderer>();
        bodySr = GetComponent<SpriteRenderer>();
        if (bodySr != null) normalSprite = bodySr.sprite;
        currentHp = maxHp;
    }

    // スポーン位置の記録（チェックポイント通過済みならそこへ配置）と初期HP通知
    void Start()
    {
        if (GameSessionData.HasCheckpoint)
        {
            transform.position = GameSessionData.CheckpointPosition;
        }
        spawnPosition = transform.position;
        OnHpChanged?.Invoke(currentHp, maxHp);
    }

    // 見切りタイマーおよび技無敵タイマーの減算
    void Update()
    {
        if (justEvadeTimer > 0f)
        {
            justEvadeTimer -= Time.deltaTime;
        }
        if (actionInvincibleTimer > 0f)
        {
            actionInvincibleTimer -= Time.deltaTime;
        }
    }

    // ステップ開始時の見切り受付開始
    public void TriggerJustEvadeWindow(float duration = 0.18f)
    {
        justEvadeTimer = duration;
    }

    // 見切り受付の中断
    public void CancelJustEvadeWindow()
    {
        justEvadeTimer = 0f;
    }

    // 技の発生中など、点滅なしの完全無敵を開始
    public void TriggerActionInvincible(float duration)
    {
        actionInvincibleTimer = Mathf.Max(actionInvincibleTimer, duration);
    }

    // 動作中継続する技無敵のON/OFF設定
    public void SetContinuousActionInvincible(bool active)
    {
        isContinuousActionInvincible = active;
    }

    // 技無敵の即時解除
    public void CancelActionInvincible()
    {
        actionInvincibleTimer = 0f;
        isContinuousActionInvincible = false;
    }

    // 敵弾命中時の見切り・技無敵判定
    public void HandleIncomingBullet(EnemyBullet bullet, int damage, Vector2 hitPos)
    {
        if (IsJustEvadeActive)
        {
            Transform target = bullet.ShooterTransform != null ? bullet.ShooterTransform : bullet.transform;
            Destroy(bullet.gameObject);

            if (fighterCounter == null) fighterCounter = GetComponentInChildren<FighterCounter>(true);
            if (fighterCounter != null) fighterCounter.TriggerJustEvadeSuccess(target);

            justEvadeTimer = 0f;
            return;
        }

        if (IsActionInvincible) return;

        TakeDamage(damage, hitPos);
        Destroy(bullet.gameObject);
    }

    // 被弾ダメージの計算とノックバック・無敵付与
    public void TakeDamage(int damage, Vector2 hitSourcePos, bool isContactDamage = false, bool allowJustEvade = true)
    {
        if (isContactDamage && IsContactDamageImmune) return;

        if (allowJustEvade && IsJustEvadeActive)
        {
            Transform target = FindNearestEnemy();

            if (fighterCounter == null) fighterCounter = GetComponentInChildren<FighterCounter>(true);
            if (fighterCounter != null) fighterCounter.TriggerJustEvadeSuccess(target);

            justEvadeTimer = 0f;
            return;
        }

        if (isInvincible || IsActionInvincible || currentHp <= 0) return;

        // アーマー×アーマー時は被ダメージを軽減
        if (gearManager != null && gearManager.IsSynergy(GearType.Armor, GearType.Armor))
        {
            damage = Mathf.Max(1, Mathf.FloorToInt(damage * damageReduction));
        }

        currentHp -= damage;
        currentHp = Mathf.Max(0, currentHp);
        GameSessionData.DamageTaken += damage;
        OnHpChanged?.Invoke(currentHp, maxHp);

        HitStopManager.Play(0.06f);
        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.PlayerDamage);

        if (currentHp <= 0)
        {
            Die();
            return;
        }

        // スーパーアーマー判定（SA適用時はノックバックを無効化）
        bool hasSuperArmor = HasSuperArmor();

        if (mover != null && !hasSuperArmor)
        {
            float knockDir = (transform.position.x > hitSourcePos.x) ? 1f : -1f;
            Vector2 force = new Vector2(knockDir * knockbackForce.x, knockbackForce.y);
            mover.ApplyKnockback(force, 0.2f);
            TriggerDamagedSprite();
        }

        TriggerInvincible(invincibleDuration);
    }

    public void TakeDamage(int damage, Vector2 hitSourcePos) => TakeDamage(damage, hitSourcePos, false);

    // スーパーアーマー状態の総合判定
    private bool HasSuperArmor()
    {
        if (IsSuperArmor) return true;
        if (gearManager == null) return false;

        // 1. アーマー×アーマー：常時スーパーアーマー
        if (gearManager.IsSynergy(GearType.Armor, GearType.Armor))
        {
            return true;
        }

        // 2. バランス×アーマー：移動時スーパーアーマー（歩行・ダッシュ・空中左右移動中）
        if (gearManager.IsSynergy(GearType.Balance, GearType.Armor))
        {
            bool isMovingInput = (playerInput != null && Mathf.Abs(playerInput.MoveInput) > 0.1f);
            bool isDashing = (mover != null && mover.IsDashing);
            if (isMovingInput || isDashing)
            {
                return true;
            }
        }

        // 3. ファイター×アーマー：全攻撃モーション中スーパーアーマー
        if (gearManager.IsSynergy(GearType.Fighter, GearType.Armor))
        {
            if (fighterCombat != null && fighterCombat.IsAttacking) return true;
            if (fighterSubWeapon != null && fighterSubWeapon.IsAttacking) return true;
        }

        return false;
    }

    // 距離計算により現在地から最も近い敵オブジェクト（EnemyBase継承すべて）を特定
    private Transform FindNearestEnemy()
    {
        Transform nearest = null;
        float minDistance = float.MaxValue;
        Vector3 myPos = transform.position;

        var enemies = FindObjectsByType<EnemyBase>();
        foreach (var e in enemies)
        {
            if (e.CurrentHp <= 0) continue;
            float dist = Vector3.Distance(myPos, e.transform.position);
            if (dist < minDistance)
            {
                minDistance = dist;
                nearest = e.transform;
            }
        }

        return nearest;
    }

    // 指定時間の無敵点滅を開始
    public void TriggerInvincible(float duration)
    {
        if (invincibilityCoroutine != null) StopCoroutine(invincibilityCoroutine);
        invincibilityCoroutine = StartCoroutine(InvincibilityRoutine(duration));
    }

    // スプライト点滅コルーチン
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

        // 無敵解除の瞬間に敵のコライダー内部へ留まっていれば即座に接触ダメージを再判定
        CheckOverlappingDamage();
    }

    // 無敵解除時の重なり即時検知（EnemyBase継承すべてに対応）
    private void CheckOverlappingDamage()
    {
        if (isInvincible || currentHp <= 0) return;

        Collider2D myCol = GetComponent<Collider2D>();
        if (myCol == null) return;

        ContactFilter2D filter = new ContactFilter2D();
        filter.useTriggers = true;
        filter.useLayerMask = false;

        Collider2D[] results = new Collider2D[8];
        int count = myCol.Overlap(filter, results);

        for (int i = 0; i < count; i++)
        {
            if (results[i] == null) continue;

            var enemy = results[i].GetComponent<EnemyBase>();
            if (enemy != null && enemy.CurrentHp > 0)
            {
                TakeDamage(enemy.ContactDamage, enemy.transform.position, isContactDamage: true);
                break;
            }
        }
    }

    // レンダラーの透明度一括変更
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

    // ノックバック中のみ一時的にやられ画像へ切り替え
    private void TriggerDamagedSprite()
    {
        if (bodySr == null || damagedSprite == null) return;

        if (damagedSpriteCoroutine != null) StopCoroutine(damagedSpriteCoroutine);
        damagedSpriteCoroutine = StartCoroutine(DamagedSpriteRoutine());
    }

    // 指定時間経過後に通常の顔スプライトへ戻すコルーチン
    private IEnumerator DamagedSpriteRoutine()
    {
        bodySr.sprite = damagedSprite;
        yield return new WaitForSeconds(damagedSpriteDuration);
        RestoreNormalSprite();
        damagedSpriteCoroutine = null;
    }

    // 通常画像への即時復元
    private void RestoreNormalSprite()
    {
        if (bodySr != null && normalSprite != null)
        {
            bodySr.sprite = normalSprite;
        }
    }

    // 死亡演出とリスポーン
    private void Die()
    {
        if (damagedSpriteCoroutine != null)
        {
            StopCoroutine(damagedSpriteCoroutine);
            damagedSpriteCoroutine = null;
        }
        RestoreNormalSprite();

        OnDied?.Invoke();
    }

    // HPを全回復してHUDへ通知（E缶使用時など）
    public void HealFull()
    {
        if (currentHp <= 0) return;
        currentHp = maxHp;
        OnHpChanged?.Invoke(currentHp, maxHp);
    }
}