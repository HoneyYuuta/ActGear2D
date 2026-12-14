using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;
using TMPro;
using DG.Tweening;

[Serializable]
public class GuideCategorySection
{
    public GuideCategory category;
    public Button headerButton;
    public Transform itemsContainer;
}

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ポーズメニュー内の「GUIDE」タブUIを統括するクラス。
/// 
/// 主な担当機能：
/// 1. 4見出しのアコーディオン制御（マウスホバー展開＋上下移動によるシームレス見出し跨ぎ）
/// 2. 現在の装備ギア構成に応じた表示技の自動フィルタリングおよび選択項目の強調表示
/// 3. 右側実演動画（VideoPlayer + RenderTexture自動生成、ポーズ中Unscaled再生＆Cue同期）
/// 4. K&M / GAMEPADの表示切替ボタンおよび左右入力でのリアルタイムキーコン表記更新
/// =========================================================================================
/// </summary>
public class GuidePanelUI : MonoBehaviour
{
    [Header("親ポーズメニュー・データベース")]
    [SerializeField] private PauseMenuUI pauseMenuUI;
    [SerializeField] private GuideDatabase guideDatabase;

    [Header("左側：見出しセクション（4つ上から順に登録）")]
    [SerializeField] private List<GuideCategorySection> sections = new List<GuideCategorySection>();
    [SerializeField] private Button itemTemplateButton;
    [SerializeField] private ScrollRect listScrollRect;

    [Header("左側：色設定（見出し・現在シナジー）")]
    [SerializeField] private Color activeHeaderColor = new Color(0.2f, 0.9f, 1f);
    [SerializeField] private Color inactiveHeaderColor = new Color(0.75f, 0.8f, 0.88f);
    [SerializeField] private Color activeSynergyBadgeColor = new Color(1f, 0.85f, 0.25f);

    [Header("右側：表示デバイス切替・動画・解説枠")]
    [SerializeField] private Button displayModeButton;
    [SerializeField] private TextMeshProUGUI displayModeText;
    [SerializeField] private RawImage videoPreviewImage;
    [SerializeField] private GameObject videoPlaceholder;
    [SerializeField] private VideoPlayer videoPlayer;
    [SerializeField] private TextMeshProUGUI detailTitleText;
    [SerializeField] private TextMeshProUGUI detailCommandText;
    [SerializeField] private TextMeshProUGUI detailDescriptionText;

    private class SpawnedGuideItem
    {
        public GuideEntryData data;
        public Button button;
        public TextMeshProUGUI titleText;
        public TextMeshProUGUI badgeText;
        public int sectionIndex;
    }

    // 見出しホバー時の展開トリガーフック
    private class HeaderHoverHook : MonoBehaviour, IPointerEnterHandler
    {
        public GuidePanelUI owner;
        public int sectionIndex;

        // マウスカーソルが閉じた見出しに乗ったら展開を要求
        public void OnPointerEnter(PointerEventData eventData)
        {
            owner?.OnHeaderHovered(sectionIndex);
        }
    }

    // 子項目選択・ホバー検知フック
    private class GuideItemHook : MonoBehaviour, ISelectHandler, IPointerEnterHandler
    {
        public GuidePanelUI owner;
        public SpawnedGuideItem item;

        // フォーカス選択時に右側詳細と動画を切り替え
        public void OnSelect(BaseEventData eventData)
        {
            owner?.OnGuideItemSelected(item);
        }

        // マウスカーソルが乗ったらフォーカスを合わせる
        public void OnPointerEnter(PointerEventData eventData)
        {
            owner?.OnGuideItemHovered(item);
        }
    }

    private readonly List<List<SpawnedGuideItem>> sectionItems = new List<List<SpawnedGuideItem>>();
    private int openSectionIndex = 0;
    private SpawnedGuideItem currentSelectedItem;
    private KeyConfigProfileType displayProfile = KeyConfigProfileType.KeyboardMouse;

    private GearManager gearManager;
    private KeyConfigManager keyConfig;
    private RenderTexture runtimeRenderTexture;
    private float hoverOpenCooldown = 0f;
    private float navCooldown = 0f;

