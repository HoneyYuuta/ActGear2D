using System;
using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;

// BGM・ジングルの種別
public enum BGMType
{
    None,
    Title,
    Stage,
    Boss,
    StageClearJingle,
    Result
}

// 効果音（SE）の種別
public enum SoundType
{
    // システム・UI
    ButtonClick,
    GearSwap,
    GameOver,

    // プレイヤー機動・被弾
    Jump,
    Dash,
    WallKick,
    AirBoost,
    HoverStart,
    PlayerDamage,

    // チャージ共通
    ChargeLevelUp,

    // バランスメイン（剣）
    SwordSlash,
    SwordFinisher,
    SwordChargeWave,
    SwordAirSpin,
    SwordIssen,

    // ファイターメイン（拳）
    FighterPunch,
    FighterFinisher,
    FighterDive,
    FighterShoryu,
    FighterMajinken,
    FighterDashKick,
    JustEvade,
    ShundoCounter,

    // アーマーメイン（銃）
    GatlingShot,
    GatlingEnd,
    ShotgunBlast,
    BeamSwordStart,
    ShieldTackle,
    HomingMissile,

    // サブ武器
    BusterLv0,
    BusterLv1,
    BusterLv2,
    BusterLv3,
    KiPalm,
    KiBullet,
    AuraBuff,
    RocketLaunch,
    NapalmLaunch,
    FlakLaunch,
    MegaCannonCharge,
    MegaCannonFire,

    // ヒット・エフェクト・敵
    HitLight,
    HitHeavy,
    ShieldDeflect,
    ShieldBreak,
    Explosion,
    EnemyExplosion,
    WallHit,
    EnemyShoot,

    // 技ごとの細分化追加枠（既存番号ズレ防止のため末尾追加）
    SwordChargeLv1,
    SwordChargeLv2,
    SwordMirage,
    FighterDiveHop,
    FighterDiveLand,
    FighterDashKickHop,
    FighterMiniShoryu,
    FighterMiniDive,
    FighterMiniSlam,
    GatlingReady,
    BeamSwordEnd,
    ShieldTackleCharge,
    RocketCharge,
    MegaCannonEnd,
    ItemHeal,
    ItemETank,
    Checkpoint
}

[Serializable]
public class BGMEntry
{
    public BGMType bgmType;
    public AudioClip clip;
    [Range(0f, 1f)] public float volume = 0.7f;
    public bool loop = true;
}

[Serializable]
public class SoundEntry
{
    public SoundType soundType;
    public AudioClip clip;
    [Range(0f, 1f)] public float volume = 1.0f;
    [Tooltip("連続再生時のピッチランダム揺らぎ幅（0.05 = 0.95〜1.05倍）")]
    [Range(0f, 0.3f)] public float pitchVariance = 0.05f;
    [Tooltip("同じSEの連続発音を制限する最短間隔（秒）")]
    [Range(0f, 0.2f)] public float cooldown = 0.04f;
}

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ゲーム全体のBGM・クリアジングル・効果音（SE）を一元管理する永続オーディオマネージャー。
/// 
/// 主な担当機能：
/// 1. DontDestroyOnLoadによるシーン跨ぎのBGM継続・フェード切り替え・ジングル単発再生
/// 2. 複数AudioSourceチャンネルプールによる独立ピッチでのSE同時再生
/// 3. ピッチランダム揺らぎと最短クールダウン制限による連射・多段ヒット時の音割れ防止
/// 4. ジャスト回避スロー演出連動（BGMピッチ・音量の滑らかな一時低下と復帰）
/// 5. マスターBGM・SEボリューム管理（将来のポーズ・設定画面対応）
/// =========================================================================================
/// </summary>
public class SoundManager : MonoBehaviour
{
    [Header("全体ボリューム・チャンネル設定")]
    [SerializeField][Range(0f, 1f)] private float globalMasterVolume = 1.0f;
    [SerializeField][Range(0f, 1f)] private float masterBgmVolume = 1.0f;
    [SerializeField][Range(0f, 1f)] private float masterSeVolume = 1.0f;
    [SerializeField] private int seChannelCount = 16;

    [Header("スローモーション時のBGM演出設定")]
    [SerializeField] private float slowMotionBgmPitch = 0.65f;
    [SerializeField][Range(0f, 1f)] private float slowMotionBgmVolumeRatio = 0.45f;

    [Header("BGM・ジングル登録リスト")]
    [SerializeField] private List<BGMEntry> bgmEntries = new List<BGMEntry>();

    [Header("効果音（SE）登録リスト")]
    [SerializeField] private List<SoundEntry> soundEntries = new List<SoundEntry>();

    public static SoundManager Instance { get; private set; }

    public float GlobalMasterVolume => globalMasterVolume;
    public float MasterBgmVolume => masterBgmVolume;
    public float MasterSeVolume => masterSeVolume;

    private AudioSource bgmSource;
    private AudioSource[] seChannels;
    private int seChannelIndex = 0;

