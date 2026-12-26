using UnityEngine;
using DG.Tweening;

[System.Serializable]
public class AttackActionData
{
    [Tooltip("敵に与えるダメージ")]
    public int damage = 1;
    [Tooltip("技全体の拘束時間（秒）")]
    public float actionDuration = 0.25f;
    [Tooltip("足を止める硬直にするか")]
    public bool lockMovement = false;
}

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// バランスギアのメイン武器「セイバー（剣）」の固有アクションを統括するクラス。
/// MeleeCombatBaseを継承し、コンボ・チャージ斬り・衝撃波・空中回転斬り・
/// ミラージュスラッシュ・サブファイター高速3段（一閃斬り）の固有挙動のみに特化。
/// =========================================================================================
/// </summary>
public class SwordCombat : MeleeCombatBase
{
    [Header("当たり判定パーツ")]
    [SerializeField] private AttackHitbox hitbox;

    [Header("【通常3段コンボ調整】ダメージ / 後隙時間")]
    [SerializeField] private AttackActionData slash1 = new AttackActionData { damage = 1, actionDuration = 0.22f, lockMovement = false };
    [SerializeField] private AttackActionData slash2 = new AttackActionData { damage = 1, actionDuration = 0.22f, lockMovement = false };
    [SerializeField] private AttackActionData slash3 = new AttackActionData { damage = 2, actionDuration = 0.45f, lockMovement = true };

    [Header("【チャージ技調整】")]
    [SerializeField] private AttackActionData semiCharge = new AttackActionData { damage = 2, actionDuration = 0.25f, lockMovement = false };
    [SerializeField] private AttackActionData fullCharge = new AttackActionData { damage = 4, actionDuration = 0.45f, lockMovement = true };
    [SerializeField] private AttackActionData strongCharge = new AttackActionData { damage = 6, actionDuration = 0.55f, lockMovement = true };

    [Header("ミラージュ・スラッシュ設定")]
    [SerializeField] private string mirageSlashAnimName = "Sword_MirageSlash";
    [SerializeField] private int mirageSlashDamage = 3;
    [SerializeField] private float mirageSlashDuration = 0.25f;

    [Header("Lv3衝撃波プレハブ")]
    [SerializeField] private GameObject groundWavePrefab;

    [Header("サブバランス専用：空中回転斬り設定")]
    [SerializeField] private string airSpinAnimName = "Sword_AirSpin";
    [SerializeField] private int airSpinDamage = 2;
    [SerializeField] private float airSpinDuration = 0.28f;
    [SerializeField] private float airSpinScaleMultiplier = 1.9f;

    [Header("サブファイター専用：高速3段コンボ設定")]
    [SerializeField] private string fighterSlash1AnimName = "Sword_FighterSlash1";
    [SerializeField] private AttackActionData fighterSlash1 = new AttackActionData { damage = 1, actionDuration = 0.28f, lockMovement = false };
    [SerializeField] private string fighterSlash2AnimName = "Sword_FighterSlash2";
    [SerializeField] private AttackActionData fighterSlash2 = new AttackActionData { damage = 1, actionDuration = 0.28f, lockMovement = false };
    [SerializeField] private string fighterSlash3AnimName = "Sword_FighterSlash3";
    [SerializeField] private AttackActionData fighterSlash3 = new AttackActionData { damage = 3, actionDuration = 0.24f, lockMovement = true };
    [SerializeField] private float issenDistance = 4.5f;
    [SerializeField] private float issenMoveDuration = 0.08f;
    [SerializeField] private float issenPostDelay = 0.14f;
    [SerializeField] private LayerMask groundLayer;

    [Header("斬撃残像設定")]
    [SerializeField] private bool enableSwingTrail = true;
    [SerializeField] private Color swingTrailColor = new Color(0.3f, 0.85f, 1f);
    [SerializeField] private float swingTrailDuration = 0.12f;
    [SerializeField][Range(0f, 1f)] private float swingTrailAlpha = 0.35f;
    [SerializeField] private float swingTrailEndScale = 0.85f;
    [SerializeField] private Material swingTrailMaterial;

    private Vector3 originalHitboxPos;
    private Vector3 originalHitboxScale = Vector3.one;
    private SpriteRenderer swordSr;
    private Color originalSwordColor = Color.white;

    private bool isMirageSlashing = false;
    private float mirageSlashTimer = 0f;

    private bool isIssenMoving = false;
    private bool isIssenContactImmune = false;
    private Tween issenTween;
    private bool hasLastTrailSample = false;
    private Vector3 lastTrailPos;
    private float lastTrailAngleZ;

    public override bool IsAttacking => isAttacking || isMirageSlashing;
    public bool IsIssenMoving => isIssenMoving;
    protected override int MaxComboStep => 3;
    protected override float ComboChainDelay => 0.1f;
    protected override bool IsInSpecialPhase => isMirageSlashing;