    // 参照確保と動画プレイヤー・テンプレート初期化
    void Awake()
    {
        keyConfig = KeyConfigManager.EnsureInstance();
        if (pauseMenuUI == null) pauseMenuUI = GetComponentInParent<PauseMenuUI>();
        if (guideDatabase == null) guideDatabase = ScriptableObject.CreateInstance<GuideDatabase>();

        if (itemTemplateButton != null) itemTemplateButton.gameObject.SetActive(false);

        SetupDisplayModeButton();
        SetupHeaderHooks();
        SetupVideoPlayer();
    }

    // 破棄時のRenderTexture解放
    void OnDestroy()
    {
        if (videoPlayer != null)
        {
            videoPlayer.Stop();
            videoPlayer.targetTexture = null;
        }
        if (runtimeRenderTexture != null)
        {
            runtimeRenderTexture.Release();
            Destroy(runtimeRenderTexture);
        }
    }

    // K&M / GAMEPAD表示切替ボタンの初期化
    private void SetupDisplayModeButton()
    {
        if (displayModeButton == null) return;

        displayModeButton.navigation = new Navigation { mode = Navigation.Mode.None };
        displayModeButton.onClick.AddListener(ToggleDisplayProfile);
        if (displayModeButton.GetComponent<PauseMenuSelectableItem>() == null)
        {
            displayModeButton.gameObject.AddComponent<PauseMenuSelectableItem>();
        }
    }

    // 各見出しボタンにホバー展開とクリック展開を登録
    private void SetupHeaderHooks()
    {
        for (int i = 0; i < sections.Count; i++)
        {
            if (sections[i] == null || sections[i].headerButton == null) continue;
            int idx = i;
            Button headerBtn = sections[i].headerButton;
            headerBtn.navigation = new Navigation { mode = Navigation.Mode.None };
            headerBtn.onClick.AddListener(() => OpenSection(idx, focusFirstItem: true, playSound: true));

            HeaderHoverHook hook = headerBtn.GetComponent<HeaderHoverHook>();
            if (hook == null) hook = headerBtn.gameObject.AddComponent<HeaderHoverHook>();
            hook.owner = this;
            hook.sectionIndex = idx;
        }
    }

    // ポーズ中（UnscaledTime）でも再生できるVideoPlayerとRenderTextureをセットアップ
    private void SetupVideoPlayer()
    {
        if (videoPlayer == null && videoPreviewImage != null)
        {
            videoPlayer = videoPreviewImage.GetComponent<VideoPlayer>();
            if (videoPlayer == null) videoPlayer = videoPreviewImage.gameObject.AddComponent<VideoPlayer>();
        }
        if (videoPlayer == null) return;

        runtimeRenderTexture = new RenderTexture(1280, 720, 0, RenderTextureFormat.ARGB32);
        runtimeRenderTexture.Create();

        videoPlayer.playOnAwake = false;
        videoPlayer.isLooping = true;
        videoPlayer.waitForFirstFrame = true;
        videoPlayer.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
        videoPlayer.renderMode = VideoRenderMode.RenderTexture;
        videoPlayer.targetTexture = runtimeRenderTexture;
        videoPlayer.audioOutputMode = VideoAudioOutputMode.None;

        if (videoPreviewImage != null)
        {
            videoPreviewImage.texture = runtimeRenderTexture;
        }
    }

    // GUIDEタブが開かれた時に現在の装備ギアでリストを再構築して先頭を開く
    public void OnTabOpened()
    {
        if (gearManager == null) gearManager = FindAnyObjectByType<GearManager>();
        if (keyConfig == null) keyConfig = KeyConfigManager.EnsureInstance();

        RebuildAllSections();
        UpdateDisplayModeLabel();
        OpenSection(0, focusFirstItem: true, playSound: false);
        pauseMenuUI?.SetFooterDescriptionText("↑↓: 項目移動（端で次・前の見出しへ） / ←→: K&M・パッド表記切替");
    }

