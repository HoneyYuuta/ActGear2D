using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ゲーム本編のポーズ状態・時間停止・再開・リトライ／タイトル遷移・E缶使用を統括するクラス。
/// 
/// 主な担当機能：
/// 1. Escキー／ゲームパッドStartボタンによるポーズの開閉トグル
/// 2. ポーズ前のTime.timeScale（スロー演出等）の保持と、ポーズ解除時の正確な復元
/// 3. HitStopManagerからのタイムスケール復元要求の安全な吸収
/// 4. クリア演出・ゲームオーバー中のポーズ禁止ロック制御
/// 5. E缶使用（HP全回復）、中間リトライ、最初からのリスタート、タイトル復帰の実行
/// =========================================================================================
/// </summary>
public class PauseManager : MonoBehaviour
{
    [Header("シーン・UI設定")]
    [SerializeField] private string titleSceneName = "TitleScene";
    [Tooltip("ステップ3で作成するポーズ画面UIの親パネル（未設定でも停止機能は動作）")]
    [SerializeField] private GameObject pauseMenuRoot;
    [SerializeField] private PauseMenuUI pauseMenuUI;

    public static PauseManager Instance { get; private set; }
    public static bool IsPaused { get; private set; }

    public event Action<bool> OnPauseStateChanged;

    private float savedTimeScale = 1f;
    private bool isPauseLocked = false;
    private PlayerHealth playerHealth;

    // シングルトン初期化およびポーズ状態リセット
    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        IsPaused = false;
        isPauseLocked = false;

        if (pauseMenuUI == null && pauseMenuRoot != null)
        {
            pauseMenuUI = pauseMenuRoot.GetComponent<PauseMenuUI>();
        }
        if (pauseMenuRoot != null)
        {
            pauseMenuRoot.SetActive(false);
        }
    }

    // プレイヤー参照の取得
    void Start()
    {
        playerHealth = FindAnyObjectByType<PlayerHealth>();
    }

    // 破棄時のタイムスケール・ポーズフラグ安全リセット
    void OnDestroy()
    {
        if (Instance == this)
        {
            IsPaused = false;
            Time.timeScale = 1f;
            Instance = null;
        }
    }

    // 固定キー（Esc / Start）によるポーズ開閉・戻る入力監視
    void Update()
    {
        if (isPauseLocked) return;
        if (playerHealth != null && playerHealth.CurrentHp <= 0) return;

        bool escPressed = (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame);
        bool startPressed = (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);

        if (IsPaused)
        {
            if (pauseMenuUI != null && pauseMenuUI.IsCapturingInput) return;

            if (escPressed)
            {
                if (pauseMenuUI != null && pauseMenuUI.HandleCancelOrBack()) return;
                ClosePause();
                return;
            }

            if (startPressed)
            {
                ClosePause();
                return;
            }
        }
        else if (escPressed || startPressed)
        {
            OpenPause();
        }
    }

    // ポーズの開閉切り替え
    public void TogglePause()
    {
        if (IsPaused) ClosePause();
        else OpenPause();
    }

    // ポーズを開く（現在のtimeScaleを退避して完全停止）
    public void OpenPause()
    {
        if (IsPaused || isPauseLocked) return;

        savedTimeScale = (Time.timeScale > 0f) ? Time.timeScale : 1f;
        IsPaused = true;
        Time.timeScale = 0f;

        if (pauseMenuRoot != null) pauseMenuRoot.SetActive(true);
        if (pauseMenuUI != null) pauseMenuUI.OnPauseOpened();
        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.ButtonClick);

        OnPauseStateChanged?.Invoke(true);
    }

    // ポーズを閉じる（退避していたtimeScaleへ復帰）
    public void ClosePause()
    {
        if (!IsPaused) return;

        IsPaused = false;
        Time.timeScale = savedTimeScale;

        if (pauseMenuUI != null) pauseMenuUI.OnPauseClosed();
        if (pauseMenuRoot != null) pauseMenuRoot.SetActive(false);
        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.ButtonClick);

        OnPauseStateChanged?.Invoke(false);
    }

    // クリア演出中・ゲームオーバー中などにポーズ開閉を禁止する
    public void SetPauseLocked(bool locked)
    {
        isPauseLocked = locked;
        if (locked && IsPaused)
        {
            ClosePause();
        }
    }

    // HitStopManager終了時など、ポーズ中であれば再開先タイムスケールのみ更新する
    public static void RestoreTimeScaleSafely(float targetScale)
    {
        if (IsPaused && Instance != null)
        {
            Instance.savedTimeScale = targetScale;
        }
        else
        {
            Time.timeScale = targetScale;
        }
    }

    // E缶を1個消費してHPを全回復する（使用成功ならtrue）
    public bool TryUseETank()
    {
        if (GameSessionData.ETankCount <= 0) return false;
        if (playerHealth == null) playerHealth = FindAnyObjectByType<PlayerHealth>();
        if (playerHealth == null || playerHealth.CurrentHp <= 0) return false;
        if (playerHealth.CurrentHp >= playerHealth.MaxHp) return false;

        GameSessionData.ETankCount--;
        playerHealth.HealFull();
        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.AuraBuff);
        return true;
    }

    // リトライ：チェックポイント（未通過時はステージ初期位置）からやり直し
    public void RetryFromCheckpoint()
    {
        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.ButtonClick);
        IsPaused = false;
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // リスタート：チェックポイント・セッションデータをリセットして最初からやり直し
    public void RestartFromBeginning()
    {
        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.ButtonClick);
        IsPaused = false;
        Time.timeScale = 1f;
        GameSessionData.ResetData();
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // タイトル画面へ戻る
    public void ReturnToTitle()
    {
        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.ButtonClick);
        IsPaused = false;
        Time.timeScale = 1f;
        GameSessionData.ResetData();
        SceneManager.LoadScene(titleSceneName);
    }
}