    private readonly Dictionary<BGMType, BGMEntry> bgmDict = new Dictionary<BGMType, BGMEntry>();
    private readonly Dictionary<SoundType, SoundEntry> soundDict = new Dictionary<SoundType, SoundEntry>();
    private readonly Dictionary<SoundType, float> lastPlayTimeDict = new Dictionary<SoundType, float>();

    private BGMType currentBgmType = BGMType.None;
    private float currentEntryBgmVolume = 0.7f;
    private bool isSlowMotionAudio = false;
    private Tween bgmFadeTween;
    private Tween bgmSlowTween;

    private const string MasterVolKey = "ActGear2D_MasterVol";
    private const string BgmVolKey = "ActGear2D_BgmVol";
    private const string SeVolKey = "ActGear2D_SeVol";

    // シングルトン初期化・AudioSourceプール構築・登録辞書化・保存音量復元
    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        LoadVolumeSettings();
        SetupAudioSources();
        BuildDictionaries();
    }

    // 保存された音量を読み込み
    private void LoadVolumeSettings()
    {
        if (PlayerPrefs.HasKey(MasterVolKey)) globalMasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MasterVolKey));
        if (PlayerPrefs.HasKey(BgmVolKey)) masterBgmVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(BgmVolKey));
        if (PlayerPrefs.HasKey(SeVolKey)) masterSeVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SeVolKey));
    }

    // 破棄時のTweenと参照クリア
    void OnDestroy()
    {
        bgmFadeTween?.Kill();
        bgmSlowTween?.Kill();
        if (Instance == this)
        {
            Instance = null;
        }
    }

    // BGM用1つ＋SE用複数チャンネルのAudioSourceを自動生成
    private void SetupAudioSources()
    {
        GameObject bgmObj = new GameObject("BGM_Source");
        bgmObj.transform.SetParent(transform);
        bgmSource = bgmObj.AddComponent<AudioSource>();
        bgmSource.playOnAwake = false;
        bgmSource.loop = true;

        int count = Mathf.Max(4, seChannelCount);
        seChannels = new AudioSource[count];
        for (int i = 0; i < count; i++)
        {
            GameObject seObj = new GameObject($"SE_Channel_{i}");
            seObj.transform.SetParent(transform);
            AudioSource source = seObj.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            seChannels[i] = source;
        }
    }

    // Inspectorのリストを検索用Dictionaryへ登録
    private void BuildDictionaries()
    {
        bgmDict.Clear();
        foreach (var entry in bgmEntries)
        {
            if (entry.bgmType == BGMType.None) continue;
            if (!bgmDict.ContainsKey(entry.bgmType))
            {
                bgmDict[entry.bgmType] = entry;
            }
        }

        soundDict.Clear();
        foreach (var entry in soundEntries)
        {
            if (!soundDict.ContainsKey(entry.soundType))
            {
                soundDict[entry.soundType] = entry;
            }
        }
    }

    // BGMを再生・切り替えする（同曲再生中は重複頭出ししない）
    public void PlayBGM(BGMType type, float fadeDuration = 0.3f)
    {
        if (type == BGMType.None)
        {
            StopBGM(fadeDuration);
            return;
        }

        if (currentBgmType == type && bgmSource.isPlaying) return;

        if (!bgmDict.TryGetValue(type, out BGMEntry entry) || entry.clip == null)
        {
            StopBGM(fadeDuration);
            currentBgmType = type;
            return;
        }

        currentBgmType = type;
        currentEntryBgmVolume = entry.volume;
        ResetSlowMotionImmediate();

        bgmFadeTween?.Kill();
        float targetVol = GetTargetBgmVolume();

        if (fadeDuration <= 0f || !bgmSource.isPlaying)
        {
            bgmSource.clip = entry.clip;
            bgmSource.loop = entry.loop;
            bgmSource.pitch = 1f;
            bgmSource.volume = targetVol;
            bgmSource.Play();
        }
        else
        {
            Sequence seq = DOTween.Sequence();
            seq.Append(bgmSource.DOFade(0f, fadeDuration * 0.5f))
               .AppendCallback(() =>
               {
                   bgmSource.clip = entry.clip;
                   bgmSource.loop = entry.loop;
                   bgmSource.pitch = 1f;
                   bgmSource.Play();
               })
               .Append(bgmSource.DOFade(targetVol, fadeDuration * 0.5f))
               .SetUpdate(true);
            bgmFadeTween = seq;
        }
    }

    // クリアジングルなどの単発曲再生（既存BGMを即止めてループなしで再生）
    public void PlayJingle(BGMType jingleType)
    {
        bgmFadeTween?.Kill();
        ResetSlowMotionImmediate();
        bgmSource.Stop();

        currentBgmType = jingleType;
        if (!bgmDict.TryGetValue(jingleType, out BGMEntry entry) || entry.clip == null) return;

        currentEntryBgmVolume = entry.volume;
        bgmSource.clip = entry.clip;
        bgmSource.loop = false;
        bgmSource.pitch = 1f;
        bgmSource.volume = GetTargetBgmVolume();
        bgmSource.Play();
    }

    // BGMをフェードアウトして停止
    public void StopBGM(float fadeDuration = 0.3f)
    {
        currentBgmType = BGMType.None;
        bgmFadeTween?.Kill();
        ResetSlowMotionImmediate();

        if (!bgmSource.isPlaying) return;

        if (fadeDuration <= 0f)
        {
            bgmSource.Stop();
        }
        else
        {
            bgmFadeTween = bgmSource.DOFade(0f, fadeDuration)
                .SetUpdate(true)
                .OnComplete(() => bgmSource.Stop());
        }
    }

    // ジャスト回避スロー演出連動：BGMのピッチと音量を滑らかに落とす・戻す
    public void SetSlowMotionAudio(bool active)
    {
        if (isSlowMotionAudio == active) return;
        isSlowMotionAudio = active;

        bgmSlowTween?.Kill();

        float targetPitch = active ? slowMotionBgmPitch : 1f;
        float targetVol = GetTargetBgmVolume();
        float duration = active ? 0.08f : 0.15f;

        Sequence seq = DOTween.Sequence();
        seq.Append(bgmSource.DOPitch(targetPitch, duration))
           .Join(bgmSource.DOFade(targetVol, duration))
           .SetUpdate(true);
        bgmSlowTween = seq;
    }

    // 指定した効果音をクールダウンとピッチランダム微調整付きで再生
    public void PlaySE(SoundType type, float volumeMultiplier = 1f)
    {
        if (!soundDict.TryGetValue(type, out SoundEntry entry) || entry.clip == null) return;

        float now = Time.unscaledTime;
        if (entry.cooldown > 0f && lastPlayTimeDict.TryGetValue(type, out float lastTime))
        {
            if (now - lastTime < entry.cooldown) return;
        }
        lastPlayTimeDict[type] = now;

        AudioSource channel = GetAvailableSeChannel();
        if (channel == null) return;

        float pitch = 1f;
        if (entry.pitchVariance > 0f)
        {
            pitch += UnityEngine.Random.Range(-entry.pitchVariance, entry.pitchVariance);
        }

        channel.clip = entry.clip;
        channel.pitch = pitch;
        channel.volume = Mathf.Clamp01(entry.volume * masterSeVolume * globalMasterVolume * volumeMultiplier);
        channel.Play();
    }

    // 全体のMASTER音量変更（オプション画面向け・自動保存）
    public void SetGlobalMasterVolume(float volume)
    {
        globalMasterVolume = Mathf.Clamp01(volume);
        PlayerPrefs.SetFloat(MasterVolKey, globalMasterVolume);
        PlayerPrefs.Save();
        if (bgmSource != null && bgmSource.isPlaying)
        {
            bgmSource.volume = GetTargetBgmVolume();
        }
    }

    // BGM全体のマスター音量変更（オプション画面向け・自動保存）
    public void SetBgmVolume(float volume)
    {
        masterBgmVolume = Mathf.Clamp01(volume);
        PlayerPrefs.SetFloat(BgmVolKey, masterBgmVolume);
        PlayerPrefs.Save();
        if (bgmSource != null && bgmSource.isPlaying)
        {
            bgmSource.volume = GetTargetBgmVolume();
        }
    }

    // SE全体のマスター音量変更（オプション画面向け・自動保存）
    public void SetSeVolume(float volume)
    {
        masterSeVolume = Mathf.Clamp01(volume);
        PlayerPrefs.SetFloat(SeVolKey, masterSeVolume);
        PlayerPrefs.Save();
    }

    // スロー状態とMASTER音量を加味した現在の目標BGM音量を算出
    private float GetTargetBgmVolume()
    {
        float baseVol = currentEntryBgmVolume * masterBgmVolume * globalMasterVolume;
        return isSlowMotionAudio ? (baseVol * slowMotionBgmVolumeRatio) : baseVol;
    }

    // スロー演出の即時リセット
    private void ResetSlowMotionImmediate()
    {
        isSlowMotionAudio = false;
        bgmSlowTween?.Kill();
        if (bgmSource != null) bgmSource.pitch = 1f;
    }

    // 空いているSEチャンネル（または一番古いチャンネル）を取得
    private AudioSource GetAvailableSeChannel()
    {
        if (seChannels == null || seChannels.Length == 0) return null;

        for (int i = 0; i < seChannels.Length; i++)
        {
            int idx = (seChannelIndex + i) % seChannels.Length;
            if (!seChannels[idx].isPlaying)
            {
                seChannelIndex = (idx + 1) % seChannels.Length;
                return seChannels[idx];
            }
        }

        AudioSource fallback = seChannels[seChannelIndex];
        seChannelIndex = (seChannelIndex + 1) % seChannels.Length;
        return fallback;
    }
}