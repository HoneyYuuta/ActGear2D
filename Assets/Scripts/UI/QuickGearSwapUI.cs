using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ゲーム中のギア切替ボタン長押し時に左上PlayerHUDのギア表示位置から
/// 上から「BALANCE / FIGHTER / ARMOR」固定並びで展開・収納するクイック選択UIクラス。
/// 
/// 主な担当機能：
/// 1. 元のギア文字位置を始点に、下方向へ3ギアをメニュー画面と同じ要領で展開・収納
/// 2. 上下入力で選択カーソルをループ移動、左右入力で操作列（MAIN ⇔ SUB）を切り替え
/// 3. 操作中の列・カーソル選択中ギアを文字の大きさと明滅のみで強調（背景枠なし）
/// =========================================================================================
/// </summary>
public class QuickGearSwapUI : MonoBehaviour
{
    [Header("展開・収納アニメーション設定")]
    [SerializeField] private CanvasGroup panelCanvasGroup;
    [SerializeField] private float expandStepY = 38f;
    [SerializeField] private float expandDuration = 0.16f;
    [SerializeField] private float collapseDuration = 0.12f;

    [Header("MAIN列パーツ（上から 0:BALANCE / 1:FIGHTER / 2:ARMOR）")]
    [SerializeField] private RectTransform mainColumnRoot;
    [SerializeField] private TextMeshProUGUI[] mainSlotTexts = new TextMeshProUGUI[3];
    [SerializeField] private GameObject mainActiveFrame;

    [Header("SUB列パーツ（上から 0:BALANCE / 1:FIGHTER / 2:ARMOR）")]
    [SerializeField] private RectTransform subColumnRoot;
    [SerializeField] private TextMeshProUGUI[] subSlotTexts = new TextMeshProUGUI[3];
    [SerializeField] private GameObject subActiveFrame;

    [Header("選択ハイライト設定")]
    [SerializeField] private float selectedScale = 1.15f;
    [SerializeField] private float normalScale = 0.92f;
    [SerializeField] private float inactiveColumnScale = 0.90f;
    [SerializeField] private float pulseSpeed = 6f;

    private GearManager gearManager;
    private PlayerHUD playerHUD;
    private Sequence animSequence;

    private bool isOpen = false;
    private bool isSelectingMain = true;
    private int selectedMainIndex = 0;
    private int selectedSubIndex = 0;

    private float verticalHoldTimer = 0f;
    private int lastVerticalDir = 0;
    private float horizontalCooldown = 0f;

    // 初期非表示化・文字のみ設定・不要な背景枠の自動無効化
    void Awake()
    {
        if (panelCanvasGroup == null) panelCanvasGroup = GetComponent<CanvasGroup>();
        if (playerHUD == null) playerHUD = GetComponentInParent<PlayerHUD>();
        if (playerHUD == null) playerHUD = FindAnyObjectByType<PlayerHUD>();

        // 文字だけのすっきりした展開にするため、パネルの背景Imageやマスク・枠を無効化
        Image bgImg = GetComponent<Image>();
        if (bgImg != null) bgImg.enabled = false;
        RectMask2D mask = GetComponent<RectMask2D>();
        if (mask != null) mask.enabled = false;
        if (mainActiveFrame != null) mainActiveFrame.SetActive(false);
        if (subActiveFrame != null) subActiveFrame.SetActive(false);

        InitializeStaticGearLabels(mainSlotTexts);
        InitializeStaticGearLabels(subSlotTexts);

        if (panelCanvasGroup != null) panelCanvasGroup.alpha = 0f;
        gameObject.SetActive(false);
    }

    // 上から BALANCE / FIGHTER / ARMOR の固定ラベルをセット
    private void InitializeStaticGearLabels(TextMeshProUGUI[] texts)
    {
        if (texts == null) return;
        for (int i = 0; i < texts.Length && i < 3; i++)
        {
            if (texts[i] == null) continue;
            GearType gear = (GearType)i;
            texts[i].text = GetGearLabel(gear);
            texts[i].color = GetGearThemeColor(gear);
            texts[i].textWrappingMode = TextWrappingModes.NoWrap;
            texts[i].overflowMode = TextOverflowModes.Overflow;
        }
    }

