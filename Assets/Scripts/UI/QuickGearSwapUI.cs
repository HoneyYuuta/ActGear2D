using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ゲーム中のギア切替ボタン長押し時に左上PlayerHUD付近へ展開する
/// 「リアルタイム・クイックギアスロットUI」を制御するクラス。
/// 
/// 主な担当機能：
/// 1. 左右2列（MAIN / SUB）それぞれに3ギア（上・中・下）をスロット配置
/// 2. 上下入力でリールのようにガシャンと回転するDOTween演出（単押し・長押しリピート対応）
/// 3. 左右入力で操作中の列（MAIN ⇔ SUB）の切り替えと選択列の強調表示
/// =========================================================================================
/// </summary>
public class QuickGearSwapUI : MonoBehaviour
{
    [Header("全体アニメーション設定")]
    [SerializeField] private CanvasGroup panelCanvasGroup;
    [SerializeField] private float openCloseDuration = 0.12f;
    [SerializeField] private float reelStepDistance = 42f;
    [SerializeField] private float reelStepDuration = 0.09f;

    [Header("MAIN列パーツ（上から 0:上 / 1:中央選択中 / 2:下）")]
    [SerializeField] private RectTransform mainColumnRoot;
    [SerializeField] private RectTransform mainReelContainer;
    [SerializeField] private TextMeshProUGUI[] mainSlotTexts = new TextMeshProUGUI[3];
    [SerializeField] private GameObject mainActiveFrame;

    [Header("SUB列パーツ（上から 0:上 / 1:中央選択中 / 2:下）")]
    [SerializeField] private RectTransform subColumnRoot;
    [SerializeField] private RectTransform subReelContainer;
    [SerializeField] private TextMeshProUGUI[] subSlotTexts = new TextMeshProUGUI[3];
    [SerializeField] private GameObject subActiveFrame;

    [Header("見た目・強調設定")]
    [SerializeField] private float activeColumnScale = 1.08f;
    [SerializeField] private float inactiveColumnScale = 0.92f;
    [SerializeField] private float inactiveColumnAlpha = 0.55f;

    private GearManager gearManager;
    private bool isOpen = false;
    private bool isSelectingMain = true;
    private int selectedMainIndex = 0;
    private int selectedSubIndex = 0;

    private float verticalHoldTimer = 0f;
    private int lastVerticalDir = 0;
    private float horizontalCooldown = 0f;

    // 初期非表示化
    void Awake()
    {
        if (panelCanvasGroup == null) panelCanvasGroup = GetComponent<CanvasGroup>();
        if (panelCanvasGroup != null) panelCanvasGroup.alpha = 0f;
        gameObject.SetActive(false);
    }

