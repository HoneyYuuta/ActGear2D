using System;
using UnityEngine;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ファイター×ファイターの「ジャスト回避・スロー演出・瞬動カウンター」を統括するクラス。
/// 
/// 主な担当機能：
/// 1. ジャスト回避成立時のスローモーション制御（Time.timeScale）とオーバーレイUI表示
/// 2. 敵コライダー幅および周囲の壁を考慮した安全間合いの算出（壁埋まり防止）
/// 3. 等速瞬動（DOMove Linear）からのカウンターアッパー（盾破壊・無敵貫通・大爆発）
/// 4. カウンター後隙ポーズ維持と無敵・接触免疫の安全解除
/// =========================================================================================
/// </summary>
public class FighterCounter : MonoBehaviour
{
    [Header("瞬動カウンター設定")]
    [SerializeField] private int counterDamage = 7;
    [SerializeField] private float slowMotionDuration = 0.45f;
    [SerializeField] private float counterRushSpeed = 22f;
    [SerializeField] private LayerMask groundLayer;

    private Animator anim;
    private PlayerMover mover;
    private PlayerHealth playerHealth;
    private IPlayerInput playerInput;
    private AttackHitbox hitboxL;
    private GameObject explosionPrefab;
    private Action onCounterFinished;

    private bool isInCounterWindow = false;
    private float counterTimer = 0f;
    private Transform counterTarget;
    private bool isExecutingCounter = false;
    private bool isHoldingCounterPose = false;
    private float holdingPoseTimer = 0f;

    public bool IsInCounterWindow => isInCounterWindow;
    public bool IsExecutingCounter => isExecutingCounter;
    public bool IsInCounterOrExecuting => isInCounterWindow || isExecutingCounter;

    // グラウンドレイヤーの既定値確保
    void Awake()
    {
        if (groundLayer == 0) groundLayer = LayerMask.GetMask("Ground");
    }

    // FighterCombatから共有コンポーネント参照を受け取る
    public void Initialize(
        Animator animator,
        PlayerMover playerMover,
        PlayerHealth health,
        IPlayerInput input,
        AttackHitbox leftHitbox,
        GameObject explosion,
        Action onFinishedCallback)
    {
        anim = animator;
        mover = playerMover;
        playerHealth = health;
        playerInput = input;
        hitboxL = leftHitbox;
        explosionPrefab = explosion;
        onCounterFinished = onFinishedCallback;
    }

    // スロー受付中の攻撃入力およびカウンター後隙の経過監視
    void Update()
    {
        if (PauseManager.IsPaused || GearManager.IsQuickSwapOpen) return;
        if (isInCounterWindow)
        {
            counterTimer -= Time.unscaledDeltaTime;

            if (playerInput != null && playerInput.AttackPressed)
            {
                ExecuteShundoCounter();
                return;
            }

            if (counterTimer <= 0f)
            {
                EndCounterWindow();
            }
            return;
        }

        if (isHoldingCounterPose)
        {
            holdingPoseTimer -= Time.deltaTime;
            if (holdingPoseTimer <= 0f)
            {
                FinishCounter();
            }
        }
    }

    // 見切り成功時のスロー演出開始
    public void TriggerJustEvadeSuccess(Transform target)
    {
        isInCounterWindow = true;
        counterTimer = slowMotionDuration;
        counterTarget = target;

        Time.timeScale = 0.15f;

        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.PlaySE(SoundType.JustEvade);
            SoundManager.Instance.SetSlowMotionAudio(true);
        }