    // 他タブ切替時・ポーズ終了時の動画停止
    public void OnTabClosed()
    {
        if (videoPlayer != null && videoPlayer.isPlaying)
        {
            videoPlayer.Stop();
        }
        currentSelectedItem = null;
    }

    // 現在の装備ギアに合わせて4見出しの子項目を生成し直す
    private void RebuildAllSections()
    {
        GearType mainGear = (gearManager != null && gearManager.CurrentMainGear != null) ? gearManager.CurrentMainGear.gearType : GearType.Balance;
        GearType subGear = (gearManager != null && gearManager.CurrentSubGear != null) ? gearManager.CurrentSubGear.gearType : GearType.Balance;

        ClearSpawnedItems();

        for (int i = 0; i < sections.Count; i++)
        {
            List<SpawnedGuideItem> itemsInSection = new List<SpawnedGuideItem>();
            sectionItems.Add(itemsInSection);

            GuideCategorySection sec = sections[i];
            if (sec == null || sec.itemsContainer == null || itemTemplateButton == null) continue;

            List<GuideEntryData> entries = guideDatabase.GetEntries(sec.category, mainGear, subGear);
            foreach (var entry in entries)
            {
                Button newBtn = Instantiate(itemTemplateButton, sec.itemsContainer);
                newBtn.gameObject.SetActive(true);

                TextMeshProUGUI[] labels = newBtn.GetComponentsInChildren<TextMeshProUGUI>(true);
                TextMeshProUGUI titleTmp = (labels.Length > 0) ? labels[0] : null;
                TextMeshProUGUI badgeTmp = (labels.Length > 1) ? labels[1] : null;

                if (titleTmp != null) titleTmp.text = entry.title;

                SpawnedGuideItem spawned = new SpawnedGuideItem
                {
                    data = entry,
                    button = newBtn,
                    titleText = titleTmp,
                    badgeText = badgeTmp,
                    sectionIndex = i
                };

                if (newBtn.GetComponent<PauseMenuSelectableItem>() == null)
                {
                    newBtn.gameObject.AddComponent<PauseMenuSelectableItem>();
                }

                GuideItemHook hook = newBtn.GetComponent<GuideItemHook>();
                if (hook == null) hook = newBtn.gameObject.AddComponent<GuideItemHook>();
                hook.owner = this;
                hook.item = spawned;

                itemsInSection.Add(spawned);
            }

            SetupSectionInternalNavigation(itemsInSection);
        }

        RefreshAllBadgesAndSynergyHighlights(mainGear, subGear);
    }

    // 既存の子項目ボタンを破棄
    private void ClearSpawnedItems()
    {
        foreach (var list in sectionItems)
        {
            foreach (var item in list)
            {
                if (item != null && item.button != null)
                {
                    Destroy(item.button.gameObject);
                }
            }
        }
        sectionItems.Clear();
    }

    // 開いているセクション内のみの上下移動を設定（見出し跨ぎはUpdateでシームレス制御）
    private void SetupSectionInternalNavigation(List<SpawnedGuideItem> items)
    {
        for (int i = 0; i < items.Count; i++)
        {
            Navigation nav = new Navigation { mode = Navigation.Mode.Explicit };
            nav.selectOnUp = (i > 0) ? items[i - 1].button : null;
            nav.selectOnDown = (i < items.Count - 1) ? items[i + 1].button : null;
            nav.selectOnLeft = null;
            nav.selectOnRight = null;
            items[i].button.navigation = nav;
        }
    }