    // 剣固有のパーツ参照・初期スケール・カラー取得
    protected override void OnAwake()
    {
        if (groundLayer == 0) groundLayer = LayerMask.GetMask("Ground");

        if (hitbox == null) hitbox = GetComponentInChildren<AttackHitbox>();
        if (hitbox != null)
        {
            originalHitboxScale = hitbox.transform.localScale;
            originalHitboxPos = hitbox.transform.localPosition;
        }

        swordSr = GetComponent<SpriteRenderer>();
        if (swordSr != null) originalSwordColor = swordSr.color;
    }

    // 無効化時に一閃斬りと残像履歴を安全終了
    protected override void OnCustomDisable()
    {
        hasLastTrailSample = false;
        EndIssenMotion();
    }

    // アニメーション反映後の最新剣位置・角度・反転状態から斬撃軌跡の残像を発生させる
    void LateUpdate()
    {
        if (PauseManager.IsPaused || GearManager.IsQuickSwapOpen) return;

        if (!enableSwingTrail || !IsAttacking || swordSr == null || swordSr.sprite == null)
        {
            hasLastTrailSample = false;
            return;
        }

        Vector3 currentPos = transform.position;
        float currentAngleZ = transform.eulerAngles.z;

        if (hasLastTrailSample)
        {
            Material mat = (swingTrailMaterial != null) ? swingTrailMaterial : swordSr.sharedMaterial;
            BulletGhost.EmitSwingTrail(
                lastTrailPos,
                lastTrailAngleZ,
                currentPos,
                currentAngleZ,
                transform.lossyScale,
                swordSr.sprite,
                swingTrailColor,
                mat,
                swordSr.sortingLayerID,
                swordSr.sortingOrder - 1,
                swingTrailDuration,
                swingTrailAlpha,
                swingTrailEndScale,
                flipX: swordSr.flipX,
                flipY: swordSr.flipY);
        }

        lastTrailPos = currentPos;
        lastTrailAngleZ = currentAngleZ;
        hasLastTrailSample = true;
    }

    // ミラージュスラッシュのタイマー進行
    protected override bool OnUpdateActiveAttack()
    {
        if (isMirageSlashing)
        {
            mirageSlashTimer -= Time.deltaTime;
            if (mirageSlashTimer <= 0f)
            {
                FinishMirageSlash();
            }
        }
        return false;
    }

    // ミラージュ・スラッシュの発動
    public void PerformMirageSlash()
    {
        CancelAttack(resetCharge: false);

        isMirageSlashing = true;
        mirageSlashTimer = mirageSlashDuration;

        PlayAnimOrFallback(mirageSlashAnimName, "Sword_Slash1");
        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.SwordMirage);

