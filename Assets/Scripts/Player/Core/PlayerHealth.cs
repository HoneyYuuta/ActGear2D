using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// プレイヤーのHP管理・回復・被弾リアクション・無敵時間・即死・死亡演出開始・
/// ジャスト見切りを統括するクラス。
/// 
/// 主な担当機能：
/// 1. HPの増減（通常回復・割合回復・全回復）とHUDへの通知
/// 2. 被弾時のノックバック・やられ画像・点滅無敵時間・無敵解除時の重なり再判定
/// 3. スーパーアーマーの統合判定およびアーマー×アーマー被ダメ軽減
/// 4. 死亡時（HP0または落下即死）の操作・物理・見た目停止と爆発演出トリガー
/// 5. ジャスト見切り判定とアクション無敵管理
/// =========================================================================================
/// </summary>
public class PlayerHealth : MonoBehaviour
{
    [Header("HP設定")]
    [SerializeField] private int maxHp = 32;
    [SerializeField] private float invincibleDuration = 1.5f;
    [SerializeField] private float damageReduction = 0.5f;
    [SerializeField] private Vector2 knockbackForce = new Vector2(5f, 6f);

    [Header("被弾やられ画像設定")]
    [SerializeField] private Sprite damagedSprite;
    [SerializeField] private float damagedSpriteDuration = 0.2f;

    private int currentHp;
    private bool isInvincible = false;
    private bool isDead = false;

    private PlayerMover mover;
    private PlayerController playerController;
    private FighterCombat fighterCombat;
    private FighterCounter fighterCounter;
    private FighterSubWeapon fighterSubWeapon;
    private GearManager gearManager;
    private PlayerVisualController visualController;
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
    public bool IsDead => isDead;
    public bool IsContactDamageImmune { get; set; } = false;
    public bool IsSuperArmor { get; set; } = false;
    public bool IsShowingDamagedSprite => damagedSpriteCoroutine != null;
    public Sprite DefaultDamagedSprite => damagedSprite;

    // コンポーネント参照の取得とHP初期値の設定
    void Awake()
    {
        mover = GetComponent<PlayerMover>();
        playerController = GetComponent<PlayerController>();
        fighterCombat = GetComponentInChildren<FighterCombat>(true);
        fighterCounter = GetComponentInChildren<FighterCounter>(true);
        fighterSubWeapon = GetComponentInChildren<FighterSubWeapon>(true);
        gearManager = GetComponent<GearManager>();
        visualController = GetComponent<PlayerVisualController>();
        playerInput = GetComponent<IPlayerInput>();
        allRenderers = GetComponentsInChildren<SpriteRenderer>(true);
        bodySr = GetComponent<SpriteRenderer>();
        if (bodySr != null) normalSprite = bodySr.sprite;
        currentHp = maxHp;
    }

    // チェックポイント通過済みならそこへ配置して初期HPを通知
    void Start()
    {
        if (GameSessionData.HasCheckpoint)
        {
            transform.position = GameSessionData.CheckpointPosition;
        }
        OnHpChanged?.Invoke(currentHp, maxHp);
    }