    // 指定見出しのみ展開し、他見出しを閉じる
    private void OpenSection(int targetIndex, bool focusFirstItem, bool playSound, bool focusLastInstead = false)
    {
        if (sections.Count == 0) return;

        int clampedIdx = (targetIndex % sections.Count + sections.Count) % sections.Count;
        openSectionIndex = clampedIdx;
        hoverOpenCooldown = 0.16f;

        for (int i = 0; i < sections.Count; i++)
        {
            bool isOpen = (i == openSectionIndex);
            if (sections[i].itemsContainer != null)
            {
                sections[i].itemsContainer.gameObject.SetActive(isOpen);
            }
            if (sections[i].headerButton != null)
            {
                var headerLabel = sections[i].headerButton.GetComponentInChildren<TextMeshProUGUI>(true);
                if (headerLabel != null) headerLabel.color = isOpen ? activeHeaderColor : inactiveHeaderColor;
            }
        }

        if (playSound && SoundManager.Instance != null)
        {
            SoundManager.Instance.PlaySE(SoundType.ButtonClick);
        }

        if (openSectionIndex < sectionItems.Count && sectionItems[openSectionIndex].Count > 0)
        {
            List<SpawnedGuideItem> activeList = sectionItems[openSectionIndex];
            SpawnedGuideItem targetItem = focusLastInstead ? activeList[activeList.Count - 1] : activeList[0];

            if (focusFirstItem && targetItem.button != null)
            {
                SelectUIObject(targetItem.button.gameObject);
            }
        }

        ForceRebuildListLayout();
    }

    // マウスが閉じた見出しに乗った時にその見出しを開く
    private void OnHeaderHovered(int sectionIndex)
    {
        if (hoverOpenCooldown > 0f || sectionIndex == openSectionIndex) return;
        OpenSection(sectionIndex, focusFirstItem: true, playSound: true);
    }

    // 毎フレームの上下シームレス見出し跨ぎ・左右切替・動画Cue同期監視
    void Update()
    {
        if (!PauseManager.IsPaused) return;

        if (hoverOpenCooldown > 0f) hoverOpenCooldown -= Time.unscaledDeltaTime;
        if (navCooldown > 0f) navCooldown -= Time.unscaledDeltaTime;

        HandleSectionBoundaryNavigation();
        HandleDisplayToggleInput();
        UpdateVideoCuePrompt();
    }

    // 展開中見出しの先頭で↑・末尾で↓を押した時に自動で見出しを切り替える
    private void HandleSectionBoundaryNavigation()
    {
        if (navCooldown > 0f || currentSelectedItem == null || openSectionIndex >= sectionItems.Count) return;

        List<SpawnedGuideItem> activeList = sectionItems[openSectionIndex];
        if (activeList.Count == 0) return;

        int vDir = ReadVerticalStep();
        if (vDir == 0) return;

        int currentIdx = activeList.IndexOf(currentSelectedItem);
        if (currentIdx < 0) return;

        if (vDir > 0 && currentIdx == 0)
        {
            navCooldown = 0.16f;
            int prevSec = FindNextNonEmptySection(openSectionIndex, -1);
            OpenSection(prevSec, focusFirstItem: true, playSound: true, focusLastInstead: true);
        }
        else if (vDir < 0 && currentIdx == activeList.Count - 1)
        {
            navCooldown = 0.16f;
            int nextSec = FindNextNonEmptySection(openSectionIndex, 1);
            OpenSection(nextSec, focusFirstItem: true, playSound: true, focusLastInstead: false);
        }
    }

    // 左右入力でK&M / GAMEPAD表記を即切り替え
    private void HandleDisplayToggleInput()
    {
        if (navCooldown > 0f) return;

        int hDir = ReadHorizontalStep();
        if (hDir != 0)
        {
            navCooldown = 0.18f;
            ToggleDisplayProfile();
        }
    }

    // 動画の再生秒数に合わせてボタン操作プロンプトをタイムライン同期更新
    private void UpdateVideoCuePrompt()
    {
        if (currentSelectedItem == null || detailCommandText == null) return;
        GuideEntryData data = currentSelectedItem.data;
        if (data == null || data.videoClip == null || data.videoCues == null || data.videoCues.Count == 0) return;
        if (videoPlayer == null || !videoPlayer.isPlaying) return;

        double t = videoPlayer.time;
        string activeCuePrompt = null;

        for (int i = 0; i < data.videoCues.Count; i++)
        {
            GuideVideoCue cue = data.videoCues[i];
            if (t >= cue.startTime && t <= cue.endTime)
            {
                activeCuePrompt = GuideDatabase.FormatCommandText(cue.promptTemplate, keyConfig, displayProfile);
                break;
            }
        }

        if (!string.IsNullOrEmpty(activeCuePrompt))
        {
            detailCommandText.text = activeCuePrompt;
        }
        else
        {
            detailCommandText.text = GuideDatabase.FormatCommandText(data.commandTemplate, keyConfig, displayProfile);
        }
    }

