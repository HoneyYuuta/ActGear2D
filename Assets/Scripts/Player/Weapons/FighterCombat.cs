using UnityEngine;
using DG.Tweening;

public enum PunchHand
{
    Left,
    Right,
    Both
}

[System.Serializable]
public class FighterActionData
{
    public PunchHand hand = PunchHand.Right;
    public int damage = 1;
    [Tooltip("技全体の拘束時間（秒）")]
    public float actionDuration = 0.2f;
    public bool lockMovement = false;
}

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ファイターギアのメイン格闘アクション固有挙動を統括するクラス。
/// MeleeCombatBaseを継承し、5連パンチ・チャージ技（急降下/昇竜/魔神拳）・
/// ダッシュ飛び蹴り・サブ専用3段（ミニ昇竜落下）・サブバランス空中3段・
/// 闘気纏い（波動オーラ・拳拡大・円状エネルギー爆発）に特化。
/// =========================================================================================
/// </summary>
public class FighterCombat : MeleeCombatBase
{
    [Header("当たり判定パーツ（左右の拳）")]
    [SerializeField] private AttackHitbox hitboxL;
    [SerializeField] private AttackHitbox hitboxR;

    [Header("【通常5連撃調整】手 / ダメージ / 全体拘束時間")]
    [SerializeField] private FighterActionData punch1 = new FighterActionData { hand = PunchHand.Right, damage = 1, actionDuration = 0.2f, lockMovement = false };
    [SerializeField] private FighterActionData punch2 = new FighterActionData { hand = PunchHand.Left, damage = 1, actionDuration = 0.2f, lockMovement = false };
    [SerializeField] private FighterActionData punch3 = new FighterActionData { hand = PunchHand.Right, damage = 1, actionDuration = 0.2f, lockMovement = false };
    [SerializeField] private FighterActionData punch4 = new FighterActionData { hand = PunchHand.Left, damage = 1, actionDuration = 0.2f, lockMovement = false };
    [SerializeField] private FighterActionData punch5 = new FighterActionData { hand = PunchHand.Left, damage = 2, actionDuration = 0.45f, lockMovement = true };

    [Header("【チャージ技調整】")]
    [SerializeField] private FighterActionData semiCharge = new FighterActionData { hand = PunchHand.Right, damage = 2, actionDuration = 0.22f, lockMovement = false };
    [SerializeField] private FighterActionData fullCharge = new FighterActionData { hand = PunchHand.Left, damage = 4, actionDuration = 0.45f, lockMovement = false };
    [SerializeField] private FighterActionData strongCharge = new FighterActionData { hand = PunchHand.Right, damage = 6, actionDuration = 0.5f, lockMovement = true };

    [Header("セミチャ：ホップ＆急降下スマッシュ設定")]
    [SerializeField] private string semiDiveAnimName = "Fighter_Punch2";
    [SerializeField] private float semiHopForce = 7.5f;
    [SerializeField] private float semiHopDuration = 0.11f;
    [SerializeField] private float semiDiveSpeed = 24f;
    [SerializeField] private float semiPostLandDuration = 0.18f;
    [SerializeField] private GameObject shockwavePrefab;
    [SerializeField] private float shockwaveSpeed = 14f;
    [SerializeField] private float shockwaveLifeTime = 0.15f;
    [SerializeField] private float buffShockwaveLifeTime = 0.22f;
    [SerializeField] private Vector3 shockwaveScale = new Vector3(0.6f, 0.55f, 1f);

    [Header("フルチャ：昇竜拳設定")]
    [SerializeField] private string fullChargeAnimName = "Fighter_FullCharge";
    [SerializeField] private float groundShoryuUp = 16f;
    [SerializeField] private float groundShoryuForward = 4f;
    [SerializeField] private float groundShoryuForwardInputUp = 12f;
    [SerializeField] private float groundShoryuForwardInputSpeed = 8f;
    [SerializeField] private float airShoryuUp = 10f;
    [Tooltip("技の発生中に付与する無敵時間（秒）")]
    [SerializeField] private float shoryuInvincibleDuration = 0.25f;

    [Header("つよつよチャージ専用モーション設定")]
    [Tooltip("つよつよチャージ時に再生するアニメーションステート名")]
    [SerializeField] private string strongChargeAnimName = "Fighter_Punch2";
    [Tooltip("魔神拳で溜めてから爆発が発生するまでの遅延時間（秒）")]
    [SerializeField] private float majinkenExplosionDelay = 0.15f;
    [Tooltip("魔神拳遅延時間のうち、何割経過後から急に波動発光・拡大を始めるか")]
    [SerializeField][Range(0f, 0.9f)] private float majinkenGlowStartRatio = 0.5f;
    [Tooltip("魔神拳タメ発光時の手元波動パーティクル拡大倍率")]
    [SerializeField] private float majinkenAuraExpandMultiplier = 2.4f;
    [Tooltip("魔神拳タメ発光時の白い発光球の最大スケール")]
    [SerializeField] private float majinkenGlowMaxScale = 2.8f;

    [Header("ダッシュ攻撃：飛び蹴り設定")]
    [SerializeField] private string dashAttackAnimName = "Fighter_DashAttack";
    [SerializeField] private int dashAttackDamage = 3;
    [SerializeField] private float dashKickHopSpeedX = 8f;
    [SerializeField] private float dashKickHopForceY = 7.5f;
    [SerializeField] private float dashKickHopDuration = 0.09f;
    [SerializeField] private float dashKickSpeedX = 22f;
    [SerializeField] private float dashKickFallSpeedY = 3.2f;
    [SerializeField] private float dashKickMaxDuration = 0.22f;

    [Header("爆発・闘気オーラ・エネルギー爆発設定")]
    [SerializeField] private GameObject explosionPrefab;
    [SerializeField] private GameObject miniExplosionPrefab;
    [Tooltip("5段目アッパーの終わり際に爆発を遅らせる時間（秒）")]
    [SerializeField] private float finisherExplosionDelay = 0.18f;
    [Tooltip("バフ終了の何秒前から拳を高速点滅させるか")]
    [SerializeField] private float buffExpiringWarningTime = 2.0f;
    [Tooltip("闘気纏い中の拳当たり判定サイズ倍率")]
    [SerializeField] private float buffHitboxScaleMultiplier = 1.35f;
    [Tooltip("闘気纏い中の拳ダメージ加算量")]
    [SerializeField] private int buffBonusDamage = 1;
    [Tooltip("バフ中の昇竜拳・魔神拳の円状爆発ダメージ")]
    [SerializeField] private int buffBurstDamage = 2;
    [Tooltip("非バフ時の魔神拳の円状爆発ダメージ")]
    [SerializeField] private int majinkenBaseBurstDamage = 5;
    [SerializeField] private float energyBurstRadius = 2.1f;
    [SerializeField] private Material burstAdditiveMaterial;
    [SerializeField] private Color buffAuraColor = new Color(0.2f, 0.72f, 1f);
    [Tooltip("手元に纏う波動オーラ全体の大きさ倍率")]
    [SerializeField][Range(0.2f, 3.0f)] private float buffAuraScale = 1.0f;
    [SerializeField] private Color nonBuffMajinkenBurstColor = new Color(1f, 0.35f, 0.12f);
    [Header("拳の軌跡残像設定")]
    [SerializeField] private bool enableFistTrail = true;
    [SerializeField] private Color normalFistTrailColor = new Color(1f, 0.85f, 0.35f);
    [SerializeField] private float fistTrailDuration = 0.1f;
    [SerializeField][Range(0f, 1f)] private float fistTrailAlpha = 0.35f;
    [SerializeField] private float fistTrailEndScale = 0.85f;

