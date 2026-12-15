using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;
using TMPro;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ポーズメニュー内の「GUIDE」タブUIを統括するクラス。
/// 
/// 主な担当機能：
/// 1. GuideDatabaseのCategories定義に基づく見出し・子項目アコーディオンの完全自動生成
/// 2. 左端ピボット基準の強調拡大（見切れ防止）＋上下シームレス見出し跨ぎ制御
/// 3. 右側実演動画（VideoPlayer + RenderTexture自動生成、ポーズ中Unscaled再生＆Cue同期）
/// 4. K&M / GAMEPADの表示切替ボタンおよび左右入力でのリアルタイムキーコン表記更新
/// 5. 技の詳細解説をPauseMenuUIの下部帯（FooterDescriptionBar）へ自動出力
/// =========================================================================================
/// </summary>
public class GuidePanelUI : MonoBehaviour
{
    [Header("親ポーズメニュー・データベース")]
    [SerializeField] private PauseMenuUI pauseMenuUI;
    [SerializeField] private GuideDatabase guideDatabase;

    [Header("左側：アコーディオン生成設定")]
    [SerializeField] private Transform sectionsParent;
    [SerializeField] private Button headerTemplateButton;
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

    private class SpawnedSection
    {
        public GuideCategoryData categoryData;
        public Button headerButton;
        public Transform itemsContainer;
        public List<SpawnedGuideItem> items = new List<SpawnedGuideItem>();
    }

    private class SpawnedGuideItem
    {
        public GuideEntryData data;
        public Button button;
        public TextMeshProUGUI titleText;
        public TextMeshProUGUI badgeText;
        public Color defaultBadgeColor;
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

    private readonly List<SpawnedSection> spawnedSections = new List<SpawnedSection>();
    private int openSectionIndex = 0;
    private SpawnedGuideItem currentSelectedItem;
    private KeyConfigProfileType displayProfile = KeyConfigProfileType.KeyboardMouse;

    private GearManager gearManager;
    private KeyConfigManager keyConfig;
    private RenderTexture runtimeRenderTexture;
    private float hoverOpenCooldown = 0f;
    private float navCooldown = 0f;
    private float verticalHoldTimer = 0f;
    private int lastVerticalDir = 0;