    // 項目が選択された時に右側の動画と解説テキストを切り替え、スクロール位置を追従させる
    private void OnGuideItemSelected(SpawnedGuideItem item)
    {
        if (item == null || item.data == null) return;
        currentSelectedItem = item;

        RefreshDetailView(item.data);
        ScrollToItem(item.button.GetComponent<RectTransform>());
    }

    // 子項目にマウスカーソルが乗ったらフォーカスを合わせる
    private void OnGuideItemHovered(SpawnedGuideItem item)
    {
        if (item == null || item.button == null || EventSystem.current == null) return;
        if (EventSystem.current.currentSelectedGameObject != item.button.gameObject)
        {
            SelectUIObject(item.button.gameObject);
        }
    }

    // 表示デバイス（K&M ⇔ GAMEPAD）を切り替え全表記を即時更新
    public void ToggleDisplayProfile()
    {
        displayProfile = (displayProfile == KeyConfigProfileType.KeyboardMouse)
            ? KeyConfigProfileType.Gamepad
            : KeyConfigProfileType.KeyboardMouse;

        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.ButtonClick);
        UpdateDisplayModeLabel();

        if (displayModeButton != null)
        {
            displayModeButton.transform.DOKill(complete: true);
            displayModeButton.transform.DOPunchScale(Vector3.one * 0.08f, 0.12f, vibrato: 1).SetUpdate(true);
        }

        GearType mainGear = (gearManager != null && gearManager.CurrentMainGear != null) ? gearManager.CurrentMainGear.gearType : GearType.Balance;
        GearType subGear = (gearManager != null && gearManager.CurrentSubGear != null) ? gearManager.CurrentSubGear.gearType : GearType.Balance;
        RefreshAllBadgesAndSynergyHighlights(mainGear, subGear);