    // 元のギア文字位置（Y=0）を始点に、メニュー画面と同じ要領で下方向へ3ギアを展開
    public void Open(GearManager manager, bool startOnMain, int initialMainIdx, int initialSubIdx)
    {
        gearManager = manager;
        if (playerHUD == null) playerHUD = FindAnyObjectByType<PlayerHUD>();

        isSelectingMain = startOnMain;
        selectedMainIndex = Mathf.Clamp(initialMainIdx, 0, 2);
        selectedSubIndex = Mathf.Clamp(initialSubIdx, 0, 2);
        isOpen = true;
        lastVerticalDir = 0;
        verticalHoldTimer = 0f;
        horizontalCooldown = 0f;

        if (playerHUD != null) playerHUD.SetQuickSwapPrefixOnly(true);

        gameObject.SetActive(true);
        if (panelCanvasGroup != null)
        {
            panelCanvasGroup.DOKill();
            panelCanvasGroup.alpha = 1f;
        }

        animSequence?.Kill();
        animSequence = DOTween.Sequence().SetUpdate(true);

        PrepareColumnExpandAnimation(mainSlotTexts, selectedMainIndex);
        PrepareColumnExpandAnimation(subSlotTexts, selectedSubIndex);
        UpdateVisualsImmediate();

        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.ButtonClick);
    }

    // 1列分の3ギアを始点(Y=0)に重ねて装備ギアを最前面にし、下方向へ展開アニメを登録
    private void PrepareColumnExpandAnimation(TextMeshProUGUI[] texts, int equippedIdx)
    {
        if (texts == null || texts.Length < 3) return;

        for (int i = 0; i < 3; i++)
        {
            if (texts[i] == null) continue;
            RectTransform rt = texts[i].GetComponent<RectTransform>();
            rt.DOKill();
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, 0f);
            texts[i].gameObject.SetActive(true);
        }

        if (texts[equippedIdx] != null)
        {
            texts[equippedIdx].transform.SetAsLastSibling();
        }

        for (int i = 0; i < 3; i++)
        {
            if (texts[i] == null) continue;
            RectTransform rt = texts[i].GetComponent<RectTransform>();
            float targetY = -expandStepY * i;
            animSequence.Join(rt.DOAnchorPosY(targetY, expandDuration).SetEase(Ease.OutBack));
        }
    }

    // 確定したギアを最前面にして元の位置(Y=0)へ収納し、完了後にHUDを通常表示へ戻す
    public void Close()
    {
        isOpen = false;
        animSequence?.Kill();
        animSequence = DOTween.Sequence().SetUpdate(true);

        PrepareColumnCollapseAnimation(mainSlotTexts, selectedMainIndex);
        PrepareColumnCollapseAnimation(subSlotTexts, selectedSubIndex);

        animSequence.OnComplete(() =>
        {
            if (isOpen) return;
            if (playerHUD != null) playerHUD.SetQuickSwapPrefixOnly(false);
            gameObject.SetActive(false);
        });
    }

    // 1列分の選択ギアを最前面に保ったままY=0へ重ねて収納
    private void PrepareColumnCollapseAnimation(TextMeshProUGUI[] texts, int chosenIdx)
    {
        if (texts == null || texts.Length < 3) return;

        if (texts[chosenIdx] != null)
        {
            texts[chosenIdx].transform.SetAsLastSibling();
        }

        for (int i = 0; i < 3; i++)
        {
            if (texts[i] == null) continue;
            RectTransform rt = texts[i].GetComponent<RectTransform>();
            rt.DOKill();
            animSequence.Join(rt.DOAnchorPosY(0f, collapseDuration).SetEase(Ease.InQuad));
        }
    }

    // 毎フレームの上下選択移動・左右列移動・選択中ギアの白明滅更新
    void Update()
    {
        if (!isOpen) return;

        if (horizontalCooldown > 0f) horizontalCooldown -= Time.unscaledDeltaTime;

        HandleHorizontalColumnSwitch();
        HandleVerticalSelectionInput();
        UpdateSelectionPulse();
    }

    // 左右入力でMAIN列とSUB列を切り替え
    private void HandleHorizontalColumnSwitch()
    {
        if (horizontalCooldown > 0f) return;

        int hDir = ReadHorizontalStep();
        if (hDir == 0) return;

        horizontalCooldown = 0.16f;
        isSelectingMain = !isSelectingMain;
        UpdateVisualsImmediate();

        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.ButtonClick);
    }

    // 上下入力でBALANCE / FIGHTER / ARMORの選択カーソルをループ移動
    private void HandleVerticalSelectionInput()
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

        int delta = (vDir > 0) ? -1 : 1;

        if (isSelectingMain)
        {
            selectedMainIndex = (selectedMainIndex + delta + 3) % 3;
            PopSelectedText(mainSlotTexts[selectedMainIndex]);
        }
        else
        {
            selectedSubIndex = (selectedSubIndex + delta + 3) % 3;
            PopSelectedText(subSlotTexts[selectedSubIndex]);
        }

        UpdateVisualsImmediate();
        gearManager?.UpdateQuickSwapSelection(selectedMainIndex, selectedSubIndex);
        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.ButtonClick);
    }

    // 選択移動時に文字を軽く弾ませる
    private void PopSelectedText(TextMeshProUGUI target)
    {
        if (target == null) return;
        target.transform.DOKill(complete: true);
        target.transform.DOPunchScale(Vector3.one * 0.16f, 0.1f, vibrato: 1).SetUpdate(true);
    }

    // 列スケールと各ギアの非選択・選択サイズおよび基本色を反映
    private void UpdateVisualsImmediate()
    {
        ApplyColumnScale(mainColumnRoot, isSelectingMain);
        ApplyColumnScale(subColumnRoot, !isSelectingMain);

        ApplyGearRowStyles(mainSlotTexts, selectedMainIndex, isSelectingMain);
        ApplyGearRowStyles(subSlotTexts, selectedSubIndex, !isSelectingMain);
    }

    // 列全体の強調スケールを更新
    private void ApplyColumnScale(RectTransform root, bool isActiveColumn)
    {
        if (root == null) return;
        root.DOKill();
        float target = isActiveColumn ? 1f : inactiveColumnScale;
        root.DOScale(Vector3.one * target, 0.08f).SetEase(Ease.OutQuad).SetUpdate(true);
    }

    // 列内の3ギアに選択・非選択のサイズと透明度を反映
    private void ApplyGearRowStyles(TextMeshProUGUI[] texts, int selectedIdx, bool isActiveColumn)
    {
        if (texts == null) return;

        for (int i = 0; i < texts.Length && i < 3; i++)
        {
            if (texts[i] == null) continue;
            bool isSelected = (i == selectedIdx);
            Color baseCol = GetGearThemeColor((GearType)i);

            if (isActiveColumn)
            {
                texts[i].transform.localScale = Vector3.one * (isSelected ? selectedScale : normalScale);
                texts[i].color = isSelected ? baseCol : new Color(baseCol.r, baseCol.g, baseCol.b, 0.55f);
            }
            else
            {
                texts[i].transform.localScale = Vector3.one * (isSelected ? 1.0f : 0.82f);
                texts[i].color = isSelected ? new Color(baseCol.r, baseCol.g, baseCol.b, 0.82f) : new Color(baseCol.r, baseCol.g, baseCol.b, 0.30f);
            }
        }
    }

    // 操作中列の現在選択中ギア文字を元のギア色⇔白でゆるやかに明滅させる
    private void UpdateSelectionPulse()
    {
        TextMeshProUGUI[] activeTexts = isSelectingMain ? mainSlotTexts : subSlotTexts;
        int idx = isSelectingMain ? selectedMainIndex : selectedSubIndex;
        if (activeTexts == null || idx < 0 || idx >= activeTexts.Length || activeTexts[idx] == null) return;

        Color baseCol = GetGearThemeColor((GearType)idx);
        float blend = Mathf.Lerp(0.15f, 0.75f, Mathf.PingPong(Time.unscaledTime * pulseSpeed, 1f));
        activeTexts[idx].color = Color.Lerp(baseCol, Color.white, blend);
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