    // 見切りタイマーおよび技無敵タイマーの減算
    void Update()
    {
        if (isDead) return;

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
        if (isDead) return;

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
        if (isDead) return;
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

    // 落下や即死ギミックによる無敵貫通の即死処理
    public void DieInstant()
    {
        if (isDead || currentHp <= 0) return;

        int lostHp = currentHp;
        currentHp = 0;
        GameSessionData.DamageTaken += lostHp;
        OnHpChanged?.Invoke(currentHp, maxHp);

        Die();
    }

    // 指定量HPを回復してHUDへ通知
    public void Heal(int amount)
    {
        if (isDead || currentHp <= 0 || amount <= 0) return;
        currentHp = Mathf.Clamp(currentHp + amount, 0, maxHp);
        OnHpChanged?.Invoke(currentHp, maxHp);
    }

    // 最大HPに対する割合（0.2 = 20%等）で回復してHUDへ通知
    public void HealPercentage(float ratio)
    {
        if (isDead || currentHp <= 0 || ratio <= 0f) return;
        int amount = Mathf.Max(1, Mathf.RoundToInt(maxHp * ratio));
        Heal(amount);
    }

    // HPを全回復してHUDへ通知（E缶・特大回復使用時）
    public void HealFull()
    {
        if (isDead || currentHp <= 0) return;
        currentHp = maxHp;
        OnHpChanged?.Invoke(currentHp, maxHp);
    }

    // スーパーアーマー状態の総合判定
    private bool HasSuperArmor()
    {
        if (IsSuperArmor) return true;
        if (gearManager == null) return false;

        if (gearManager.IsSynergy(GearType.Armor, GearType.Armor)) return true;

        if (gearManager.IsSynergy(GearType.Balance, GearType.Armor))
        {
            bool isMovingInput = (playerInput != null && Mathf.Abs(playerInput.MoveInput) > 0.1f);
            bool isDashing = (mover != null && mover.IsDashing);
            if (isMovingInput || isDashing) return true;
        }

        if (gearManager.IsSynergy(GearType.Fighter, GearType.Armor))
        {
            if (fighterCombat != null && fighterCombat.IsAttacking) return true;
            if (fighterSubWeapon != null && fighterSubWeapon.IsAttacking) return true;
        }

        return false;
    }

    // 現在地から最も近い敵オブジェクトを特定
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

        CheckOverlappingDamage();
    }

    // 無敵解除時の重なり即時検知
    private void CheckOverlappingDamage()
    {
        if (isDead || isInvincible || currentHp <= 0) return;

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

    // ノックバック中のみ一時的に現在ギアに応じたやられ画像へ切り替え
    private void TriggerDamagedSprite()
    {
        Sprite targetDamaged = (visualController != null) ? visualController.GetDamagedSprite(damagedSprite) : damagedSprite;
        if (bodySr == null || targetDamaged == null) return;

        if (damagedSpriteCoroutine != null) StopCoroutine(damagedSpriteCoroutine);
        damagedSpriteCoroutine = StartCoroutine(DamagedSpriteRoutine(targetDamaged));
    }

    // 指定時間経過後に通常の顔スプライトへ戻すコルーチン
    private IEnumerator DamagedSpriteRoutine(Sprite targetDamaged)
    {
        bodySr.sprite = targetDamaged;
        yield return new WaitForSeconds(damagedSpriteDuration);
        damagedSpriteCoroutine = null;
        RestoreNormalSprite();
    }

    // 通常画像への即時復元（現在のメインギアのスプライトを優先使用）
    private void RestoreNormalSprite()
    {
        if (bodySr == null) return;

        Sprite targetNormal = (visualController != null && visualController.CurrentNormalSprite != null)
            ? visualController.CurrentNormalSprite
            : normalSprite;

        if (targetNormal != null)
        {
            bodySr.sprite = targetNormal;
        }
    }

    // 死亡時：操作・物理・見た目を停止し爆発演出後に自動リトライへ繋ぐ
    private void Die()
    {
        if (isDead) return;
        isDead = true;

        if (invincibilityCoroutine != null) StopCoroutine(invincibilityCoroutine);
        if (damagedSpriteCoroutine != null) StopCoroutine(damagedSpriteCoroutine);
        RestoreNormalSprite();

        if (PauseManager.Instance != null) PauseManager.Instance.SetPauseLocked(true);

        // プレイヤーの操作・移動・物理・見た目をすべて停止
        if (playerController != null) playerController.enabled = false;
        if (gearManager != null) gearManager.enabled = false;

        var rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.simulated = false;
        }

        foreach (var c in GetComponentsInChildren<Collider2D>(true))
        {
            c.enabled = false;
        }
        foreach (var sr in GetComponentsInChildren<SpriteRenderer>(true))
        {
            sr.enabled = false;
        }
        foreach (var ps in GetComponentsInChildren<ParticleSystem>(true))
        {
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        if (EffectManager.Instance != null)
        {
            EffectManager.Instance.Play(EffectType.EnemyExplosion, transform.position, 1.4f);
        }
        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.StopBGM(0.2f);
            SoundManager.Instance.PlaySE(SoundType.GameOver);
        }

        OnDied?.Invoke();
    }
}