    [Header("闘気覚醒：手元の波動オーラエフェクト")]
    [SerializeField] private ParticleSystem buffFlameL;
    [SerializeField] private ParticleSystem buffFlameR;

    [Header("サブバランス専用：空中3段コンボ設定")]
    [SerializeField] private string airBlowAnimName = "Fighter_AirBlow";
    [SerializeField] private int airBlowDamage = 2;
    [SerializeField] private float airBlowDuration = 0.16f;
    [SerializeField] private string airCombo1AnimName = "Fighter_AirCombo1";
    [SerializeField] private FighterActionData airCombo1 = new FighterActionData { hand = PunchHand.Right, damage = 1, actionDuration = 0.16f, lockMovement = false };
    [SerializeField] private string airCombo2AnimName = "Fighter_AirCombo2";
    [SerializeField] private FighterActionData airCombo2 = new FighterActionData { hand = PunchHand.Left, damage = 1, actionDuration = 0.16f, lockMovement = false };
    [SerializeField] private string airCombo3AnimName = "Fighter_AirCombo3";
    [SerializeField] private FighterActionData airCombo3 = new FighterActionData { hand = PunchHand.Right, damage = 3, actionDuration = 0.26f, lockMovement = false };
    [Tooltip("空中コンボ命中時にふわっと浮き上がる上向き速度")]
    [SerializeField] private float airHitLiftForceY = 6.5f;

    [Header("サブファイター専用：高速3段コンボ設定")]
    [SerializeField] private string fighterCombo1AnimName = "Fighter_FighterCombo1";
    [SerializeField] private FighterActionData fighterCombo1 = new FighterActionData { hand = PunchHand.Both, damage = 1, actionDuration = 0.25f, lockMovement = false };
    [SerializeField] private string fighterCombo2AnimName = "Fighter_FighterCombo2";
    [SerializeField] private FighterActionData fighterCombo2 = new FighterActionData { hand = PunchHand.Both, damage = 1, actionDuration = 0.32f, lockMovement = false };
    [SerializeField] private string fighterCombo3UpAnimName = "Fighter_FighterCombo3_Up";
    [SerializeField] private string fighterCombo3DownAnimName = "Fighter_FighterCombo3_Down";
    [SerializeField] private FighterActionData fighterCombo3 = new FighterActionData { hand = PunchHand.Both, damage = 2, actionDuration = 0.4f, lockMovement = true };
    [SerializeField] private float miniShoryuUpForce = 10f;
    [SerializeField] private float miniShoryuForwardSpeed = 4.5f;
    [SerializeField] private float miniDiveFallSpeed = 16f;
    [SerializeField] private float miniDiveMaxDuration = 0.30f;
    [SerializeField] private float miniBackHopSpeedX = 4.5f;
    [SerializeField] private float miniBackHopForceY = 6.5f;
    [SerializeField] private float miniBackHopDuration = 0.18f;
    [SerializeField] private float miniTossForwardX = 2.5f;
    [SerializeField] private float miniTossUpY = 10.5f;
    [SerializeField] private float miniSlamForwardX = 1.5f;
    [SerializeField] private float miniSlamDownY = 18f;

    private FighterCounter fighterCounter;
    private float buffTimer = 0f;

    private enum SemiDivePhase { None, Hopping, Diving, Landing }
    private SemiDivePhase semiDivePhase = SemiDivePhase.None;
    private float semiDiveTimer = 0f;
    private int pendingSemiDamage = 2;

    private enum DashKickPhase { None, Hopping, Kicking }
    private DashKickPhase dashKickPhase = DashKickPhase.None;
    private float dashKickTimer = 0f;
    private bool isDashKickContactImmune = false;

    private enum MiniComboPhase { None, Rising, Falling, BackHopping }
    private MiniComboPhase miniComboPhase = MiniComboPhase.None;
    private float miniComboTimer = 0f;
    private bool isMiniComboInvincible = false;

    private bool isWaitingShoryuApexExplosion = false;
    private Tween majinkenExplosionTween;
    private ParticleSystem majinkenPulseTargetAura;
    private Vector3 majinkenPulseBaseScale = Vector3.one;
    private GameObject majinkenChargeOrb;
    private Tween majinkenGlowTween;
    private SpriteRenderer fistLSr;
    private SpriteRenderer auraHaloL;
    private SpriteRenderer auraHaloR;

    private bool hasLastTrailL = false;
    private Vector3 lastTrailPosL;
    private float lastTrailAngleL;
    private bool hasLastTrailR = false;
    private Vector3 lastTrailPosR;
    private float lastTrailAngleR;

    private Transform fistLTransform;
    private Transform fistRTransform;
    private Vector3 defaultPosL, defaultPosR;
    private Quaternion defaultRotL, defaultRotR;
    private Vector3 defaultHitboxScaleL = Vector3.one;
    private Vector3 defaultHitboxScaleR = Vector3.one;
    private SpriteRenderer fistRSr;
    private Color originalFistColor = Color.white;
    private Rigidbody2D playerRb;

    private static Sprite cachedAuraGlowSprite;

    public bool IsBuffActive => buffTimer > 0f;
    public bool IsBuffExpiring => buffTimer > 0f && buffTimer <= buffExpiringWarningTime;
    public Color? CurrentHitEffectColor => IsBuffActive ? Color.Lerp(buffAuraColor, Color.white, 0.2f) : (Color?)null;
    public override bool IsAttacking => isAttacking || (fighterCounter != null && fighterCounter.IsExecutingCounter);
    protected override int MaxComboStep => (gearManager != null && gearManager.IsSubFighter) ? 3 : 5;
    protected override int MaxAirComboStep => 3;
    protected override float ComboChainDelay => 0.08f;
    protected override bool IsInSpecialPhase => semiDivePhase != SemiDivePhase.None || dashKickPhase != DashKickPhase.None || miniComboPhase != MiniComboPhase.None;
    protected override bool IsSelfBusy => isAttacking || IsInSpecialPhase;

    // 拳パーツキャッシュ・FighterCounter初期化・波動オーラ準備・サブギア監視登録
    protected override void OnAwake()
    {
        if (mover != null) playerRb = mover.GetComponent<Rigidbody2D>();

        if (hitboxL != null)
        {
            fistLTransform = hitboxL.transform;
            defaultPosL = fistLTransform.localPosition;
            defaultRotL = fistLTransform.localRotation;
            defaultHitboxScaleL = fistLTransform.localScale;
            fistLSr = hitboxL.GetComponent<SpriteRenderer>();
        }
        if (hitboxR != null)
        {
            fistRTransform = hitboxR.transform;
            defaultPosR = fistRTransform.localPosition;
            defaultRotR = fistRTransform.localRotation;
            defaultHitboxScaleR = fistRTransform.localScale;
            fistRSr = hitboxR.GetComponent<SpriteRenderer>();
            if (fistRSr != null) originalFistColor = fistRSr.color;
        }

        fighterCounter = GetComponent<FighterCounter>();
        if (fighterCounter == null) fighterCounter = gameObject.AddComponent<FighterCounter>();
        fighterCounter.Initialize(anim, mover, playerHealth, playerInput, hitboxL, explosionPrefab, ForceResetToIdle);

        EnsureAndConfigureAuraParticles();
        SetBuffFlamesActive(false);

        if (gearManager != null)
        {
            gearManager.OnSubGearChanged += HandleSubGearChanged;
        }
    }