        if (JustEvadeOverlayUI.Instance != null)
        {
            JustEvadeOverlayUI.Instance.ShowJustEvadeOverlay();
        }
    }

    // スリットを開いて敵の間合いへ等速瞬動しカウンターアッパーを叩き込む
    private void ExecuteShundoCounter()
    {
        if (mover == null) return;

        isInCounterWindow = false;
        isExecutingCounter = true;
        isHoldingCounterPose = false;

        Transform playerRoot = mover.transform;
        Vector3 targetPos = (counterTarget != null) ? counterTarget.position : (playerRoot.position + Vector3.right * mover.FacingDirection * 2f);

        if (JustEvadeOverlayUI.Instance != null)
        {
            JustEvadeOverlayUI.Instance.OpenSlitTowardsTarget(playerRoot.position, targetPos, 0.2f);
        }

        Time.timeScale = 1f;

        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.SetSlowMotionAudio(false);
            SoundManager.Instance.PlaySE(SoundType.ShundoCounter);
        }

        Vector3 chosenPos = CalculateSafeCounterPosition(playerRoot.position, targetPos);
        float distance = Vector3.Distance(playerRoot.position, chosenPos);
        float rushDuration = Mathf.Clamp(distance / counterRushSpeed, 0.05f, 0.09f);

        // カウンター突進〜アッパー後隙終了まで完全無敵を付与
        if (playerHealth != null)
        {
            playerHealth.TriggerInvincible(rushDuration + 0.6f);
            playerHealth.IsContactDamageImmune = true;
        }

        var rb = mover.GetComponent<Rigidbody2D>();
        if (rb != null) rb.linearVelocity = Vector2.zero;

        playerRoot.DOKill();
        playerRoot.DOMove(chosenPos, rushDuration).SetEase(Ease.Linear).OnComplete(() =>
        {
            float facingToEnemy = Mathf.Sign(targetPos.x - chosenPos.x);
            mover.transform.localScale = new Vector3(facingToEnemy, 1f, 1f);

            if (anim != null) anim.Play("Fighter_Punch5", 0, 0f);
            if (hitboxL != null)
            {
                hitboxL.SetDamage(counterDamage);
                hitboxL.SetIgnoreInvincible(true);
                hitboxL.SetCustomInvincibleTime(-1f);
                hitboxL.SetAttackProperty(AttackProperty.GuardBreak);
            }

            if (counterTarget != null)
            {
                var targetRb = counterTarget.GetComponent<Rigidbody2D>();
                if (targetRb != null) targetRb.linearVelocity = Vector2.zero;

                var enemy = counterTarget.GetComponent<EnemyBase>();
                if (enemy != null)
                {
                    Collider2D targetCol = counterTarget.GetComponent<Collider2D>();
                    Vector2 effectPos = (targetCol != null) ? targetCol.ClosestPoint(playerRoot.position) : (Vector2)counterTarget.position;
                    enemy.TakeDamage(counterDamage, hitStop: 0.2f, ignoreInvincible: true, -1f, playerRoot.position, AttackProperty.GuardBreak, effectPos);
                }

                if (explosionPrefab != null)
                {
                    Instantiate(explosionPrefab, counterTarget.position, Quaternion.identity);
                }
            }

            isHoldingCounterPose = true;
            holdingPoseTimer = 0.4f;
            mover.ApplyRecovery(0.4f);
        });
    }

    // 敵のコライダーサイズと壁位置から重ならない理想の間合いを算出
    private Vector3 CalculateSafeCounterPosition(Vector3 myPos, Vector3 targetPos)
    {
        float inputX = playerInput != null ? playerInput.MoveInput : 0f;
        float desiredSide = (Mathf.Abs(inputX) > 0.1f) ? Mathf.Sign(inputX) : ((myPos.x < targetPos.x) ? -1f : 1f);

        float enemyHalfWidth = 0.5f;
        if (counterTarget != null)
        {
            var targetCol = counterTarget.GetComponent<Collider2D>();
            if (targetCol != null)
            {
                enemyHalfWidth = targetCol.bounds.extents.x;
            }
        }

        float actualOffset = enemyHalfWidth + 0.65f;
        float checkDist = actualOffset + 0.3f;
        RaycastHit2D hitLeft = Physics2D.Raycast(targetPos, Vector2.left, checkDist, groundLayer);
        RaycastHit2D hitRight = Physics2D.Raycast(targetPos, Vector2.right, checkDist, groundLayer);

        bool isLeftBlocked = hitLeft.collider != null;
        bool isRightBlocked = hitRight.collider != null;

        if (desiredSide < 0 && isLeftBlocked && !isRightBlocked) desiredSide = 1f;
        else if (desiredSide > 0 && isRightBlocked && !isLeftBlocked) desiredSide = -1f;

        return targetPos + new Vector3(desiredSide * actualOffset, 0f, 0f);
    }

    // スロー受付タイムアウト・キャンセル時の終了処理
    private void EndCounterWindow()
    {
        if (!isInCounterWindow) return;

        isInCounterWindow = false;
        counterTimer = 0f;
        PauseManager.RestoreTimeScaleSafely(1f);

        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.SetSlowMotionAudio(false);
        }

        if (JustEvadeOverlayUI.Instance != null)
        {
            JustEvadeOverlayUI.Instance.HideOverlay();
        }
    }

    // カウンター実行完了時のポーズ解除および状態リセット
    private void FinishCounter()
    {
        isExecutingCounter = false;
        isHoldingCounterPose = false;
        holdingPoseTimer = 0f;

        if (JustEvadeOverlayUI.Instance != null)
        {
            JustEvadeOverlayUI.Instance.FadeOutAndHide(0.15f);
        }
        if (playerHealth != null)
        {
            playerHealth.IsContactDamageImmune = false;
        }
        if (hitboxL != null)
        {
            hitboxL.SetIgnoreInvincible(false);
            hitboxL.SetCustomInvincibleTime(-1f);
            hitboxL.SetAttackProperty(AttackProperty.Normal);
            hitboxL.Deactivate();
        }

        onCounterFinished?.Invoke();
    }

    // 外部（ギア変更やキャンセル）からの強制中断
    public void CancelCounter()
    {
        if (mover != null) mover.transform.DOKill();
        EndCounterWindow();

        if (isExecutingCounter || isHoldingCounterPose)
        {
            FinishCounter();
        }
    }
}