    // 参照確保と動画プレイヤー・テンプレート初期化
    void Awake()
    {
        keyConfig = KeyConfigManager.EnsureInstance();
        if (pauseMenuUI == null) pauseMenuUI = GetComponentInParent<PauseMenuUI>();
        if (guideDatabase == null) guideDatabase = ScriptableObject.CreateInstance<GuideDatabase>();

        if (sectionsParent == null && listScrollRect != null) sectionsParent = listScrollRect.content;
        if (headerTemplateButton != null) headerTemplateButton.gameObject.SetActive(false);
        if (itemTemplateButton != null) itemTemplateButton.gameObject.SetActive(false);

        SetupDisplayModeButton();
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

    // GUIDEタブが開かれた時に現在の装備ギアと最新DBでリストを再構築して先頭を開く
    public void OnTabOpened()
    {
        if (gearManager == null) gearManager = FindAnyObjectByType<GearManager>();
        if (keyConfig == null) keyConfig = KeyConfigManager.EnsureInstance();

        if (detailDescriptionText != null)
        {
            detailDescriptionText.gameObject.SetActive(false);
        }

        RebuildAllSections();
        UpdateDisplayModeLabel();

        int firstOpen = (spawnedSections.Count > 0 && spawnedSections[0].items.Count > 0)
            ? 0
            : FindNextNonEmptySection(0, 1);
        OpenSection(firstOpen, focusFirstItem: true, playSound: false);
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

    // GuideDatabaseの見出しリストと現在の装備ギアからアコーディオン全体を再生成
    private void RebuildAllSections()
    {
        GearType mainGear = (gearManager != null && gearManager.CurrentMainGear != null) ? gearManager.CurrentMainGear.gearType : GearType.Balance;
        GearType subGear = (gearManager != null && gearManager.CurrentSubGear != null) ? gearManager.CurrentSubGear.gearType : GearType.Balance;

        ClearSpawnedSections();

        if (sectionsParent == null || headerTemplateButton == null || itemTemplateButton == null) return;

        // 配置先に残っていたテンプレート以外の旧オブジェクトを整理
        CleanupUnmanagedChildren();

        List<GuideCategoryData> categories = guideDatabase.GetCategories();
        for (int i = 0; i < categories.Count; i++)
        {
            GuideCategoryData cat = categories[i];
            if (cat == null) continue;

            int secIdx = spawnedSections.Count;
            Button headerBtn = Instantiate(headerTemplateButton, sectionsParent);
            headerBtn.gameObject.SetActive(true);
            headerBtn.name = $"Header_{cat.categoryId}";
            headerBtn.navigation = new Navigation { mode = Navigation.Mode.None };

            TextMeshProUGUI headerLabel = headerBtn.GetComponentInChildren<TextMeshProUGUI>(true);
            if (headerLabel != null) headerLabel.text = cat.headerTitle;

            headerBtn.onClick.AddListener(() => OpenSection(secIdx, focusFirstItem: true, playSound: true));
            HeaderHoverHook headerHook = headerBtn.GetComponent<HeaderHoverHook>();
            if (headerHook == null) headerHook = headerBtn.gameObject.AddComponent<HeaderHoverHook>();
            headerHook.owner = this;
            headerHook.sectionIndex = secIdx;

            Transform containerTr = CreateItemsContainer(cat.categoryId);

            SpawnedSection spawnedSec = new SpawnedSection
            {
                categoryData = cat,
                headerButton = headerBtn,
                itemsContainer = containerTr
            };

            List<GuideEntryData> entries = guideDatabase.GetEntries(cat.categoryId, mainGear, subGear);
            foreach (var entry in entries)
            {
                Button newBtn = Instantiate(itemTemplateButton, containerTr);
                newBtn.gameObject.SetActive(true);
                newBtn.navigation = new Navigation { mode = Navigation.Mode.None };

                // 左端ピボットにすることで選択拡大時に左側の文字が見切れないようにする
                RectTransform itemRt = newBtn.GetComponent<RectTransform>();
                if (itemRt != null) itemRt.pivot = new Vector2(0f, 0.5f);

                TextMeshProUGUI[] labels = newBtn.GetComponentsInChildren<TextMeshProUGUI>(true);
                TextMeshProUGUI titleTmp = (labels.Length > 0) ? labels[0] : null;
                TextMeshProUGUI badgeTmp = (labels.Length > 1) ? labels[1] : null;

                if (titleTmp != null) titleTmp.text = entry.title;

                SpawnedGuideItem spawnedItem = new SpawnedGuideItem
                {
                    data = entry,
                    button = newBtn,
                    titleText = titleTmp,
                    badgeText = badgeTmp,
                    defaultBadgeColor = (badgeTmp != null) ? badgeTmp.color : Color.black,
                    sectionIndex = secIdx
                };

                PauseMenuSelectableItem selectableItem = newBtn.GetComponent<PauseMenuSelectableItem>();
                if (selectableItem == null)
                {
                    selectableItem = newBtn.gameObject.AddComponent<PauseMenuSelectableItem>();
                }
                selectableItem.SetExpandFromLeftPivot(true);

                GuideItemHook hook = newBtn.GetComponent<GuideItemHook>();
                if (hook == null) hook = newBtn.gameObject.AddComponent<GuideItemHook>();
                hook.owner = this;
                hook.item = spawnedItem;

                spawnedSec.items.Add(spawnedItem);
            }

            spawnedSections.Add(spawnedSec);
        }

        RefreshAllBadgesAndSynergyHighlights(mainGear, subGear);
    }

    // 見出しに紐づく子項目コンテナを自動生成（左隙間ゼロ・右側拡大余白あり）
    private Transform CreateItemsContainer(string categoryId)
    {
        GameObject obj = new GameObject($"Items_{categoryId}", typeof(RectTransform));
        obj.transform.SetParent(sectionsParent, false);

        VerticalLayoutGroup vlg = obj.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(0, 48, 4, 4);
        vlg.spacing = 4f;
        vlg.childAlignment = TextAnchor.UpperLeft;
        vlg.childControlWidth = true;
        vlg.childControlHeight = false;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        ContentSizeFitter fitter = obj.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        return obj.transform;
    }

    // テンプレート以外の既存静的見出し・コンテナが残っていれば非表示にする
    private void CleanupUnmanagedChildren()
    {
        for (int i = sectionsParent.childCount - 1; i >= 0; i--)
        {
            Transform child = sectionsParent.GetChild(i);
            if (headerTemplateButton != null && child == headerTemplateButton.transform) continue;
            if (itemTemplateButton != null && child == itemTemplateButton.transform) continue;
            child.gameObject.SetActive(false);
        }
    }

    // 動的生成した見出し・コンテナ・子項目をすべて破棄
    private void ClearSpawnedSections()
    {
        foreach (var sec in spawnedSections)
        {
            if (sec == null) continue;
            if (sec.headerButton != null) Destroy(sec.headerButton.gameObject);
            if (sec.itemsContainer != null) Destroy(sec.itemsContainer.gameObject);
        }
        spawnedSections.Clear();
    }

    // 指定見出しのみ展開し、他見出しを閉じる
    private void OpenSection(int targetIndex, bool focusFirstItem, bool playSound, bool focusLastInstead = false)
    {
        if (spawnedSections.Count == 0) return;

        int clampedIdx = (targetIndex % spawnedSections.Count + spawnedSections.Count) % spawnedSections.Count;
        openSectionIndex = clampedIdx;
        hoverOpenCooldown = 0.16f;

        for (int i = 0; i < spawnedSections.Count; i++)
        {
            bool isOpen = (i == openSectionIndex);
            if (spawnedSections[i].itemsContainer != null)
            {
                spawnedSections[i].itemsContainer.gameObject.SetActive(isOpen);
            }
            if (spawnedSections[i].headerButton != null)
            {
                var headerLabel = spawnedSections[i].headerButton.GetComponentInChildren<TextMeshProUGUI>(true);
                if (headerLabel != null) headerLabel.color = isOpen ? activeHeaderColor : inactiveHeaderColor;
            }
        }

        ForceRebuildListLayout();

        // 見出し切替直前に残っていたスクロール慣性と位置ズレをリセット
        if (listScrollRect != null && listScrollRect.content != null)
        {
            listScrollRect.velocity = Vector2.zero;
            if (!focusLastInstead)
            {
                listScrollRect.content.anchoredPosition = new Vector2(listScrollRect.content.anchoredPosition.x, 0f);
            }
        }

        if (playSound && SoundManager.Instance != null)
        {
            SoundManager.Instance.PlaySE(SoundType.ButtonClick);
        }

        if (openSectionIndex < spawnedSections.Count && spawnedSections[openSectionIndex].items.Count > 0)
        {
            List<SpawnedGuideItem> activeList = spawnedSections[openSectionIndex].items;
            SpawnedGuideItem targetItem = focusLastInstead ? activeList[activeList.Count - 1] : activeList[0];

            if (focusFirstItem && targetItem.button != null)
            {
                SelectUIObject(targetItem.button.gameObject);
            }
        }
    }

    // マウスが閉じた見出しに乗った時にその見出しを開く
    private void OnHeaderHovered(int sectionIndex)
    {
        if (hoverOpenCooldown > 0f || sectionIndex == openSectionIndex) return;
        OpenSection(sectionIndex, focusFirstItem: true, playSound: true);
    }

    // 毎フレームの上下移動・見出し跨ぎ・左右切替・動画Cue同期監視
    void Update()
    {
        if (!PauseManager.IsPaused) return;

        if (hoverOpenCooldown > 0f) hoverOpenCooldown -= Time.unscaledDeltaTime;
        if (navCooldown > 0f) navCooldown -= Time.unscaledDeltaTime;

        HandleVerticalNavigation();
        HandleDisplayToggleInput();
        UpdateVideoCuePrompt();
    }

    // 単押し1段移動・長押し連続移動・端での自動見出し跨ぎを一元制御
    private void HandleVerticalNavigation()
    {
        if (currentSelectedItem == null || openSectionIndex >= spawnedSections.Count) return;

        List<SpawnedGuideItem> activeList = spawnedSections[openSectionIndex].items;
        if (activeList.Count == 0) return;

        int vDir = ReadVerticalHeldDirection();
        if (vDir == 0)
        {
            lastVerticalDir = 0;
            verticalHoldTimer = 0f;
            return;
        }

        bool shouldMove = false;
        if (vDir != lastVerticalDir)
        {
            shouldMove = true;
            lastVerticalDir = vDir;
            verticalHoldTimer = 0.35f;
        }
        else
        {
            verticalHoldTimer -= Time.unscaledDeltaTime;
            if (verticalHoldTimer <= 0f)
            {
                shouldMove = true;
                verticalHoldTimer = 0.085f;
            }
        }

        if (!shouldMove) return;

        int currentIdx = activeList.IndexOf(currentSelectedItem);
        if (currentIdx < 0) return;

        if (vDir > 0)
        {
            if (currentIdx > 0)
            {
                if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.ButtonClick);
                SelectUIObject(activeList[currentIdx - 1].button.gameObject);
            }
            else
            {
                int prevSec = FindNextNonEmptySection(openSectionIndex, -1);
                OpenSection(prevSec, focusFirstItem: true, playSound: true, focusLastInstead: true);
            }
        }
        else
        {
            if (currentIdx < activeList.Count - 1)
            {
                if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.ButtonClick);
                SelectUIObject(activeList[currentIdx + 1].button.gameObject);
            }
            else
            {
                int nextSec = FindNextNonEmptySection(openSectionIndex, 1);
                OpenSection(nextSec, focusFirstItem: true, playSound: true, focusLastInstead: false);
            }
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
            if (currentSelectedItem.button != null)
            {
                SelectUIObject(currentSelectedItem.button.gameObject);
            }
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
        foreach (var sec in spawnedSections)
        {
            if (sec == null) continue;
            bool isSynergySec = (sec.categoryData != null && sec.categoryData.highlightCurrentSynergy);

            foreach (var item in sec.items)
            {
                if (item == null || item.data == null) continue;

                bool isCurrentSynergy = isSynergySec &&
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
                        item.badgeText.color = item.defaultBadgeColor;
                    }
                }
            }
        }
    }