        if (hitbox != null)
        {
            hitbox.transform.localScale = originalHitboxScale * 1.3f;
            hitbox.SetDamage(mirageSlashDamage);
            hitbox.SetHitStopDuration(hitbox.DefaultHitStopDuration);
            hitbox.SetCanCutBullets(true);
            hitbox.SetAttackProperty(AttackProperty.Normal);
            hitbox.SetHitEffect(EffectType.SwordSlash, 0f, 12f);
        }
    }

    // ミラージュ・スラッシュの終了
    public void FinishMirageSlash()
    {
        if (!isMirageSlashing) return;

        isMirageSlashing = false;
        mirageSlashTimer = 0f;

        if (hitbox != null)
        {
            hitbox.transform.localScale = originalHitboxScale;
            hitbox.SetCanCutBullets(false);
            hitbox.Deactivate();
        }

        if (anim != null) anim.Play("Sword_Idle", 0, 0f);
    }

    // サブバランス専用：360°空中回転斬り
    protected override void PerformAirSpecial()
    {
        isAttacking = true;
        actionTimer = 0f;
        currentActionDuration = airSpinDuration;
        hasBufferedNextAttack = false;

        FaceAwayFromWallIfSliding();
        PlayAnimOrFallback(airSpinAnimName, "Sword_Slash2");
        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.SwordAirSpin);

        if (hitbox != null)
        {
            float diagAngle = (mover != null && mover.FacingDirection < 0) ? 135f : 45f;
            hitbox.SetDamage(airSpinDamage);
            hitbox.SetHitStopDuration(0f);
            hitbox.SetCanCutBullets(true);
            hitbox.SetAttackProperty(AttackProperty.Normal);
            hitbox.SetHitEffect(EffectType.SwordSlash, diagAngle, 12f);
            hitbox.Activate();
        }
    }

    // コンボの次の段を実行（サブファイター時は高速専用3段コンボへ分岐）
    protected override void PerformNextComboStep()
    {
        comboStep++;
        if (comboStep > 3) comboStep = 1;

        FaceAwayFromWallIfSliding();

        if (gearManager != null && gearManager.IsSubFighter)
        {
            ExecuteSubFighterComboStep();
            return;
        }

        AttackActionData data = comboStep switch
        {
            1 => slash1,
            2 => slash2,
            3 => slash3,
            _ => slash1
        };

        isAttacking = true;
        actionTimer = 0f;
        currentActionDuration = data.actionDuration;
        hasBufferedNextAttack = false;

        if (anim != null) anim.Play($"Sword_Slash{comboStep}", 0, 0f);
        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.PlaySE(comboStep == 3 ? SoundType.SwordFinisher : SoundType.SwordSlash);
        }

        if (hitbox != null)
        {
            hitbox.SetCanCutBullets(false);
            hitbox.SetDamage(data.damage);
            hitbox.SetHitStopDuration(comboStep == 3 ? hitbox.DefaultHitStopDuration : 0f);
            hitbox.SetIgnoreInvincible(comboStep == 3);
            hitbox.SetCustomInvincibleTime(comboStep == 3 ? -1f : 0.05f);
            hitbox.SetAttackProperty(comboStep == 3 ? AttackProperty.GuardBreak : AttackProperty.Normal);
            float slashAngle = (comboStep == 1) ? 0f : 90f;
            hitbox.SetHitEffect(EffectType.SwordSlash, slashAngle, 12f);
        }

        if (data.lockMovement && mover != null)
        {
            mover.ApplyRecovery(data.actionDuration);
        }

        PlayGroundedStepPunch(1f, 0.1f);
    }

    // サブファイター専用：突き刺し引き抜き(2hit) → V字斬り(2hit) → 一閃斬り(1hit)
    private void ExecuteSubFighterComboStep()
    {
        if (comboStep == 3)
        {
            StartIssenSlash();
            return;
        }

        AttackActionData data = (comboStep == 1) ? fighterSlash1 : fighterSlash2;
        string targetAnim = (comboStep == 1) ? fighterSlash1AnimName : fighterSlash2AnimName;

        isAttacking = true;
        actionTimer = 0f;
        currentActionDuration = data.actionDuration;
        hasBufferedNextAttack = false;

        PlayAnimOrFallback(targetAnim, $"Sword_Slash{comboStep}");
        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.SwordSlash);

        if (hitbox != null)
        {
            hitbox.SetCanCutBullets(false);
            hitbox.SetDamage(data.damage);
            hitbox.SetHitStopDuration(0f);
            hitbox.SetIgnoreInvincible(false);
            hitbox.SetCustomInvincibleTime(0.05f);
            hitbox.SetAttackProperty(AttackProperty.Normal);

            float slashAngle = (comboStep == 1) ? 0f : ((mover != null && mover.FacingDirection < 0) ? 135f : 45f);
            hitbox.SetHitEffect(EffectType.SwordSlash, slashAngle, 10f);
        }

        if (data.lockMovement && mover != null)
        {
            mover.ApplyRecovery(data.actionDuration);
        }

        PlayGroundedStepPunch(1.2f, 0.08f);
    }

    // サブファイター3段目〆：一瞬で一定距離をすり抜ける一閃斬り
    private void StartIssenSlash()
    {
        isAttacking = true;
        actionTimer = 0f;
        currentActionDuration = issenMoveDuration + issenPostDelay;
        hasBufferedNextAttack = false;

        PlayAnimOrFallback(fighterSlash3AnimName, "Sword_Slash3");
        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.SwordIssen);

        if (hitbox != null)
        {
            hitbox.SetCanCutBullets(true);
            hitbox.SetDamage(fighterSlash3.damage);
            hitbox.SetHitStopDuration(hitbox.DefaultHitStopDuration);
            hitbox.SetIgnoreInvincible(true);
            hitbox.SetCustomInvincibleTime(-1f);
            hitbox.SetAttackProperty(AttackProperty.GuardBreak);
            hitbox.SetHitEffect(EffectType.SwordSlash, 0f, 8f);
            hitbox.Activate();
        }

        if (mover == null) return;

        float dir = mover.FacingDirection;
        Transform playerRoot = mover.transform;
        Collider2D playerCol = mover.GetComponent<Collider2D>();

        // 壁にめり込まない安全な移動距離をBoxCastで算出
        float actualDist = issenDistance;
        if (playerCol != null)
        {
            Bounds b = playerCol.bounds;
            Vector2 castSize = new Vector2(b.size.x * 0.9f, b.size.y * 0.7f);
            RaycastHit2D wallHit = Physics2D.BoxCast(b.center, castSize, 0f, Vector2.right * dir, issenDistance, groundLayer);
            if (wallHit.collider != null)
            {
                actualDist = Mathf.Max(0f, wallHit.distance - 0.05f);
            }
        }

        isIssenMoving = true;
        isIssenContactImmune = true;
        if (playerHealth != null) playerHealth.IsContactDamageImmune = true;

        mover.BeginCustomPhysics(true, true, true, true, Vector2.zero);
        mover.ApplyRecovery(currentActionDuration);

        float targetX = playerRoot.position.x + dir * actualDist;
        issenTween?.Kill();
        issenTween = playerRoot.DOMoveX(targetX, issenMoveDuration)
            .SetEase(Ease.OutQuad)
            .OnComplete(() =>
            {
                EndIssenMotion();
                if (hitbox != null) hitbox.Deactivate();
            });
    }

    // 一閃斬りの移動・接触無効・重力停止の解除
    private void EndIssenMotion()
    {
        issenTween?.Kill();
        issenTween = null;
        isIssenMoving = false;

        if (isIssenContactImmune)
        {
            isIssenContactImmune = false;
            if (playerHealth != null) playerHealth.IsContactDamageImmune = false;
        }

        if (mover != null && mover.IsCustomPhysicsActive)
        {
            mover.EndCustomPhysics(false, false);
        }
    }

    // チャージ攻撃の解放
    protected override void ReleaseChargeAttack(int levelOverride = -1)
    {
        int useLevel = (levelOverride >= 0) ? levelOverride : currentChargeLevel;
        comboStep = 0;
        hasBufferedNextAttack = false;
        float dir = mover != null ? mover.FacingDirection : 1f;

        AttackActionData data = useLevel switch
        {
            1 => semiCharge,
            2 => fullCharge,
            3 => strongCharge,
            _ => semiCharge
        };

        isAttacking = true;
        actionTimer = 0f;
        currentActionDuration = data.actionDuration;

        Vector3 scale = originalHitboxScale;

        switch (useLevel)
        {
            case 1:
                if (anim != null) anim.Play("Sword_Slash2", 0, 0f);
                if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.SwordChargeLv1);
                scale = originalHitboxScale;
                break;

            case 2:
                if (anim != null) anim.Play("Sword_Slash3", 0, 0f);
                if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.SwordChargeLv2);
                scale = originalHitboxScale * 1.8f;
                break;

            case 3:
                if (anim != null) anim.Play("Sword_Slash3", 0, 0f);
                if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.SwordChargeWave);
                scale = originalHitboxScale * 2.2f;

                if (groundWavePrefab != null)
                {
                    Vector3 spawnPos = transform.position + new Vector3(dir * 0.5f, -0.3f, 0f);
                    GameObject waveObj = Instantiate(groundWavePrefab, spawnPos, Quaternion.identity);
                    var wave = waveObj.GetComponent<GroundWave>();
                    if (wave != null) wave.Launch(dir);
                }
                break;
        }

        if (hitbox != null)
        {
            hitbox.transform.localScale = scale;
            hitbox.SetDamage(data.damage);
            hitbox.SetHitStopDuration(hitbox.DefaultHitStopDuration);
            hitbox.SetCanCutBullets(true);
            hitbox.SetIgnoreInvincible(true);
            hitbox.SetCustomInvincibleTime(-1f);
            hitbox.SetAttackProperty(AttackProperty.GuardBreak);
            hitbox.SetHitEffect(EffectType.SwordSlash, 90f, 12f);
        }

        if (data.lockMovement && mover != null)
        {
            mover.ApplyRecovery(data.actionDuration);
        }

        PlayGroundedStepPunch(1.5f, 0.12f);
    }

    // 剣固有の待機復帰処理
    protected override void OnReturnToIdle()
    {
        hasLastTrailSample = false;
        EndIssenMotion();

        if (hitbox != null)
        {
            hitbox.transform.localPosition = originalHitboxPos;
            hitbox.transform.localScale = originalHitboxScale;
            hitbox.SetHitStopDuration(hitbox.DefaultHitStopDuration);
            hitbox.SetCanCutBullets(false);
            hitbox.SetIgnoreInvincible(false);
            hitbox.SetCustomInvincibleTime(-1f);
            hitbox.SetAttackProperty(AttackProperty.Normal);
            hitbox.Deactivate();
        }

        if (anim != null) anim.Play("Sword_Idle", 0, 0f);
    }

    // 攻撃中断時の一閃・ミラージュ終了
    protected override void OnCancelAttack()
    {
        EndIssenMotion();
        FinishMirageSlash();
    }

    // 刀身のチャージ発光色更新
    protected override void UpdateGlowColor()
    {
        ApplyStandardGlowColor(swordSr, originalSwordColor);
    }

    // 刀身カラーのリセット
    protected override void OnResetChargeVisual()
    {
        if (swordSr != null)
        {
            swordSr.DOKill();
            swordSr.color = originalSwordColor;
        }
    }
}