    // 破棄時の予約Tween停止・サブギア監視解除
    protected override void OnCustomDestroy()
    {
        majinkenExplosionTween?.Kill();
        EndMajinkenAuraPulse();
        if (gearManager != null)
        {
            gearManager.OnSubGearChanged -= HandleSubGearChanged;
        }
    }

    // 無効化時の状態停止
    protected override void OnCustomDisable()
    {
        majinkenExplosionTween?.Kill();
        EndMajinkenAuraPulse();
        isWaitingShoryuApexExplosion = false;
        dashKickPhase = DashKickPhase.None;
        miniComboPhase = MiniComboPhase.None;
        isMiniComboInvincible = false;
        hasLastTrailL = false;
        hasLastTrailR = false;
        ApplyBuffHitboxScale(false);
        if (playerHealth != null) playerHealth.CancelActionInvincible();
    }

    // アニメーション反映後の左右の拳位置・角度から軌跡残像を発生させる（バフ中は蒼色）
    void LateUpdate()
    {
        if (PauseManager.IsPaused || GearManager.IsQuickSwapOpen) return;

        if (!enableFistTrail || !IsAttacking)
        {
            hasLastTrailL = false;
            hasLastTrailR = false;
            return;
        }

        Color trailColor = IsBuffActive ? Color.Lerp(buffAuraColor, Color.white, 0.25f) : normalFistTrailColor;
        Material trailMat = (burstAdditiveMaterial != null)
            ? burstAdditiveMaterial
            : (fistRSr != null ? fistRSr.sharedMaterial : null);

        EmitSingleFistTrail(fistLTransform, fistLSr, trailColor, trailMat, ref hasLastTrailL, ref lastTrailPosL, ref lastTrailAngleL);
        EmitSingleFistTrail(fistRTransform, fistRSr, trailColor, trailMat, ref hasLastTrailR, ref lastTrailPosR, ref lastTrailAngleR);
    }

    // 片側の拳の軌跡残像を判定して放出する（反転状態も反映）
    private void EmitSingleFistTrail(
        Transform fistTr,
        SpriteRenderer fistSr,
        Color trailColor,
        Material trailMat,
        ref bool hasSample,
        ref Vector3 lastPos,
        ref float lastAngleZ)
    {
        if (fistTr == null || fistSr == null || fistSr.sprite == null)
        {
            hasSample = false;
            return;
        }

        Vector3 currentPos = fistTr.position;
        float currentAngleZ = fistTr.eulerAngles.z;

        if (hasSample)
        {
            Material mat = (trailMat != null) ? trailMat : fistSr.sharedMaterial;
            BulletGhost.EmitSwingTrail(
                lastPos,
                lastAngleZ,
                currentPos,
                currentAngleZ,
                fistTr.lossyScale,
                fistSr.sprite,
                trailColor,
                mat,
                fistSr.sortingLayerID,
                fistSr.sortingOrder - 1,
                fistTrailDuration,
                fistTrailAlpha,
                fistTrailEndScale,
                flipX: fistSr.flipX,
                flipY: fistSr.flipY);
        }

        lastPos = currentPos;
        lastAngleZ = currentAngleZ;
        hasSample = true;
    }

    // 有効化時に待機姿勢リセットとバフオーラ・当たり判定倍率再開
    void OnEnable()
    {
        isWaitingShoryuApexExplosion = false;
        ForceResetToIdle();
        ResetCharge();
        SetBuffFlamesActive(IsBuffActive);
        ApplyBuffHitboxScale(IsBuffActive);
    }

    // サブギアがアーマー以外へ切り替わったら闘気纏いバフを即座に強制終了
    private void HandleSubGearChanged(GearType subGear)
    {
        if (subGear != GearType.Armor && IsBuffActive)
        {
            EndAuraBuff();
        }
    }

    // 闘気纏いバフの強制終了およびオーラ・拳拡大・発光の解除
    private void EndAuraBuff()
    {
        buffTimer = 0f;
        isWaitingShoryuApexExplosion = false;
        EndMajinkenAuraPulse();
        SetBuffFlamesActive(false);
        ApplyBuffHitboxScale(false);
        UpdateGlowColor();
    }

    // 闘気覚醒バフタイマーの開始と波動オーラ・拳拡大の有効化
    public void ActivateAuraBuff(float duration)
    {
        buffTimer = duration;
        EnsureAndConfigureAuraParticles();
        SetBuffFlamesActive(true);
        ApplyBuffHitboxScale(true);
    }

    // バフ時間・オーラ呼吸脈動・非チャージ発光・昇竜てっぺん円状爆発の毎フレーム監視
    protected override void OnPreUpdate()
    {
        if (buffTimer > 0f)
        {
            buffTimer -= Time.deltaTime;
            if (buffTimer <= 0f)
            {
                EndAuraBuff();
            }
            else
            {
                UpdateAuraHaloPulse();
            }
        }

        if (!isCharging)
        {
            UpdateGlowColor();
        }

        if (isWaitingShoryuApexExplosion && mover != null && mover.CurrentVelocityY <= 0f)
        {
            isWaitingShoryuApexExplosion = false;
            if (IsBuffActive)
            {
                Transform fist = (fistLTransform != null) ? fistLTransform : transform;
                FighterEnergyBurst.Spawn(fist.position, energyBurstRadius, buffBurstDamage, 0.08f, AttackProperty.GuardBreak, buffAuraColor, burstAdditiveMaterial);
            }
        }
    }

    // バフ中の拳背後オーラ膜をゆらゆら脈動させる
    private void UpdateAuraHaloPulse()
    {
        float pulse = (1.95f + Mathf.Sin(Time.time * 16f) * 0.22f) * buffAuraScale;
        if (auraHaloL != null && auraHaloL.enabled) auraHaloL.transform.localScale = Vector3.one * pulse;
        if (auraHaloR != null && auraHaloR.enabled) auraHaloR.transform.localScale = Vector3.one * pulse;
    }

    // 再生中にインスペクターからオーラ倍率を変更した際に即座にサイズへ反映する
    void OnValidate()
    {
        if (!Application.isPlaying) return;
        ApplySingleParticleScale(buffFlameL);
        ApplySingleParticleScale(buffFlameR);
    }

    // パーティクルの粒サイズと発生半径を最新の倍率へ更新する
    private void ApplySingleParticleScale(ParticleSystem ps)
    {
        if (ps == null) return;
        var main = ps.main;
        main.startSize = new ParticleSystem.MinMaxCurve(0.42f * buffAuraScale, 0.72f * buffAuraScale);
        var shape = ps.shape;
        shape.radius = 0.26f * buffAuraScale;
    }

    // カウンター中またはスロー待機中は通常コンボ・チャージ処理を停止
    protected override bool ShouldPauseCombatUpdate()
    {
        return fighterCounter != null && fighterCounter.IsInCounterOrExecuting;
    }

    // 特殊アクションフェーズ（急降下・飛び蹴り・ミニコンボ3段目）の更新
    protected override bool OnUpdateActiveAttack()
    {
        if (!isAttacking) return false;

        if (semiDivePhase != SemiDivePhase.None)
        {
            UpdateSemiDivePhase();
            return true;
        }
        if (dashKickPhase != DashKickPhase.None)
        {
            UpdateDashKickPhase();
            return true;
        }
        if (miniComboPhase != MiniComboPhase.None)
        {
            UpdateMiniComboPhase();
            return true;
        }

        return false;
    }