    // 右側詳細エリア（タイトル・コマンド・実演動画）と下部説明帯の解説を更新
    private void RefreshDetailView(GuideEntryData data, bool restartVideo = true)
    {
        if (detailTitleText != null) detailTitleText.text = data.title;
        if (detailCommandText != null)
        {
            detailCommandText.text = GuideDatabase.FormatCommandText(data.commandTemplate, keyConfig, displayProfile);
        }

        string formattedDesc = GuideDatabase.FormatCommandText(data.descriptionTemplate, keyConfig, displayProfile);
        pauseMenuUI?.SetFooterDescriptionText(formattedDesc);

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
        int count = spawnedSections.Count;
        if (count == 0) return 0;

        for (int offset = 1; offset <= count; offset++)
        {
            int idx = (fromIndex + step * offset + count * 2) % count;
            if (spawnedSections[idx].items.Count > 0)
            {
                return idx;
            }
        }
        return fromIndex;
    }

    // 子コンテナから順にレイアウト再計算を行い、見出しとの重なりを防ぐ
    private void ForceRebuildListLayout()
    {
        for (int i = 0; i < spawnedSections.Count; i++)
        {
            var sec = spawnedSections[i];
            if (sec == null || sec.itemsContainer == null || !sec.itemsContainer.gameObject.activeSelf) continue;

            RectTransform secRect = sec.itemsContainer as RectTransform;
            if (secRect == null) continue;

            LayoutRebuilder.ForceRebuildLayoutImmediate(secRect);
            float preferredH = LayoutUtility.GetPreferredHeight(secRect);
            secRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, preferredH);

            LayoutElement le = secRect.GetComponent<LayoutElement>();
            if (le == null) le = secRect.gameObject.AddComponent<LayoutElement>();
            le.minHeight = preferredH;
            le.preferredHeight = preferredH;
        }