        if (currentSelectedItem != null && currentSelectedItem.data != null)
        {
            RefreshDetailView(currentSelectedItem.data, restartVideo: false);
        }
    }

    // 表示切替ボタンのテキスト更新
    private void UpdateDisplayModeLabel()
    {
        if (displayModeText == null) return;
        displayModeText.text = (displayProfile == KeyConfigProfileType.KeyboardMouse)
            ? "表記：KEYBOARD / MOUSE"
            : "表記：GAMEPAD";
    }

    // 全子項目の右端バッジと現在シナジーのハイライトを更新
    private void RefreshAllBadgesAndSynergyHighlights(GearType mainGear, GearType subGear)
    {
        foreach (var list in sectionItems)
        {
            foreach (var item in list)
            {
                if (item == null || item.data == null) continue;

                bool isCurrentSynergy = (item.data.category == GuideCategory.Synergy) &&
                                        (item.data.targetMainGear == mainGear && item.data.targetSubGear == subGear);

                if (item.badgeText != null)
                {
                    if (isCurrentSynergy)
                    {
                        item.badgeText.text = "装備中";
                        item.badgeText.color = activeSynergyBadgeColor;
                    }
                    else
                    {
                        item.badgeText.text = GuideDatabase.FormatCommandText(item.data.badgeTemplate, keyConfig, displayProfile);
                        item.badgeText.color = Color.white;
                    }
                }
            }
        }
    }

    // 右側詳細エリア（タイトル・コマンド・解説・実演動画）を更新
    private void RefreshDetailView(GuideEntryData data, bool restartVideo = true)
    {
        if (detailTitleText != null) detailTitleText.text = data.title;
        if (detailCommandText != null)
        {
            detailCommandText.text = GuideDatabase.FormatCommandText(data.commandTemplate, keyConfig, displayProfile);
        }
        if (detailDescriptionText != null)
        {
            detailDescriptionText.text = GuideDatabase.FormatCommandText(data.descriptionTemplate, keyConfig, displayProfile);
        }

        if (restartVideo)
        {
            ApplyVideoClip(data.videoClip);
        }
    }

    // 実演動画またはプレースホルダーの切り替え再生
    private void ApplyVideoClip(VideoClip clip)
    {
        if (videoPlayer == null)
        {
            if (videoPreviewImage != null) videoPreviewImage.gameObject.SetActive(false);
            if (videoPlaceholder != null) videoPlaceholder.SetActive(true);
            return;
        }

        videoPlayer.Stop();

        if (clip != null)
        {
            if (videoPreviewImage != null) videoPreviewImage.gameObject.SetActive(true);
            if (videoPlaceholder != null) videoPlaceholder.SetActive(false);
            videoPlayer.clip = clip;
            videoPlayer.time = 0d;
            videoPlayer.Play();
        }
        else
        {
            if (videoPreviewImage != null) videoPreviewImage.gameObject.SetActive(false);
            if (videoPlaceholder != null) videoPlaceholder.SetActive(true);
        }
    }

    // 項目を保有している次または前のセクション番号を検索
    private int FindNextNonEmptySection(int fromIndex, int step)
    {
        int count = sections.Count;
        for (int offset = 1; offset <= count; offset++)
        {
            int idx = (fromIndex + step * offset + count * 2) % count;
            if (idx < sectionItems.Count && sectionItems[idx].Count > 0)
            {
                return idx;
            }
        }
        return fromIndex;
    }

    // アコーディオン開閉後にレイアウト再計算を実行
    private void ForceRebuildListLayout()
    {
        if (listScrollRect != null && listScrollRect.content != null)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(listScrollRect.content);
        }
        else if (sections.Count > 0 && sections[0].headerButton != null)
        {
            RectTransform parentRect = sections[0].headerButton.transform.parent as RectTransform;
            if (parentRect != null) LayoutRebuilder.ForceRebuildLayoutImmediate(parentRect);
        }
    }

    // ScrollRectがある場合に選択項目が画面内に収まるよう自動スクロール
    private void ScrollToItem(RectTransform itemRect)
    {
        if (listScrollRect == null || listScrollRect.content == null || itemRect == null) return;

        Canvas.ForceUpdateCanvases();
        RectTransform content = listScrollRect.content;
        RectTransform viewport = (listScrollRect.viewport != null) ? listScrollRect.viewport : (listScrollRect.transform as RectTransform);
        if (viewport == null) return;

        Bounds itemBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(viewport, itemRect);
        float viewportHeight = viewport.rect.height;
        float halfViewport = viewportHeight * 0.5f;

        if (itemBounds.max.y > halfViewport)
        {
            content.anchoredPosition -= new Vector2(0f, itemBounds.max.y - halfViewport + 12f);
        }
        else if (itemBounds.min.y < -halfViewport)
        {
            content.anchoredPosition += new Vector2(0f, (-halfViewport - itemBounds.min.y) + 12f);
        }
    }

    // 指定UIオブジェクトへ確実にフォーカスを合わせる
    private void SelectUIObject(GameObject target)
    {
        if (pauseMenuUI != null)
        {
            pauseMenuUI.SelectObject(target);
        }
        else if (EventSystem.current != null && target != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(target);
        }
    }

    // 上下単発入力を取得
    private int ReadVerticalStep()
    {
        if (Keyboard.current != null)
        {
            if (Keyboard.current.wKey.wasPressedThisFrame || Keyboard.current.upArrowKey.wasPressedThisFrame) return 1;
            if (Keyboard.current.sKey.wasPressedThisFrame || Keyboard.current.downArrowKey.wasPressedThisFrame) return -1;
        }
        if (Gamepad.current != null)
        {
            if (Gamepad.current.dpad.up.wasPressedThisFrame) return 1;
            if (Gamepad.current.dpad.down.wasPressedThisFrame) return -1;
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