    // クイックスロット展開開始
    public void Open(GearManager manager, bool startOnMain, int initialMainIdx, int initialSubIdx)
    {
        gearManager = manager;
        isSelectingMain = startOnMain;
        selectedMainIndex = initialMainIdx;
        selectedSubIndex = initialSubIdx;
        isOpen = true;
        lastVerticalDir = 0;
        verticalHoldTimer = 0f;
        horizontalCooldown = 0f;

        gameObject.SetActive(true);
        RefreshReelTexts(mainSlotTexts, selectedMainIndex);
        RefreshReelTexts(subSlotTexts, selectedSubIndex);
        UpdateColumnFocusVisuals();

        if (panelCanvasGroup != null)
        {
            panelCanvasGroup.DOKill();
            panelCanvasGroup.alpha = 0f;
            panelCanvasGroup.DOFade(1f, openCloseDuration).SetUpdate(true);
        }

        transform.DOKill();
        transform.localScale = new Vector3(1f, 0.4f, 1f);
        transform.DOScaleY(1f, openCloseDuration).SetEase(Ease.OutBack).SetUpdate(true);

        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.ButtonClick);
    }

    // クイックスロット収納
    public void Close()
    {
        isOpen = false;
        transform.DOKill();

        if (panelCanvasGroup != null)
        {
            panelCanvasGroup.DOKill();
            panelCanvasGroup.DOFade(0f, openCloseDuration * 0.8f).SetUpdate(true);
        }

        transform.DOScaleY(0.2f, openCloseDuration * 0.8f)
            .SetEase(Ease.InQuad)
            .SetUpdate(true)
            .OnComplete(() =>
            {
                if (!isOpen) gameObject.SetActive(false);
            });
    }

    // 毎フレームの上下リール回転入力・左右列移動入力を処理
    void Update()
    {
        if (!isOpen) return;

        if (horizontalCooldown > 0f) horizontalCooldown -= Time.unscaledDeltaTime;

        HandleHorizontalColumnSwitch();
        HandleVerticalReelInput();
    }

    // 左右入力でMAIN列とSUB列を切り替え
    private void HandleHorizontalColumnSwitch()
    {
        if (horizontalCooldown > 0f) return;

        int hDir = ReadHorizontalStep();
        if (hDir == 0) return;

        horizontalCooldown = 0.16f;
        isSelectingMain = !isSelectingMain;
        UpdateColumnFocusVisuals();

        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.ButtonClick);
    }

    // 上下入力で選択中列のリールをガシャンと回転させる
    private void HandleVerticalReelInput()
    {
        int vDir = ReadVerticalHeldDirection();
        if (vDir == 0)
        {
            lastVerticalDir = 0;
            verticalHoldTimer = 0f;
            return;
        }

        bool shouldStep = false;
        if (vDir != lastVerticalDir)
        {
            shouldStep = true;
            lastVerticalDir = vDir;
            verticalHoldTimer = 0.32f;
        }
        else
        {
            verticalHoldTimer -= Time.unscaledDeltaTime;
            if (verticalHoldTimer <= 0f)
            {
                shouldStep = true;
                verticalHoldTimer = 0.1f;
            }
        }

        if (!shouldStep) return;

        // 上キー(vDir > 0)なら上のギア(-1)へ、下キー(vDir < 0)なら下のギア(+1)へ回す
        int indexDelta = (vDir > 0) ? -1 : 1;

        if (isSelectingMain)
        {
            selectedMainIndex = (selectedMainIndex + indexDelta + 3) % 3;
            RefreshReelTexts(mainSlotTexts, selectedMainIndex);
            PlayReelSnapAnimation(mainReelContainer, mainSlotTexts[1], vDir);
        }
        else
        {
            selectedSubIndex = (selectedSubIndex + indexDelta + 3) % 3;
            RefreshReelTexts(subSlotTexts, selectedSubIndex);
            PlayReelSnapAnimation(subReelContainer, subSlotTexts[1], vDir);
        }

        gearManager?.UpdateQuickSwapSelection(selectedMainIndex, selectedSubIndex);
        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.ButtonClick);
    }

    // リール回転の「ガシャン！」スライド＆ポップアニメーションを再生
    private void PlayReelSnapAnimation(RectTransform reelContainer, TextMeshProUGUI centerText, int vDir)
    {
        if (reelContainer != null)
        {
            reelContainer.DOKill();
            float startOffsetY = (vDir > 0) ? reelStepDistance : -reelStepDistance;
            reelContainer.anchoredPosition = new Vector2(reelContainer.anchoredPosition.x, startOffsetY);
            reelContainer.DOAnchorPosY(0f, reelStepDuration).SetEase(Ease.OutBack).SetUpdate(true);
        }

        if (centerText != null)
        {
            centerText.transform.DOKill(complete: true);
            centerText.transform.DOPunchScale(Vector3.one * 0.18f, reelStepDuration, vibrato: 1).SetUpdate(true);
        }
    }

    // 上・中・下3段の文字と色を現在の中心インデックス基準で更新
    private void RefreshReelTexts(TextMeshProUGUI[] texts, int centerIdx)
    {
        if (texts == null || texts.Length < 3) return;

        int[] order = new int[]
        {
            (centerIdx + 2) % 3,
            centerIdx,
            (centerIdx + 1) % 3
        };

        for (int i = 0; i < 3; i++)
        {
            if (texts[i] == null) continue;
            GearType gear = (GearType)order[i];
            bool isCenter = (i == 1);

            texts[i].text = GetGearLabel(gear);
            Color baseCol = GetGearThemeColor(gear);
            texts[i].color = isCenter ? baseCol : new Color(baseCol.r, baseCol.g, baseCol.b, 0.45f);
            texts[i].transform.localScale = isCenter ? (Vector3.one * 1.15f) : (Vector3.one * 0.85f);
        }
    }

    // 操作中の列（MAIN / SUB）の強調・非強調を更新
    private void UpdateColumnFocusVisuals()
    {
        ApplySingleColumnVisual(mainColumnRoot, mainActiveFrame, isSelectingMain);
        ApplySingleColumnVisual(subColumnRoot, subActiveFrame, !isSelectingMain);
    }

    // 1列分のスケールと枠ハイライトを適用
    private void ApplySingleColumnVisual(RectTransform root, GameObject activeFrame, bool isActive)
    {
        if (activeFrame != null) activeFrame.SetActive(isActive);
        if (root == null) return;

        root.DOKill();
        float targetScale = isActive ? activeColumnScale : inactiveColumnScale;
        root.DOScale(Vector3.one * targetScale, 0.08f).SetEase(Ease.OutQuad).SetUpdate(true);

        CanvasGroup cg = root.GetComponent<CanvasGroup>();
        if (cg == null) cg = root.gameObject.AddComponent<CanvasGroup>();
        cg.alpha = isActive ? 1f : inactiveColumnAlpha;
    }

    // ギア名称取得
    private string GetGearLabel(GearType gear)
    {
        return gear switch
        {
            GearType.Balance => "BALANCE",
            GearType.Fighter => "FIGHTER",
            GearType.Armor => "ARMOR",
            _ => "NONE"
        };
    }

    // ギアテーマカラー取得
    private Color GetGearThemeColor(GearType gear)
    {
        return gear switch
        {
            GearType.Balance => new Color(0.2f, 0.8f, 1f),
            GearType.Fighter => new Color(1f, 0.3f, 0.2f),
            GearType.Armor => new Color(1f, 0.85f, 0.2f),
            _ => Color.white
        };
    }

    // 現在押し続けられている上下方向を取得
    private int ReadVerticalHeldDirection()
    {
        if (Keyboard.current != null)
        {
            if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) return 1;
            if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) return -1;
        }
        if (Gamepad.current != null)
        {
            if (Gamepad.current.dpad.up.isPressed) return 1;
            if (Gamepad.current.dpad.down.isPressed) return -1;
            float stickY = Gamepad.current.leftStick.y.ReadValue();
            if (stickY > 0.65f) return 1;
            if (stickY < -0.65f) return -1;
        }
        return 0;
    }

    // 左右単発入力を取得
    private int ReadHorizontalStep()
    {
        if (Keyboard.current != null)
        {
            if (Keyboard.current.aKey.wasPressedThisFrame || Keyboard.current.leftArrowKey.wasPressedThisFrame) return -1;
            if (Keyboard.current.dKey.wasPressedThisFrame || Keyboard.current.rightArrowKey.wasPressedThisFrame) return 1;
        }
        if (Gamepad.current != null)
        {
            if (Gamepad.current.dpad.left.wasPressedThisFrame) return -1;
            if (Gamepad.current.dpad.right.wasPressedThisFrame) return 1;
            float stickX = Gamepad.current.leftStick.x.ReadValue();
            if (stickX < -0.65f) return -1;
            if (stickX > 0.65f) return 1;
        }
        return 0;
    }
}