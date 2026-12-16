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
/// ダッシュ飛び蹴り・サブ専用3段（ミニ昇竜落下）・闘気纏いバフ管理に特化。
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

    [Header("ダッシュ攻撃：飛び蹴り設定")]
    [SerializeField] private string dashAttackAnimName = "Fighter_DashAttack";
    [SerializeField] private int dashAttackDamage = 3;
    [SerializeField] private float dashKickHopSpeedX = 8f;
    [SerializeField] private float dashKickHopForceY = 7.5f;
    [SerializeField] private float dashKickHopDuration = 0.09f;
    [SerializeField] private float dashKickSpeedX = 22f;
    [SerializeField] private float dashKickFallSpeedY = 3.2f;
    [SerializeField] private float dashKickMaxDuration = 0.22f;

    [Header("爆発エフェクトプレハブ")]
    [SerializeField] private GameObject explosionPrefab;
    [SerializeField] private GameObject miniExplosionPrefab;
    [Tooltip("5段目アッパーの終わり際に爆発を遅らせる時間（秒）")]
    [SerializeField] private float finisherExplosionDelay = 0.18f;
    [Tooltip("バフ終了の何秒前から拳を高速点滅させるか")]
    [SerializeField] private float buffExpiringWarningTime = 2.0f;

    [Header("闘気覚醒：手元の炎エフェクト")]
    [SerializeField] private ParticleSystem buffFlameL;
    [SerializeField] private ParticleSystem buffFlameR;

    [Header("サブバランス専用：空中ボディブロー設定")]
    [SerializeField] private string airBlowAnimName = "Fighter_AirBlow";
    [SerializeField] private int airBlowDamage = 2;
    [SerializeField] private float airBlowDuration = 0.16f;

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
    private Tween finisherExplosionTween;
    private Tween majinkenExplosionTween;

    private Transform fistLTransform;
    private Transform fistRTransform;
    private Vector3 defaultPosL, defaultPosR;
    private Quaternion defaultRotL, defaultRotR;
    private SpriteRenderer fistRSr;
    private Color originalFistColor = Color.white;

    public bool IsBuffActive => buffTimer > 0f;
    public bool IsBuffExpiring => buffTimer > 0f && buffTimer <= buffExpiringWarningTime;
    public override bool IsAttacking => isAttacking || (fighterCounter != null && fighterCounter.IsExecutingCounter);
    protected override int MaxComboStep => (gearManager != null && gearManager.IsSubFighter) ? 3 : 5;
    protected override float ComboChainDelay => 0.08f;
    protected override bool IsInSpecialPhase => semiDivePhase != SemiDivePhase.None || dashKickPhase != DashKickPhase.None || miniComboPhase != MiniComboPhase.None;
    protected override bool IsSelfBusy => isAttacking || IsInSpecialPhase;

    // 拳パーツキャッシュ・FighterCounter初期化・サブギア監視登録
    protected override void OnAwake()
    {
        if (hitboxL != null)
        {
            fistLTransform = hitboxL.transform;
            defaultPosL = fistLTransform.localPosition;
            defaultRotL = fistLTransform.localRotation;
        }
        if (hitboxR != null)
        {
            fistRTransform = hitboxR.transform;
            defaultPosR = fistRTransform.localPosition;
            defaultRotR = fistRTransform.localRotation;
            fistRSr = hitboxR.GetComponent<SpriteRenderer>();
            if (fistRSr != null) originalFistColor = fistRSr.color;
        }

        fighterCounter = GetComponent<FighterCounter>();
        if (fighterCounter == null) fighterCounter = gameObject.AddComponent<FighterCounter>();
        fighterCounter.Initialize(anim, mover, playerHealth, playerInput, hitboxL, explosionPrefab, ForceResetToIdle);

        SetBuffFlamesActive(false);

        if (gearManager != null)
        {
            gearManager.OnSubGearChanged += HandleSubGearChanged;
        }
    }

    // 破棄時の予約Tween停止・サブギア監視解除
    protected override void OnCustomDestroy()
    {
        finisherExplosionTween?.Kill();
        majinkenExplosionTween?.Kill();
        if (gearManager != null)
        {
            gearManager.OnSubGearChanged -= HandleSubGearChanged;
        }
    }

    // 無効化時の状態停止
    protected override void OnCustomDisable()
    {
        finisherExplosionTween?.Kill();
        majinkenExplosionTween?.Kill();
        isWaitingShoryuApexExplosion = false;
        dashKickPhase = DashKickPhase.None;
        miniComboPhase = MiniComboPhase.None;
        isMiniComboInvincible = false;
        if (playerHealth != null) playerHealth.CancelActionInvincible();
    }

    // 有効化時に待機姿勢リセットとバフ炎再開
    void OnEnable()
    {
        isWaitingShoryuApexExplosion = false;
        ForceResetToIdle();
        ResetCharge();
        SetBuffFlamesActive(IsBuffActive);
    }

    // サブギアがアーマー以外へ切り替わったら闘気纏いバフを即座に強制終了
    private void HandleSubGearChanged(GearType subGear)
    {
        if (subGear != GearType.Armor && IsBuffActive)
        {
            EndAuraBuff();
        }
    }

    // 闘気纏いバフの強制終了および炎・発光の解除
    private void EndAuraBuff()
    {
        buffTimer = 0f;
        isWaitingShoryuApexExplosion = false;
        SetBuffFlamesActive(false);
        UpdateGlowColor();
    }

    // 闘気覚醒バフタイマーの開始と手元炎の点火
    public void ActivateAuraBuff(float duration)
    {
        buffTimer = duration;
        SetBuffFlamesActive(true);
    }

    // バフ時間・非チャージ発光・昇竜てっぺん爆発の毎フレーム監視
    protected override void OnPreUpdate()
    {
        if (buffTimer > 0f)
        {
            buffTimer -= Time.deltaTime;
            if (buffTimer <= 0f)
            {
                EndAuraBuff();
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
                SpawnBuffExplosion(PunchHand.Left, isFinisher: true, scaleMultiplier: 1.85f);
            }
        }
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

    // 飛び蹴りのホップ ➔ 斜め下キック突進 ➔ 着地/時間終了の制御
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

                    if (IsBuffActive)
                    {
                        SpawnBuffExplosion(PunchHand.Right, isFinisher: false, scaleMultiplier: 1.25f);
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

    // サブバランス専用：空中ボディブロー
    protected override void PerformAirSpecial()
    {
        isAttacking = true;
        actionTimer = 0f;
        currentActionDuration = airBlowDuration;
        hasBufferedNextAttack = false;

        FaceAwayFromWallIfSliding();
        PlayAnimOrFallback(airBlowAnimName, "Fighter_Punch1");
        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.FighterPunch);

        ApplyHitboxDamage(PunchHand.Right, airBlowDamage);
        ApplyHitboxHitStop(PunchHand.Right, useHitStop: false);
        if (hitboxR != null) hitboxR.SetAttackProperty(AttackProperty.Normal);

        if (IsBuffActive)
        {
            SpawnBuffExplosion(PunchHand.Right, isFinisher: false, scaleMultiplier: 1.15f);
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

        if (IsBuffActive)
        {
            if (comboStep == 5)
            {
                finisherExplosionTween?.Kill();
                finisherExplosionTween = DOVirtual.DelayedCall(finisherExplosionDelay, () =>
                {
                    if (IsBuffActive)
                    {
                        SpawnBuffExplosion(data.hand, isFinisher: true, scaleMultiplier: 1.65f);
                    }
                });
            }
            else
            {
                SpawnBuffExplosion(data.hand, isFinisher: false, scaleMultiplier: 1.15f);
            }
        }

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

        if (IsBuffActive)
        {
            SpawnBuffExplosion(PunchHand.Right, isFinisher: false, scaleMultiplier: 1.15f);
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

    // 3段目の進行制御：ミニ昇竜上昇 ➔ 落下パンチ ➔ 着地バックホップ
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
                        if (IsBuffActive)
                        {
                            SpawnBuffExplosion(PunchHand.Right, isFinisher: true, scaleMultiplier: 1.55f);
                        }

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
                if (majinkenExplosionDelay <= 0f)
                {
                    SpawnMajinkenExplosion(data.hand);
                }
                else
                {
                    bool useBuffed = IsBuffActive;
                    majinkenExplosionTween = DOVirtual.DelayedCall(majinkenExplosionDelay, () =>
                    {
                        if (!gameObject.activeInHierarchy) return;
                        SpawnMajinkenExplosion(data.hand, useBuffed || IsBuffActive);
                    });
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
            hitboxL.SetCustomInvincibleTime(-1f);
            hitboxL.SetAttackProperty(AttackProperty.GuardBreak);
        }
        if (hitboxR != null)
        {
            hitboxR.SetIgnoreInvincible(true);
            hitboxR.SetCustomInvincibleTime(-1f);
            hitboxR.SetAttackProperty(AttackProperty.GuardBreak);
        }
    }

    // 魔神拳の現在の拳先位置に大爆発を生成
    private void SpawnMajinkenExplosion(PunchHand hand, bool forceBuffed = false)
    {
        if (explosionPrefab == null) return;

        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.Explosion);

        Transform punchFist = (hand == PunchHand.Right) ? fistRTransform : fistLTransform;
        if (punchFist == null) punchFist = fistRTransform != null ? fistRTransform : transform;

        float dir = mover != null ? mover.FacingDirection : 1f;
        Vector3 expPos = punchFist.position + new Vector3(dir * 0.35f, 0f, 0f);
        GameObject exp = Instantiate(explosionPrefab, expPos, Quaternion.identity);

        if (forceBuffed || IsBuffActive)
        {
            var fe = exp.GetComponent<FighterExplosion>();
            if (fe != null)
            {
                fe.SetupCustom(2, 0.08f, true, -1f, AttackProperty.GuardBreak, 1.85f, new Color(0.25f, 0.78f, 1f));
            }
        }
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

    // 急降下スマッシュのホップ ➔ 真下落下 ➔ 着地叩きつけ衝撃波の進行制御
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

        if (IsBuffActive)
        {
            SpawnBuffExplosion(semiCharge.hand, isFinisher: false, scaleMultiplier: 1.25f);
        }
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

    // 闘気纏い時の範囲補強用・蒼い爆風を生成
    private void SpawnBuffExplosion(PunchHand hand, bool isFinisher, float scaleMultiplier)
    {
        GameObject prefabToSpawn = isFinisher
            ? (explosionPrefab != null ? explosionPrefab : miniExplosionPrefab)
            : (miniExplosionPrefab != null ? miniExplosionPrefab : explosionPrefab);
        if (prefabToSpawn == null) return;

        Transform fist = (hand == PunchHand.Right) ? fistRTransform : fistLTransform;
        if (fist == null) fist = transform;

        float dir = mover != null ? mover.FacingDirection : 1f;
        Vector3 spawnPos = fist.position + new Vector3(dir * 0.45f, 0f, 0f);

        GameObject expObj = Instantiate(prefabToSpawn, spawnPos, Quaternion.identity);
        var fe = expObj.GetComponent<FighterExplosion>();
        if (fe != null)
        {
            Color blueAura = new Color(0.25f, 0.78f, 1f);
            if (isFinisher)
            {
                fe.SetupCustom(2, 0.06f, true, -1f, AttackProperty.GuardBreak, scaleMultiplier, blueAura);
            }
            else
            {
                fe.SetupCustom(1, 0f, false, 0.05f, AttackProperty.Normal, scaleMultiplier, blueAura);
            }
        }
    }

    // ヒットボックスのダメージ適用
    private void ApplyHitboxDamage(PunchHand hand, int dmg)
    {
        if ((hand == PunchHand.Left || hand == PunchHand.Both) && hitboxL != null)
        {
            hitboxL.SetDamage(dmg);
        }
        if ((hand == PunchHand.Right || hand == PunchHand.Both) && hitboxR != null)
        {
            hitboxR.SetDamage(dmg);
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

        if (hitboxL != null)
        {
            hitboxL.SetHitStopDuration(hitboxL.DefaultHitStopDuration);
            hitboxL.SetIgnoreInvincible(false);
            hitboxL.SetCustomInvincibleTime(-1f);
            hitboxL.SetAttackProperty(AttackProperty.Normal);
            hitboxL.SetLaunchOnHit(false, Vector2.zero);
            hitboxL.Deactivate();
        }
        if (hitboxR != null)
        {
            hitboxR.SetHitStopDuration(hitboxR.DefaultHitStopDuration);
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
        finisherExplosionTween?.Kill();
        majinkenExplosionTween?.Kill();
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

    // 闘気覚醒バフ用の手元炎パーティクルの表示切り替え
    private void SetBuffFlamesActive(bool active)
    {
        UpdateSingleFlame(buffFlameL, active);
        UpdateSingleFlame(buffFlameR, active);
    }

    // 個別炎パーティクルの再生・停止制御
    private void UpdateSingleFlame(ParticleSystem flame, bool active)
    {
        if (flame == null) return;
        if (active)
        {
            if (!flame.isPlaying) flame.Play(true);
        }
        else
        {
            flame.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }
}