    // ダッシュ攻撃（飛び蹴り）の開始：まずちょんとホップ上昇
    public void PerformFighterDashAttack()
    {
        CancelAttack(resetCharge: false);

        isAttacking = true;
        comboStep = 0;
        hasBufferedNextAttack = false;
        currentActionDuration = 999f;

        dashKickPhase = DashKickPhase.Hopping;
        dashKickTimer = dashKickHopDuration;

        isDashKickContactImmune = true;
        if (playerHealth != null) playerHealth.IsContactDamageImmune = true;

        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.FighterDashKickHop);

        ApplyHitboxDamage(PunchHand.Right, dashAttackDamage);
        if (hitboxR != null)
        {
            hitboxR.SetHitStopDuration(hitboxR.DefaultHitStopDuration);
            hitboxR.SetAttackProperty(AttackProperty.Normal);
            hitboxR.SetIgnoreInvincible(false);
            hitboxR.SetCustomInvincibleTime(-1f);
        }

        if (mover != null)
        {
            mover.BeginCustomPhysics(true, true, true, false,
                new Vector2(mover.FacingDirection * dashKickHopSpeedX, dashKickHopForceY));
        }
    }

    // 飛び蹴りのホップ → 斜め下キック突進 → 着地/時間終了の制御
    private void UpdateDashKickPhase()
    {
        dashKickTimer -= Time.deltaTime;

        switch (dashKickPhase)
        {
            case DashKickPhase.Hopping:
                if (mover != null) mover.SetCustomVelocityX(mover.FacingDirection * dashKickHopSpeedX);

                if (dashKickTimer <= 0f)
                {
                    dashKickPhase = DashKickPhase.Kicking;
                    dashKickTimer = dashKickMaxDuration;

                    PlayAnimOrFallback(dashAttackAnimName, "Fighter_Punch2");
                    if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.FighterDashKick);

                    if (hitboxR != null) hitboxR.Activate();
                    if (mover != null)
                    {
                        mover.BeginCustomPhysics(true, true, true, true,
                            new Vector2(mover.FacingDirection * dashKickSpeedX, -Mathf.Abs(dashKickFallSpeedY)));
                    }
                }
                break;

            case DashKickPhase.Kicking:
                if (mover != null)
                {
                    mover.SetCustomVelocity(new Vector2(mover.FacingDirection * dashKickSpeedX, -Mathf.Abs(dashKickFallSpeedY)));
                    if (mover.IsGrounded || dashKickTimer <= 0f)
                    {
                        mover.EndCustomPhysics(mover.IsGrounded, !mover.IsGrounded);
                        ReturnToIdle();
                    }
                }
                else if (dashKickTimer <= 0f)
                {
                    ReturnToIdle();
                }
                break;
        }
    }

    // サブバランス専用：空中3段コンボ（命中時ふわっと浮き上がり）
    protected override void PerformAirSpecial()
    {
        airComboStep++;
        if (airComboStep > MaxAirComboStep) airComboStep = 1;

        FighterActionData data = airComboStep switch
        {
            1 => airCombo1,
            2 => airCombo2,
            3 => airCombo3,
            _ => airCombo1
        };

        string targetAnim = airComboStep switch
        {
            1 => airCombo1AnimName,
            2 => airCombo2AnimName,
            3 => airCombo3AnimName,
            _ => airCombo1AnimName
        };
        string fallbackAnim = airComboStep switch
        {
            1 => airBlowAnimName,
            2 => "Fighter_Punch2",
            3 => "Fighter_Punch5",
            _ => airBlowAnimName
        };

        isAttacking = true;
        actionTimer = 0f;
        currentActionDuration = data.actionDuration;
        hasBufferedNextAttack = false;

        FaceAwayFromWallIfSliding();
        PlayAnimWithDoubleFallback(targetAnim, fallbackAnim, "Fighter_Punch1");
        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.PlaySE(airComboStep == 3 ? SoundType.FighterFinisher : SoundType.FighterPunch);
        }

        ApplyHitboxDamage(data.hand, data.damage);
        ApplyHitboxHitStop(data.hand, useHitStop: airComboStep == 3);

        bool isFinisher = (airComboStep == 3);
        float invTime = isFinisher ? -1f : 0.05f;
        AttackProperty prop = AttackProperty.Normal;

        if (hitboxL != null)
        {
            hitboxL.SetIgnoreInvincible(isFinisher);
            hitboxL.SetCustomInvincibleTime(invTime);
            hitboxL.SetAttackProperty(prop);
            hitboxL.SetOnHitCallback((enemy, res) => TriggerAirHitLift());
        }
        if (hitboxR != null)
        {
            hitboxR.SetIgnoreInvincible(isFinisher);
            hitboxR.SetCustomInvincibleTime(invTime);
            hitboxR.SetAttackProperty(prop);
            hitboxR.SetOnHitCallback((enemy, res) => TriggerAirHitLift());
        }
    }

    // 空中コンボ命中時にふわっと浮き上がる上向き速度をPlayerMover経由で安全に適用
    private void TriggerAirHitLift()
    {
        if (mover != null)
        {
            mover.ApplyAirLift(airHitLiftForceY);
        }
    }

    // 2段階フォールバック付きアニメ再生
    private void PlayAnimWithDoubleFallback(string target, string fallback1, string fallback2)
    {
        if (anim == null) return;
        if (anim.HasState(0, Animator.StringToHash(target)))
        {
            anim.Play(target, 0, 0f);
        }
        else if (anim.HasState(0, Animator.StringToHash(fallback1)))
        {
            anim.Play(fallback1, 0, 0f);
        }
        else
        {
            anim.Play(fallback2, 0, 0f);
        }
    }

    // コンボの次の段を実行（サブファイター時は高速3段コンボへ分岐）
    protected override void PerformNextComboStep()
    {
        comboStep++;
        bool isSubFighter = (gearManager != null && gearManager.IsSubFighter);
        int maxCombo = isSubFighter ? 3 : 5;
        if (comboStep > maxCombo) comboStep = 1;

        FaceAwayFromWallIfSliding();

        if (isSubFighter)
        {
            ExecuteSubFighterComboStep();
            return;
        }

        FighterActionData data = comboStep switch
        {
            1 => punch1,
            2 => punch2,
            3 => punch3,
            4 => punch4,
            5 => punch5,
            _ => punch1
        };

        isAttacking = true;
        actionTimer = 0f;
        currentActionDuration = data.actionDuration;
        hasBufferedNextAttack = false;

        if (anim != null) anim.Play($"Fighter_Punch{comboStep}", 0, 0f);
        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.PlaySE(comboStep == 5 ? SoundType.FighterFinisher : SoundType.FighterPunch);
        }

        ApplyHitboxDamage(data.hand, data.damage);
        ApplyHitboxHitStop(data.hand, useHitStop: comboStep == 5);

        if (hitboxL != null) hitboxL.SetIgnoreInvincible(comboStep == 5);
        if (hitboxR != null) hitboxR.SetIgnoreInvincible(comboStep == 5);

        float invTime = (comboStep == 5) ? -1f : 0.05f;
        if (hitboxL != null) hitboxL.SetCustomInvincibleTime(invTime);
        if (hitboxR != null) hitboxR.SetCustomInvincibleTime(invTime);

        AttackProperty prop = (comboStep == 5) ? AttackProperty.GuardBreak : AttackProperty.Normal;
        if (hitboxL != null) hitboxL.SetAttackProperty(prop);
        if (hitboxR != null) hitboxR.SetAttackProperty(prop);

        if (data.lockMovement && mover != null)
        {
            mover.ApplyRecovery(data.actionDuration);
        }

        PlayGroundedStepPunch(1f, 0.08f);
    }

    // サブファイター専用：ワンツー(2hit) → ラッシュ(3hit) → ミニ昇竜落下(2hit)
    private void ExecuteSubFighterComboStep()
    {
        if (comboStep == 3)
        {
            StartMiniComboFinisher();
            return;
        }

        FighterActionData data = (comboStep == 1) ? fighterCombo1 : fighterCombo2;
        string targetAnim = (comboStep == 1) ? fighterCombo1AnimName : fighterCombo2AnimName;
        string fallbackAnim = (comboStep == 1) ? "Fighter_Punch1" : "Fighter_Punch2";

        isAttacking = true;
        actionTimer = 0f;
        currentActionDuration = data.actionDuration;
        hasBufferedNextAttack = false;

        PlayAnimOrFallback(targetAnim, fallbackAnim);
        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.FighterPunch);
        ApplyHitboxDamage(data.hand, data.damage);
        ApplyHitboxHitStop(data.hand, useHitStop: false);

        if (hitboxL != null)
        {
            hitboxL.SetIgnoreInvincible(false);
            hitboxL.SetCustomInvincibleTime(0.05f);
            hitboxL.SetAttackProperty(AttackProperty.Normal);
        }
        if (hitboxR != null)
        {
            hitboxR.SetIgnoreInvincible(false);
            hitboxR.SetCustomInvincibleTime(0.05f);
            hitboxR.SetAttackProperty(AttackProperty.Normal);
        }

        if (data.lockMovement && mover != null)
        {
            mover.ApplyRecovery(data.actionDuration);
        }

        PlayGroundedStepPunch(1f, 0.08f);
    }

    // 3段目フィニッシュ開始：ミニ昇竜アッパー（1hit目・盾破壊・無敵・トス）
    private void StartMiniComboFinisher()
    {
        isAttacking = true;
        actionTimer = 0f;
        currentActionDuration = 999f;
        hasBufferedNextAttack = false;

        miniComboPhase = MiniComboPhase.Rising;
        miniComboTimer = 0.05f;

        if (playerHealth != null)
        {
            isMiniComboInvincible = true;
            playerHealth.SetContinuousActionInvincible(true);
        }

        PlayAnimOrFallback(fighterCombo3UpAnimName, "Fighter_Punch5");
        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.FighterMiniShoryu);
        ApplyHitboxDamage(fighterCombo3.hand, fighterCombo3.damage);
        ApplyHitboxHitStop(fighterCombo3.hand, useHitStop: true);

        Vector2 tossVel = new Vector2(miniTossForwardX, miniTossUpY);
        if (hitboxL != null)
        {
            hitboxL.SetIgnoreInvincible(true);
            hitboxL.SetCustomInvincibleTime(0.05f);
            hitboxL.SetAttackProperty(AttackProperty.GuardBreak);
            hitboxL.SetLaunchOnHit(true, tossVel);
        }
        if (hitboxR != null)
        {
            hitboxR.SetIgnoreInvincible(true);
            hitboxR.SetCustomInvincibleTime(0.05f);
            hitboxR.SetAttackProperty(AttackProperty.GuardBreak);
            hitboxR.SetLaunchOnHit(true, tossVel);
        }

        if (mover != null)
        {
            mover.BeginCustomPhysics(true, true, true, false,
                new Vector2(mover.FacingDirection * miniShoryuForwardSpeed, miniShoryuUpForce));
        }
    }

    // 3段目の進行制御：ミニ昇竜上昇 → 落下パンチ → 着地バックホップ
    private void UpdateMiniComboPhase()
    {
        miniComboTimer -= Time.deltaTime;

        switch (miniComboPhase)
        {
            case MiniComboPhase.Rising:
                if (mover != null)
                {
                    mover.SetCustomVelocityX(mover.FacingDirection * miniShoryuForwardSpeed);

                    if (miniComboTimer <= 0f && mover.CurrentVelocityY <= 0f)
                    {
                        miniComboPhase = MiniComboPhase.Falling;
                        miniComboTimer = miniDiveMaxDuration;

                        PlayAnimOrFallback(fighterCombo3DownAnimName, "Fighter_Punch2");
                        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.FighterMiniDive);

                        Vector2 slamVel = new Vector2(miniSlamForwardX, -Mathf.Abs(miniSlamDownY));
                        if (hitboxL != null)
                        {
                            hitboxL.SetCustomInvincibleTime(-1f);
                            hitboxL.SetLaunchOnHit(true, slamVel);
                        }
                        if (hitboxR != null)
                        {
                            hitboxR.SetCustomInvincibleTime(-1f);
                            hitboxR.SetLaunchOnHit(true, slamVel);
                        }

                        mover.SetCustomVelocity(new Vector2(0f, -Mathf.Abs(miniDiveFallSpeed)));
                    }
                }
                break;

            case MiniComboPhase.Falling:
                if (mover != null)
                {
                    mover.SetCustomVelocity(new Vector2(0f, -Mathf.Abs(miniDiveFallSpeed)));

                    if (mover.IsGrounded)
                    {
                        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.FighterMiniSlam);

                        miniComboPhase = MiniComboPhase.BackHopping;
                        miniComboTimer = miniBackHopDuration;
                        ForceResetToIdle();
                        mover.SetCustomVelocity(new Vector2(-mover.FacingDirection * miniBackHopSpeedX, miniBackHopForceY));
                    }
                    else if (miniComboTimer <= 0f)
                    {
                        mover.EndCustomPhysics(false, false);
                        ReturnToIdle();
                    }
                }
                else if (miniComboTimer <= 0f)
                {
                    ReturnToIdle();
                }
                break;

            case MiniComboPhase.BackHopping:
                if (mover != null)
                {
                    mover.SetCustomVelocityX(-mover.FacingDirection * miniBackHopSpeedX);

                    bool landedAfterHop = (miniComboTimer <= miniBackHopDuration - 0.05f) && mover.IsGrounded;
                    if (landedAfterHop || miniComboTimer <= 0f)
                    {
                        mover.EndCustomPhysics(mover.IsGrounded, false);
                        ReturnToIdle();
                    }
                }
                else if (miniComboTimer <= 0f)
                {
                    ReturnToIdle();
                }
                break;
        }
    }

    // チャージ攻撃の解放
    protected override void ReleaseChargeAttack(int levelOverride = -1)
    {
        int useLevel = (levelOverride >= 0) ? levelOverride : currentChargeLevel;
        comboStep = 0;
        hasBufferedNextAttack = false;
        bool isGrounded = mover != null && mover.IsGrounded;

        FighterActionData data = useLevel switch
        {
            1 => semiCharge,
            2 => fullCharge,
            3 => strongCharge,
            _ => semiCharge
        };

        isAttacking = true;
        actionTimer = 0f;
        currentActionDuration = data.actionDuration;

        // バフ中の昇竜拳・魔神拳のみ拳で敵に無敵時間を発生させず、後続の爆発で無敵を発生させる
        bool isBuffedBurstAttack = IsBuffActive && (useLevel >= 2);
        float punchInvincibleTime = isBuffedBurstAttack ? 0f : -1f;

        switch (useLevel)
        {
            case 1:
                StartSemiDiveAttack(data.damage);
                break;

            case 2:
                PlayAnimOrFallback(fullChargeAnimName, "Fighter_Punch5");
                if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.FighterShoryu);
                ApplyHitboxDamage(data.hand, data.damage);
                ApplyHitboxHitStop(data.hand, useHitStop: true);

                if (shoryuInvincibleDuration > 0f && playerHealth != null)
                {
                    playerHealth.TriggerActionInvincible(shoryuInvincibleDuration);
                }

                if (mover != null)
                {
                    if (isGrounded)
                    {
                        float hInput = (playerInput != null) ? playerInput.MoveInput : 0f;
                        bool isPressingForward = (Mathf.Abs(hInput) > 0.1f) && (Mathf.Sign(hInput) == mover.FacingDirection);
                        float up = isPressingForward ? groundShoryuForwardInputUp : groundShoryuUp;
                        float forward = isPressingForward ? groundShoryuForwardInputSpeed : groundShoryuForward;
                        mover.LaunchShoryuken(up, forward, lockHorizontal: true);
                    }
                    else
                    {
                        mover.LaunchShoryuken(airShoryuUp, 0f, lockHorizontal: false);
                    }
                }

                if (IsBuffActive)
                {
                    isWaitingShoryuApexExplosion = true;
                }
                break;

            case 3:
                PlayAnimOrFallback(strongChargeAnimName, "Fighter_Punch2");
                if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.FighterMajinken);
                ApplyHitboxDamage(data.hand, data.damage);
                ApplyHitboxHitStop(data.hand, useHitStop: true);

                majinkenExplosionTween?.Kill();
                EndMajinkenAuraPulse();

                if (IsBuffActive)
                {
                    if (majinkenExplosionDelay <= 0f)
                    {
                        SpawnMajinkenBurst(data.hand, true);
                    }
                    else
                    {
                        StartMajinkenAuraPulse(data.hand, majinkenExplosionDelay);
                        majinkenExplosionTween = DOVirtual.DelayedCall(majinkenExplosionDelay, () =>
                        {
                            EndMajinkenAuraPulse();
                            if (!gameObject.activeInHierarchy) return;
                            SpawnMajinkenBurst(data.hand, true);
                        });
                    }
                }
                break;
        }

        if (data.lockMovement && mover != null)
        {
            mover.ApplyRecovery(data.actionDuration);
        }

        if (hitboxL != null)
        {
            hitboxL.SetIgnoreInvincible(true);
            hitboxL.SetCustomInvincibleTime(punchInvincibleTime);
            hitboxL.SetAttackProperty(AttackProperty.GuardBreak);
        }
        if (hitboxR != null)
        {
            hitboxR.SetIgnoreInvincible(true);
            hitboxR.SetCustomInvincibleTime(punchInvincibleTime);
            hitboxR.SetAttackProperty(AttackProperty.GuardBreak);
        }
    }

    // バフ中の魔神拳タメ動作の途中から急に波動オーラを拡大＆発光させる
    private void StartMajinkenAuraPulse(PunchHand hand, float totalDelay)
    {
        EndMajinkenAuraPulse();

        float startDelay = totalDelay * Mathf.Clamp(majinkenGlowStartRatio, 0f, 0.9f);
        float glowDuration = Mathf.Max(0.03f, totalDelay - startDelay);

        majinkenGlowTween = DOVirtual.DelayedCall(startDelay, () =>
        {
            if (!gameObject.activeInHierarchy || !IsBuffActive) return;

            ParticleSystem targetAura = (hand == PunchHand.Right) ? buffFlameR : buffFlameL;
            if (targetAura == null) targetAura = (buffFlameR != null) ? buffFlameR : buffFlameL;
            if (targetAura != null)
            {
                majinkenPulseTargetAura = targetAura;
                majinkenPulseBaseScale = targetAura.transform.localScale;
                targetAura.transform.DOKill();
                targetAura.transform.DOScale(majinkenPulseBaseScale * majinkenAuraExpandMultiplier, glowDuration).SetEase(Ease.OutExpo);
            }

            Transform fist = (hand == PunchHand.Right) ? fistRTransform : fistLTransform;
            if (fist == null) fist = transform;
            SpriteRenderer fistSr = (hand == PunchHand.Right) ? fistRSr : fistLSr;

            majinkenChargeOrb = new GameObject("MajinkenChargeOrb");
            majinkenChargeOrb.transform.SetParent(fist);
            majinkenChargeOrb.transform.localPosition = Vector3.zero;
            float startOrbScale = Mathf.Max(0.05f, majinkenGlowMaxScale * 0.15f);
            majinkenChargeOrb.transform.localScale = Vector3.one * startOrbScale;

            var orbSr = majinkenChargeOrb.AddComponent<SpriteRenderer>();
            orbSr.sprite = GetAuraGlowSprite();
            orbSr.color = Color.Lerp(buffAuraColor, Color.white, 0.65f);
            orbSr.sortingOrder = (fistSr != null) ? (fistSr.sortingOrder - 1) : 9;
            if (burstAdditiveMaterial != null) orbSr.sharedMaterial = burstAdditiveMaterial;

            majinkenChargeOrb.transform.DOScale(Vector3.one * majinkenGlowMaxScale, glowDuration).SetEase(Ease.OutExpo).SetLink(majinkenChargeOrb);
        });
    }

    // 魔神拳タメ用の波動拡大・発光を元に戻す
    private void EndMajinkenAuraPulse()
    {
        majinkenGlowTween?.Kill();
        majinkenGlowTween = null;

        if (majinkenPulseTargetAura != null)
        {
            majinkenPulseTargetAura.transform.DOKill();
            majinkenPulseTargetAura.transform.localScale = majinkenPulseBaseScale;
            majinkenPulseTargetAura = null;
        }
        if (majinkenChargeOrb != null)
        {
            Destroy(majinkenChargeOrb);
            majinkenChargeOrb = null;
        }
    }

    // 魔神拳の現在の拳先位置に360°円状エネルギー爆発を生成
    private void SpawnMajinkenBurst(PunchHand hand, bool useBuffColor)
    {
        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.Explosion);

        Transform punchFist = (hand == PunchHand.Right) ? fistRTransform : fistLTransform;
        if (punchFist == null) punchFist = fistRTransform != null ? fistRTransform : transform;

        float dir = mover != null ? mover.FacingDirection : 1f;
        Vector3 expPos = punchFist.position + new Vector3(dir * 0.35f, 0f, 0f);

        Color col = useBuffColor ? buffAuraColor : nonBuffMajinkenBurstColor;
        int dmg = useBuffColor ? buffBurstDamage : majinkenBaseBurstDamage;
        FighterEnergyBurst.Spawn(expPos, energyBurstRadius, dmg, 0.08f, AttackProperty.GuardBreak, col, burstAdditiveMaterial);
    }

    // セミチャ（Lv1）開始：ちょんとホップして急降下へ移行
    private void StartSemiDiveAttack(int finalDamage)
    {
        semiDivePhase = SemiDivePhase.Hopping;
        semiDiveTimer = semiHopDuration;
        pendingSemiDamage = finalDamage;
        currentActionDuration = 999f;

        FaceAwayFromWallIfSliding();

        if (anim != null && anim.HasState(0, Animator.StringToHash(semiDiveAnimName)))
        {
            anim.Play(semiDiveAnimName, 0, 0f);
        }

        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.FighterDiveHop);

        ApplyHitboxDamage(semiCharge.hand, finalDamage);
        ApplyHitboxHitStop(semiCharge.hand, useHitStop: true);
        if (mover != null)
        {
            mover.BeginCustomPhysics(true, true, true, false, new Vector2(0f, semiHopForce));
        }
    }

    // 急降下スマッシュのホップ → 真下落下 → 着地叩きつけ衝撃波の進行制御
    private void UpdateSemiDivePhase()
    {
        semiDiveTimer -= Time.deltaTime;

        switch (semiDivePhase)
        {
            case SemiDivePhase.Hopping:
                if (semiDiveTimer <= 0f)
                {
                    semiDivePhase = SemiDivePhase.Diving;
                    if (hitboxR != null) hitboxR.Activate();
                    if (mover != null) mover.SetCustomVelocity(new Vector2(0f, -Mathf.Abs(semiDiveSpeed)));
                    if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.FighterDive);
                }
                break;

            case SemiDivePhase.Diving:
                if (mover != null)
                {
                    mover.SetCustomVelocity(new Vector2(0f, -Mathf.Abs(semiDiveSpeed)));
                    if (mover.IsGrounded)
                    {
                        ExecuteSemiDiveLanding();
                    }
                }
                break;

            case SemiDivePhase.Landing:
                if (semiDiveTimer <= 0f)
                {
                    ReturnToIdle();
                }
                break;
        }
    }

    // 地面着地時の叩きつけ攻撃および超短射程衝撃波の発射
    private void ExecuteSemiDiveLanding()
    {
        semiDivePhase = SemiDivePhase.Landing;
        semiDiveTimer = semiPostLandDuration;

        if (mover != null)
        {
            mover.EndCustomPhysics(false, false);
            mover.ApplyRecovery(semiPostLandDuration);
            mover.transform.DOKill(complete: true);
            mover.transform.DOPunchPosition(Vector3.down * 0.12f, 0.1f, vibrato: 1);
        }

        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.FighterDiveLand);

        if (hitboxR != null) hitboxR.Activate();

        SpawnSemiShockwaves(pendingSemiDamage);
    }

    // セミチャ用・地面滑走型の小型衝撃波を生成
    private void SpawnSemiShockwaves(int dmg)
    {
        if (shockwavePrefab == null) return;

        float dir = mover != null ? mover.FacingDirection : 1f;
        float life = IsBuffActive ? buffShockwaveLifeTime : shockwaveLifeTime;
        Color? waveColor = IsBuffActive ? new Color(0.3f, 0.8f, 1f) : (Color?)null;

        SpawnSingleShockwave(dir, dmg, life, waveColor);

        if (IsBuffActive)
        {
            SpawnSingleShockwave(-dir, dmg, life, waveColor);
        }
    }

    // 指定方向へ1本の衝撃波を生成して発射
    private void SpawnSingleShockwave(float dir, int dmg, float life, Color? waveColor)
    {
        Vector3 spawnPos = transform.position + new Vector3(dir * 0.4f, -0.3f, 0f);
        GameObject waveObj = Instantiate(shockwavePrefab, spawnPos, Quaternion.identity);
        var wave = waveObj.GetComponent<GroundWave>();
        if (wave != null)
        {
            wave.LaunchCustom(dir, dmg, shockwaveSpeed, life, shockwaveScale, waveColor);
        }
    }

    // ヒットボックスへのダメージ適用（闘気纏い中はボーナス加算）
    private void ApplyHitboxDamage(PunchHand hand, int dmg)
    {
        int finalDamage = dmg + (IsBuffActive ? buffBonusDamage : 0);

        if ((hand == PunchHand.Left || hand == PunchHand.Both) && hitboxL != null)
        {
            hitboxL.SetDamage(finalDamage);
        }
        if ((hand == PunchHand.Right || hand == PunchHand.Both) && hitboxR != null)
        {
            hitboxR.SetDamage(finalDamage);
        }
    }

    // ヒットボックスへのヒットストップ有無適用
    private void ApplyHitboxHitStop(PunchHand hand, bool useHitStop)
    {
        if ((hand == PunchHand.Left || hand == PunchHand.Both) && hitboxL != null)
        {
            hitboxL.SetHitStopDuration(useHitStop ? hitboxL.DefaultHitStopDuration : 0f);
        }
        if ((hand == PunchHand.Right || hand == PunchHand.Both) && hitboxR != null)
        {
            hitboxR.SetHitStopDuration(useHitStop ? hitboxR.DefaultHitStopDuration : 0f);
        }
    }

    // 闘気纏い中の拳コライダーサイズ倍率とヒットエフェクト色を反映（手の見た目の大きさは変えない）
    private void ApplyBuffHitboxScale(bool active)
    {
        float mult = active ? buffHitboxScaleMultiplier : 1f;
        Color? effectCol = active ? Color.Lerp(buffAuraColor, Color.white, 0.2f) : (Color?)null;

        if (hitboxL != null)
        {
            hitboxL.SetColliderScaleMultiplier(mult);
            hitboxL.SetEffectColor(effectCol);
        }
        if (hitboxR != null)
        {
            hitboxR.SetColliderScaleMultiplier(mult);
            hitboxR.SetEffectColor(effectCol);
        }
    }

    // 待機姿勢への復帰および固有状態のクリーンアップ
    protected override void OnReturnToIdle()
    {
        bool hadCustomMove = (semiDivePhase != SemiDivePhase.None) ||
                             (dashKickPhase != DashKickPhase.None) ||
                             (miniComboPhase != MiniComboPhase.None);

        semiDivePhase = SemiDivePhase.None;
        semiDiveTimer = 0f;
        dashKickPhase = DashKickPhase.None;
        dashKickTimer = 0f;
        miniComboPhase = MiniComboPhase.None;
        miniComboTimer = 0f;
        hasLastTrailL = false;
        hasLastTrailR = false;

        if (mover != null && hadCustomMove)
        {
            mover.EndCustomPhysics(mover.IsGrounded, false);
        }

        if (isDashKickContactImmune)
        {
            isDashKickContactImmune = false;
            if (playerHealth != null) playerHealth.IsContactDamageImmune = false;
        }

        if (isMiniComboInvincible)
        {
            isMiniComboInvincible = false;
            if (playerHealth != null) playerHealth.SetContinuousActionInvincible(false);
        }

        Color? currentEffectColor = CurrentHitEffectColor;

        if (hitboxL != null)
        {
            hitboxL.SetHitStopDuration(hitboxL.DefaultHitStopDuration);
            hitboxL.SetEffectColor(currentEffectColor);
            hitboxL.SetIgnoreInvincible(false);
            hitboxL.SetCustomInvincibleTime(-1f);
            hitboxL.SetAttackProperty(AttackProperty.Normal);
            hitboxL.SetLaunchOnHit(false, Vector2.zero);
            hitboxL.Deactivate();
        }
        if (hitboxR != null)
        {
            hitboxR.SetHitStopDuration(hitboxR.DefaultHitStopDuration);
            hitboxR.SetEffectColor(currentEffectColor);
            hitboxR.SetIgnoreInvincible(false);
            hitboxR.SetCustomInvincibleTime(-1f);
            hitboxR.SetAttackProperty(AttackProperty.Normal);
            hitboxR.SetLaunchOnHit(false, Vector2.zero);
            hitboxR.Deactivate();
        }

        ForceResetToIdle();
    }

    // 攻撃中断時の予約Tween・無敵・カウンター停止
    protected override void OnCancelAttack()
    {
        majinkenExplosionTween?.Kill();
        EndMajinkenAuraPulse();
        isWaitingShoryuApexExplosion = false;
        dashKickPhase = DashKickPhase.None;
        miniComboPhase = MiniComboPhase.None;
        if (playerHealth != null) playerHealth.CancelActionInvincible();
        if (fighterCounter != null) fighterCounter.CancelCounter();
    }

    // アイドル姿勢への強制リセット
    private void ForceResetToIdle()
    {
        if (anim != null && gameObject.activeInHierarchy)
        {
            anim.Play("Fighter_Idle", 0, 0f);
            anim.Update(0f);
        }

        if (fistLTransform != null)
        {
            fistLTransform.localPosition = defaultPosL;
            fistLTransform.localRotation = defaultRotL;
        }
        if (fistRTransform != null)
        {
            fistRTransform.localPosition = defaultPosR;
            fistRTransform.localRotation = defaultRotR;
        }
    }

    // 拳のチャージ発光および闘気纏い点滅の更新
    protected override void UpdateGlowColor()
    {
        if (fistRSr == null) return;

        if (IsBuffActive && currentChargeLevel == 0)
        {
            float blinkSpeed = IsBuffExpiring ? 24f : 8f;
            Color auraColor = IsBuffExpiring ? new Color(0.85f, 0.95f, 1f) : new Color(0.3f, 0.7f, 1f);
            float auraBlink = Mathf.PingPong(Time.time * blinkSpeed, 1f);
            fistRSr.color = Color.Lerp(originalFistColor, auraColor, auraBlink);
            return;
        }

        ApplyStandardGlowColor(fistRSr, originalFistColor);
    }

    // 拳カラーのリセット
    protected override void OnResetChargeVisual()
    {
        if (fistRSr != null) fistRSr.color = originalFistColor;
    }

    // 左右拳の波動オーラパーティクルとオーラ膜を確保し、拳の背面レイヤーへ配置
    private void EnsureAndConfigureAuraParticles()
    {
        if (fistLTransform != null)
        {
            if (buffFlameL == null) buffFlameL = CreateAuraParticleObject(fistLTransform, "KiAura_L");
            else buffFlameL.transform.SetParent(fistLTransform, false);
            buffFlameL.transform.localPosition = Vector3.zero;
            ConfigureKiStyleAuraParticle(buffFlameL, fistLSr);

            if (auraHaloL == null) auraHaloL = CreateAuraHaloObject(fistLTransform, fistLSr, "KiAuraHalo_L");
        }

        if (fistRTransform != null)
        {
            if (buffFlameR == null) buffFlameR = CreateAuraParticleObject(fistRTransform, "KiAura_R");
            else buffFlameR.transform.SetParent(fistRTransform, false);
            buffFlameR.transform.localPosition = Vector3.zero;
            ConfigureKiStyleAuraParticle(buffFlameR, fistRSr);

            if (auraHaloR == null) auraHaloR = CreateAuraHaloObject(fistRTransform, fistRSr, "KiAuraHalo_R");
        }
    }

    // 拳の背後に纏う蒼い波動オーラ膜を生成
    private SpriteRenderer CreateAuraHaloObject(Transform parentFist, SpriteRenderer fistSr, string objName)
    {
        GameObject obj = new GameObject(objName);
        obj.transform.SetParent(parentFist, false);
        obj.transform.localPosition = Vector3.zero;
        obj.transform.localScale = Vector3.one * 2.0f;

        var sr = obj.AddComponent<SpriteRenderer>();
        sr.sprite = GetAuraGlowSprite();
        sr.color = new Color(buffAuraColor.r, buffAuraColor.g, buffAuraColor.b, 0.65f);
        if (burstAdditiveMaterial != null) sr.sharedMaterial = burstAdditiveMaterial;
        else if (fistSr != null && fistSr.sharedMaterial != null) sr.sharedMaterial = fistSr.sharedMaterial;

        if (fistSr != null)
        {
            sr.sortingLayerID = fistSr.sortingLayerID;
            sr.sortingOrder = fistSr.sortingOrder - 2;
        }
        else
        {
            sr.sortingOrder = 8;
        }

        sr.enabled = false;
        return sr;
    }

    // 拳の子として波動オーラ用ParticleSystemオブジェクトを自動生成
    private ParticleSystem CreateAuraParticleObject(Transform parentFist, string objName)
    {
        GameObject psObj = new GameObject(objName);
        psObj.transform.SetParent(parentFist, false);
        psObj.transform.localPosition = Vector3.zero;
        psObj.transform.localRotation = Quaternion.identity;
        psObj.transform.localScale = Vector3.one;
        return psObj.AddComponent<ParticleSystem>();
    }

    // KiBulletと同じ揺らめく蒼グラデーション粒子を拳の背面レイヤーへ適用
    private void ConfigureKiStyleAuraParticle(ParticleSystem ps, SpriteRenderer fistSr)
    {
        if (ps == null) return;

        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 1f;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.16f, 0.28f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.42f * buffAuraScale, 0.72f * buffAuraScale);
        main.startColor = Color.Lerp(buffAuraColor, Color.white, 0.28f);

        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 52f;

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.26f * buffAuraScale;

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.75f;
        noise.frequency = 3.5f;
        noise.scrollSpeed = 2.0f;

        var colorOverLife = ps.colorOverLifetime;
        colorOverLife.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new GradientColorKey[]
            {
                new GradientColorKey(Color.Lerp(buffAuraColor, Color.white, 0.45f), 0f),
                new GradientColorKey(buffAuraColor, 1f)
            },
            new GradientAlphaKey[]
            {
                new GradientAlphaKey(0.85f, 0f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        colorOverLife.color = new ParticleSystem.MinMaxGradient(grad);

        var sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.1f)));

        var texAnim = ps.textureSheetAnimation;
        texAnim.enabled = true;
        texAnim.mode = ParticleSystemAnimationMode.Sprites;
        if (texAnim.spriteCount == 0)
        {
            texAnim.AddSprite(GetAuraGlowSprite());
        }

        var psRenderer = ps.GetComponent<ParticleSystemRenderer>();
        if (psRenderer != null)
        {
            psRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            if (burstAdditiveMaterial != null) psRenderer.sharedMaterial = burstAdditiveMaterial;
            else if (fistSr != null && fistSr.sharedMaterial != null) psRenderer.sharedMaterial = fistSr.sharedMaterial;

            if (fistSr != null)
            {
                psRenderer.sortingLayerID = fistSr.sortingLayerID;
                psRenderer.sortingOrder = fistSr.sortingOrder - 1;
            }
            else
            {
                psRenderer.sortingOrder = 9;
            }
        }
    }

    // 闘気覚醒バフ用の手元波動オーラ・オーラ膜の表示切り替え
    private void SetBuffFlamesActive(bool active)
    {
        UpdateSingleFlame(buffFlameL, active);
        UpdateSingleFlame(buffFlameR, active);
        if (auraHaloL != null) auraHaloL.enabled = active;
        if (auraHaloR != null) auraHaloR.enabled = active;
    }

    // 個別オーラパーティクルの再生・停止制御
    private void UpdateSingleFlame(ParticleSystem flame, bool active)
    {
        if (flame == null) return;
        if (active)
        {
            if (!flame.isPlaying)
            {
                flame.Clear(true);
                flame.Play(true);
            }
        }
        else
        {
            flame.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    // 波動オーラ・発光球用のぼかし円スプライト生成
    private static Sprite GetAuraGlowSprite()
    {
        if (cachedAuraGlowSprite != null) return cachedAuraGlowSprite;

        int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        float center = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - center) / center;
                float dy = (y - center) / center;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.45f, 1.0f, dist));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        tex.Apply();

        cachedAuraGlowSprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
        return cachedAuraGlowSprite;
    }
}