        RectTransform contentRect = (listScrollRect != null && listScrollRect.content != null)
            ? listScrollRect.content
            : (sectionsParent as RectTransform);
        if (contentRect != null) LayoutRebuilder.ForceRebuildLayoutImmediate(contentRect);
    }

    // ScrollRectがある場合にPivot非依存の計算で選択項目が枠内に収まるよう滑らかに補正
    private void ScrollToItem(RectTransform itemRect)
    {
        if (listScrollRect == null || listScrollRect.content == null || itemRect == null) return;

        Canvas.ForceUpdateCanvases();
        RectTransform content = listScrollRect.content;
        RectTransform viewport = (listScrollRect.viewport != null) ? listScrollRect.viewport : (listScrollRect.transform as RectTransform);
        if (viewport == null) return;

        listScrollRect.velocity = Vector2.zero;

        float maxScrollY = Mathf.Max(0f, content.rect.height - viewport.rect.height);
        if (maxScrollY <= 0.5f)
        {
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, 0f);
            return;
        }

        Bounds itemBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(viewport, itemRect);
        float viewTop = viewport.rect.yMax;
        float viewBottom = viewport.rect.yMin;
        float margin = 12f;

        Vector2 pos = content.anchoredPosition;
        if (itemBounds.max.y > viewTop - margin)
        {
            pos.y -= (itemBounds.max.y - (viewTop - margin));
        }
        else if (itemBounds.min.y < viewBottom + margin)
        {
            pos.y += ((viewBottom + margin) - itemBounds.min.y);
        }

        pos.y = Mathf.Clamp(pos.y, 0f, maxScrollY);
        content.anchoredPosition = pos;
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