using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Video;

// 装備ギアに応じた表示条件
public enum GuideFilterMode
{
    Always = 0,          // 常に表示
    MatchMain = 1,       // 指定メインギア装備時
    MatchSub = 2,        // 指定サブギア装備時
    MatchBoth = 3,       // 指定メイン×サブ装備時
    MatchMainSubNot = 4  // 指定メイン装備かつ指定サブ以外の時
}

// 動画再生時間に合わせてボタン表示を切り替える任意タイムライン枠
[Serializable]
public class GuideVideoCue
{
    [Tooltip("表示開始時間（秒）")]
    public float startTime = 0f;
    [Tooltip("表示終了時間（秒）")]
    public float endTime = 1f;
    [Tooltip("表示するボタン操作テキスト（{Attack}等のタグ使用可）")]
    public string promptTemplate;
}

// 自由に追加・編集できる見出し（カテゴリ）定義データ
[Serializable]
public class GuideCategoryData
{
    [Tooltip("項目と紐づける識別ID（例: Basic, Mobility, Offense, Synergy）")]
    public string categoryId;
    [Tooltip("画面に表示する見出しタイトル（例: ▼ 基本操作）")]
    public string headerTitle;
    [Tooltip("装備中のメイン×サブに一致する項目へ「装備中」バッジを出すか")]
    public bool highlightCurrentSynergy = false;
}

// ガイド1項目分のデータ
[Serializable]
public class GuideEntryData
{
    [Tooltip("所属する見出しのcategoryId")]
    public string categoryId = "Basic";
    public GuideFilterMode filterMode = GuideFilterMode.Always;
    public GearType targetMainGear = GearType.Balance;
    public GearType targetSubGear = GearType.Balance;

    [Header("表示テキスト（{Jump} {Dash} {Attack} {SubAttack} 等でキーコン連動）")]
    public string title;
    [Tooltip("左リスト右端の短縮バッジ表記")]
    public string badgeTemplate;
    [Tooltip("動画下枠に表示する操作コマンド")]
    [TextArea(1, 2)] public string commandTemplate;
    [Tooltip("動画下枠に表示する技の解説")]
    [TextArea(2, 5)] public string descriptionTemplate;

    [Header("実演動画設定（任意）")]
    public VideoClip videoClip;
    [Tooltip("動画の再生秒数に合わせてボタン表示を変えたい場合のみ設定")]
    public List<GuideVideoCue> videoCues = new List<GuideVideoCue>();

    // 現在の装備ギア構成でこの項目を表示すべきか判定
    public bool MatchesGear(GearType mainGear, GearType subGear)
    {
        return filterMode switch
        {
            GuideFilterMode.Always => true,
            GuideFilterMode.MatchMain => mainGear == targetMainGear,
            GuideFilterMode.MatchSub => subGear == targetSubGear,
            GuideFilterMode.MatchBoth => mainGear == targetMainGear && subGear == targetSubGear,
            GuideFilterMode.MatchMainSubNot => mainGear == targetMainGear && subGear != targetSubGear,
            _ => true
        };
    }
}

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ポーズメニュー「GUIDE」画面の見出し定義と各解説・実演動画（VideoClip / Cue）を
/// 一元管理するScriptableObjectデータベース。
/// 
/// 主な担当機能：
/// 1. 自由編集可能な見出し（Categories）および項目（Entries）の保持
/// 2. 現在の装備ギア構成に応じた表示項目の自動フィルタリング
/// 3. KeyConfigManagerの最新設定に基づくコマンドタグ（{Attack}等）のリアルタイム置換
/// 4. 未登録時の標準ガイドデータ一式の自動構築およびInspector用テンプレート流し込み
/// =========================================================================================
/// </summary>
[CreateAssetMenu(fileName = "GuideDatabase", menuName = "ActGear/GuideDatabase")]
public class GuideDatabase : ScriptableObject
{
    [Header("見出し（カテゴリ）リスト：ここで増減・並び替え可能")]
    [SerializeField] private List<GuideCategoryData> categories = new List<GuideCategoryData>();

    [Header("ガイド項目リスト（空の時はコード内蔵の標準データを自動使用）")]
    [SerializeField] private List<GuideEntryData> entries = new List<GuideEntryData>();

    private List<GuideCategoryData> runtimeFallbackCategories;
    private List<GuideEntryData> runtimeFallbackEntries;

    // 登録されている見出しリストを取得（空時は標準4見出しを返す）
    public List<GuideCategoryData> GetCategories()
    {
        if (categories != null && categories.Count > 0) return categories;
        if (runtimeFallbackCategories == null) runtimeFallbackCategories = BuildDefaultCategoriesList();
        return runtimeFallbackCategories;
    }

    // 指定見出しIDと現在のギア構成に一致する項目一覧を取得
    public List<GuideEntryData> GetEntries(string categoryId, GearType mainGear, GearType subGear)
    {
        List<GuideEntryData> source = (entries != null && entries.Count > 0) ? entries : GetOrBuildDefaultEntries();
        List<GuideEntryData> result = new List<GuideEntryData>();

        foreach (var entry in source)
        {
            if (entry != null && entry.categoryId == categoryId && entry.MatchesGear(mainGear, subGear))
            {
                result.Add(entry);
            }
        }
        return result;
    }

    // テンプレート文字列内の操作タグを指定プロファイルの現在キー名へ置換
    public static string FormatCommandText(string template, KeyConfigManager keyConfig, KeyConfigProfileType profile)
    {
        if (string.IsNullOrEmpty(template)) return string.Empty;

        string moveText = (profile == KeyConfigProfileType.KeyboardMouse) ? "A / D" : "L-Stick / D-Pad";
        string aimText = (profile == KeyConfigProfileType.KeyboardMouse) ? "W / S" : "L-Stick Up/Down";

        string result = template
            .Replace("{Move}", moveText)
            .Replace("{Aim}", aimText);

        if (keyConfig != null)
        {
            result = result
                .Replace("{Jump}", keyConfig.GetBinding(profile, GameAction.Jump).GetDisplayName())
                .Replace("{Dash}", keyConfig.GetBinding(profile, GameAction.Dash).GetDisplayName())
                .Replace("{Attack}", keyConfig.GetBinding(profile, GameAction.Attack).GetDisplayName())
                .Replace("{SubAttack}", keyConfig.GetBinding(profile, GameAction.SubAttack).GetDisplayName())
                .Replace("{SwapMainNext}", keyConfig.GetBinding(profile, GameAction.SwapMainNext).GetDisplayName())
                .Replace("{SwapMainPrev}", keyConfig.GetBinding(profile, GameAction.SwapMainPrev).GetDisplayName())
                .Replace("{SwapSubNext}", keyConfig.GetBinding(profile, GameAction.SwapSubNext).GetDisplayName())
                .Replace("{SwapSubPrev}", keyConfig.GetBinding(profile, GameAction.SwapSubPrev).GetDisplayName());
        }

        return result;
    }

    // Inspectorのメニューから標準見出し・標準項目データをリストへ流し込む編集支援機能
    [ContextMenu("Populate Default Guide Entries")]
    private void PopulateDefaultEntriesInInspector()
    {
        categories = BuildDefaultCategoriesList();
        entries = BuildDefaultEntriesList();
    }

    // 未登録時のランタイム標準データ取得
    private List<GuideEntryData> GetOrBuildDefaultEntries()
    {
        if (runtimeFallbackEntries == null)
        {
            runtimeFallbackEntries = BuildDefaultEntriesList();
        }
        return runtimeFallbackEntries;
    }

    // 標準4見出しリストを構築
    public static List<GuideCategoryData> BuildDefaultCategoriesList()
    {
        return new List<GuideCategoryData>
        {
            new GuideCategoryData { categoryId = "Basic", headerTitle = "▼ 基本操作", highlightCurrentSynergy = false },
            new GuideCategoryData { categoryId = "Mobility", headerTitle = "▼ 立ち回り系", highlightCurrentSynergy = false },
            new GuideCategoryData { categoryId = "Offense", headerTitle = "▼ 攻撃系", highlightCurrentSynergy = false },
            new GuideCategoryData { categoryId = "Synergy", headerTitle = "▼ 全シナジー一覧", highlightCurrentSynergy = true }
        };
    }

    // 本作の実装仕様に沿った標準ガイドデータ一式を構築
    public static List<GuideEntryData> BuildDefaultEntriesList()
    {
        List<GuideEntryData> list = new List<GuideEntryData>();

        // 1. 基本操作
        list.Add(Make("Basic", GuideFilterMode.Always, GearType.Balance, GearType.Balance,
            "移動・ジャンプ・壁蹴り", "{Move} / {Jump}",
            "移動: [{Move}] ／ ジャンプ: [{Jump}]（壁接触中 [{Jump}] で壁蹴り）",
            "左右移動と可変ジャンプでステージを駆け抜けます。壁に張り付いてずり落ちながらジャンプすると壁蹴りが可能です。"));

        list.Add(Make("Basic", GuideFilterMode.Always, GearType.Balance, GearType.Balance,
            "ダッシュ・ダッシュジャンプ", "{Dash}",
            "ダッシュ: [{Dash}] ／ ダッシュ中に [{Jump}] で高速ジャンプ",
            "高速移動のダッシュと、勢いを乗せたダッシュジャンプを繰り出します。壁蹴り時にダッシュを押していると遠くへ跳べます。"));

        list.Add(Make("Basic", GuideFilterMode.Always, GearType.Balance, GearType.Balance,
            "攻撃・チャージの仕組み", "{Attack} / {SubAttack}",
            "短押し: 通常技 ／ 長押し: チャージ（緑 Lv1 → 青 Lv2 → 赤 Lv3）",
            "メイン攻撃とサブ攻撃はどちらも長押しでチャージできます。武器が光ったら離すと強力なチャージ技を放ちます（Lv3はサブARMOR時のみ解放）。"));

        list.Add(Make("Basic", GuideFilterMode.Always, GearType.Balance, GearType.Balance,
            "リアルタイムギアチェンジ", "{SwapMainNext} / {SwapSubNext}",
            "メイン切替: [{SwapMainNext}] / [{SwapMainPrev}]　サブ切替: [{SwapSubNext}] / [{SwapSubPrev}]",
            "戦闘中いつでもメイン・サブギアを切り替えられます。メインは武器と基礎移動性能、サブは特殊能力とサブ武装を決定します。"));

        // 2. 立ち回り系
        list.Add(Make("Mobility", GuideFilterMode.MatchSub, GearType.Balance, GearType.Balance,
            "パッシブ：チャージ短縮", "常時発動",
            "常時パッシブ（サブギア：BALANCE）",
            "メイン・サブを問わず、あらゆるチャージ技の溜め時間が短縮されます。"));

        list.Add(Make("Mobility", GuideFilterMode.MatchSub, GearType.Balance, GearType.Fighter,
            "パッシブ：ダッシュキャンセル", "{Dash}",
            "攻撃中や硬直中に [{Dash}] で即座にステップキャンセル",
            "地上で攻撃モーションや後隙をダッシュで即座にキャンセルできます。溜めていたチャージも維持されたまま攻め続けられます。"));

        list.Add(Make("Mobility", GuideFilterMode.MatchSub, GearType.Balance, GearType.Armor,
            "パッシブ：赤チャージ解放", "長押し Lv3",
            "[{Attack}] または [{SubAttack}] を最大（赤発光）まで長押し",
            "全武器で通常よりさらに強力な「Lv3 つよチャージ」が解放されます。"));

        list.Add(Make("Mobility", GuideFilterMode.MatchBoth, GearType.Balance, GearType.Balance,
            "空中ホバー", "空中 {Jump}",
            "空中で [{Jump}] 再入力（再入力で解除）",
            "一定時間8方向へ無重力滑空します。ホバー中は敵との接触ダメージを無効化し、体当たりオーラで敵を削ります。"));

        list.Add(Make("Mobility", GuideFilterMode.MatchBoth, GearType.Fighter, GearType.Balance,
            "2段ジャンプ・空中ダッシュ", "空中 {Jump}/{Dash}",
            "空中で [{Jump}]（2段ジャンプ）または [{Dash}]（空中ダッシュ）",
            "空中で1回だけ2段ジャンプか空中真横ダッシュを行えます。壁蹴りや着地で回数が回復します。"));

        list.Add(Make("Mobility", GuideFilterMode.MatchBoth, GearType.Armor, GearType.Balance,
            "8方向ブースト・超加速突進", "{Jump} / {Dash}",
            "空中: [{Jump}] or [{Dash}] で8方向ブースト ／ 地上 [{Dash}] 維持で加速",
            "地上ダッシュを続けると最高速まで加速し、接触無敵の体当たり状態になります。空中では8方向への急加速ブーストが可能です。"));

        list.Add(Make("Mobility", GuideFilterMode.MatchBoth, GearType.Fighter, GearType.Fighter,
            "ジャスト見切り・瞬動カウンター", "{Dash} → {Attack}",
            "攻撃が当たる直前に [{Dash}] → スロー中に [{Attack}]",
            "ステップの出始めで敵弾や攻撃を回避するとスロー演出が発生し、攻撃入力で敵の懐へ瞬時に踏み込んで大爆発アッパーを放ちます。"));

        list.Add(Make("Mobility", GuideFilterMode.MatchBoth, GearType.Balance, GearType.Armor,
            "移動時スーパーアーマー", "移動中 SA",
            "歩行・ダッシュ・空中左右移動中に常時発動",
            "移動入力中やダッシュ中は敵の攻撃を受けてものけぞり（ノックバック）を無効化します。"));

        list.Add(Make("Mobility", GuideFilterMode.MatchBoth, GearType.Fighter, GearType.Armor,
            "攻撃中スーパーアーマー", "攻撃中 SA",
            "メイン・サブの攻撃モーション中に発動",
            "拳や気功弾の攻撃アクション中は敵の攻撃でのけぞらず、強引に技を叩き込めます。"));

        list.Add(Make("Mobility", GuideFilterMode.MatchBoth, GearType.Armor, GearType.Armor,
            "常時スーパーアーマー＆軽減", "常時 SA",
            "常時発動（のけぞり無効＋被ダメージ軽減）",
            "常にノックバックせず、さらに受けるダメージを軽減する重装甲状態になります。"));

        // 3. 攻撃系
        list.Add(Make("Offense", GuideFilterMode.MatchMainSubNot, GearType.Balance, GearType.Fighter,
            "メイン：セイバー3段斬り", "{Attack} ×3",
            "[{Attack}] 連続入力で3段コンボ",
            "素直な振りの3段斬りです。3段目の大振りは敵の正面の盾を破壊する性能を持ちます。"));

        list.Add(Make("Offense", GuideFilterMode.MatchBoth, GearType.Balance, GearType.Fighter,
            "メイン：高速3段剣術・一閃", "{Attack} ×3",
            "[{Attack}] 連続入力（3段目は前方をすり抜ける一閃斬り）",
            "突き引き・V字斬りから、前方の敵と敵弾を一瞬ですり抜けながら斬り伏せる一閃へ繋ぐ専用コンボです。"));

        list.Add(Make("Offense", GuideFilterMode.MatchMain, GearType.Balance, GearType.Balance,
            "メイン：チャージ斬り", "{Attack} 長押し",
            "[{Attack}] 長押し（Lv1〜Lv2 ／ サブARMOR時はLv3衝撃波）",
            "Lv1で広範囲斬り、Lv2で盾破壊の大斬りを放ちます。Lv3解放時は地面を走る衝撃波を追加発射します。"));

        list.Add(Make("Offense", GuideFilterMode.MatchBoth, GearType.Balance, GearType.Balance,
            "空中技：回転斬り", "空中 {Attack}",
            "空中で [{Attack}]",
            "空中専用の360°回転斬りを放ち、敵の弾を斬り消しながら攻撃できます。"));

        list.Add(Make("Offense", GuideFilterMode.MatchBoth, GearType.Balance, GearType.Fighter,
            "ダッシュ攻撃：ミラージュ", "{Dash}中 {Attack}",
            "ダッシュ中に [{Attack}]",
            "ダッシュの勢いのまま敵弾を斬り消しつつ、接触ダメージ無効状態で高速斬りを繰り出します。"));

        list.Add(Make("Offense", GuideFilterMode.MatchMainSubNot, GearType.Fighter, GearType.Fighter,
            "メイン：5連パンチラッシュ", "{Attack} ×5",
            "[{Attack}] 連続入力で5連撃",
            "高速の4連パンチから盾破壊属性のフィニッシュアッパーへ繋ぐ連続格闘です。"));

        list.Add(Make("Offense", GuideFilterMode.MatchBoth, GearType.Fighter, GearType.Fighter,
            "メイン：昇竜落下3段コンボ", "{Attack} ×3",
            "[{Attack}] 連続入力（3段目で打ち上げ → 落下叩きつけ）",
            "ワンツー・ラッシュから敵をミニ昇竜で打ち上げ、そのまま真下へ叩きつけてバックホップで離脱します。"));

        list.Add(Make("Offense", GuideFilterMode.MatchMain, GearType.Fighter, GearType.Balance,
            "メイン：チャージ格闘", "{Attack} 長押し",
            "[{Attack}] 長押し（Lv1: 急降下 ／ Lv2: 昇竜拳 ／ Lv3: 魔神拳）",
            "Lv1は衝撃波付き急降下スマッシュ、Lv2は無敵付き昇竜拳を放ちます。Lv3解放時は拳先に大爆発を起こす魔神拳になります。"));

        list.Add(Make("Offense", GuideFilterMode.MatchBoth, GearType.Fighter, GearType.Balance,
            "空中技：ボディブロー", "空中 {Attack}",
            "空中で [{Attack}]",
            "空中で素早く前方を殴り抜ける空中専用の一撃です。"));

        list.Add(Make("Offense", GuideFilterMode.MatchBoth, GearType.Fighter, GearType.Fighter,
            "ダッシュ攻撃：飛び蹴り", "{Dash}中 {Attack}",
            "ダッシュ中に [{Attack}]",
            "軽くホップしてから斜め下へ高速の飛び蹴りを叩き込む突進技です。"));

        list.Add(Make("Offense", GuideFilterMode.MatchMainSubNot, GearType.Armor, GearType.Armor,
            "メイン：ガトリング", "{Attack} 連射",
            "[{Attack}] 長押しで連続射撃 ＋ [{Aim}] で上下エイム",
            "足を止めて上下に銃口を向けながら実体弾を連射します。サブBALANCE時は空中で一時ホバーしながら撃ち下ろせます。"));

        list.Add(Make("Offense", GuideFilterMode.MatchBoth, GearType.Armor, GearType.Fighter,
            "メイン：ショットガン＆剣", "{Attack} 連打/長押し",
            "単押し・連打: エネルギーショットガン ／ 長押し: ビームソード",
            "走りながら撃てる銃口エネルギー爆発と、長押しで展開し続ける高威力の光刃ビームソードを使い分けられます。"));

        list.Add(Make("Offense", GuideFilterMode.MatchBoth, GearType.Armor, GearType.Fighter,
            "ダッシュ攻撃：タックル", "{Dash}中 {Attack}",
            "ダッシュ中に [{Attack}]",
            "スーパーアーマー＆無敵付きで突進し、敵の弾を消しながら正面の盾を砕いて吹き飛ばします。"));

        list.Add(Make("Offense", GuideFilterMode.MatchBoth, GearType.Armor, GearType.Armor,
            "追尾マイクロミサイル", "ガトリング継続",
            "[{Attack}] でガトリングを撃ち続けると背中から自動射出",
            "連続射撃を少し維持すると、前方の敵を自動追尾して爆発するマイクロミサイルを放ちます。"));

        list.Add(Make("Offense", GuideFilterMode.MatchSub, GearType.Balance, GearType.Balance,
            "サブ：チャージバスター", "{SubAttack}",
            "[{SubAttack}] 短押し〜長押し（画面内最大3発）",
            "通常豆弾、Lv1敵貫通弾、Lv2壁貫通・盾破壊の大型青バスターを撃ち分けます。"));

        list.Add(Make("Offense", GuideFilterMode.MatchSub, GearType.Balance, GearType.Fighter,
            "サブ：掌打・気功弾", "{SubAttack}",
            "[{SubAttack}] 短押し: 掌打 ／ Lv1: 高速気功弾 ／ Lv2: 大気功弾",
            "近距離の掌打と、遠距離の波動気功弾（Lv2は盾破壊）を使い分けます。"));

        list.Add(Make("Offense", GuideFilterMode.MatchSub, GearType.Balance, GearType.Armor,
            "サブ：換装重火器＆極太砲", "{SubAttack}",
            "[{SubAttack}] Lv0: ロケット / Lv1: 火柱 / Lv2: 対空散弾 / Lv3: メガ砲",
            "着弾爆発ロケット、敵弾を消すナパーム火柱、対空爆撃弾に加え、赤チャージで壁貫通の極太ハイパー・メガ・キャノンを照射します。"));

        // 4. 全シナジー一覧
        list.Add(Make("Synergy", GuideFilterMode.Always, GearType.Balance, GearType.Balance,
            "BAL × BAL：エアリアルマスター", "空中制圧",
            "BALANCE × BALANCE",
            "空中ホバー＋敵弾を斬り消す360°回転斬りで空中戦を制します。チャージ速度も上昇します。"));

        list.Add(Make("Synergy", GuideFilterMode.Always, GearType.Fighter, GearType.Balance,
            "FIG × BAL：スカイストライカー", "高機動空中戦",
            "FIGHTER × BALANCE",
            "空中2段ジャンプ・空中ダッシュと空中ボディブローで縦横無尽に飛び回る組み合わせです。"));

        list.Add(Make("Synergy", GuideFilterMode.Always, GearType.Armor, GearType.Balance,
            "ARM × BAL：ヘヴィブースター", "超加速＆滞空",
            "ARMOR × BALANCE",
            "8方向空中ブーストと超加速ダッシュ体当たり、さらに空中ホバーガトリングで重装甲の弱点を補います。"));

        list.Add(Make("Synergy", GuideFilterMode.Always, GearType.Balance, GearType.Fighter,
            "BAL × FIG：ミラージュフェンサー", "高速剣術",
            "BALANCE × FIGHTER",
            "ダッシュキャンセルと高速3段・一閃斬り、無敵付きミラージュスラッシュで斬り抜ける剣士構成です。"));

        list.Add(Make("Synergy", GuideFilterMode.Always, GearType.Fighter, GearType.Fighter,
            "FIG × FIG：カウンターグラップラー", "見切り＆連撃",
            "FIGHTER × FIGHTER",
            "ジャスト見切りからの瞬動カウンター、飛び蹴り、昇竜落下コンボが揃った純格闘構成です。"));

        list.Add(Make("Synergy", GuideFilterMode.Always, GearType.Armor, GearType.Fighter,
            "ARM × FIG：アサルトブレイカー", "近接重装甲",
            "ARMOR × FIGHTER",
            "移動撃ちエネルギーショットガン、ビームソード、シールドタックルへ武装が変化する突撃構成です。"));

        list.Add(Make("Synergy", GuideFilterMode.Always, GearType.Balance, GearType.Armor,
            "BAL × ARM：ランナーガード", "移動SA＆衝撃波",
            "BALANCE × ARMOR",
            "移動中のスーパーアーマーで止まらず進み、剣・バスター両方のLv3つよチャージで制圧します。"));

        list.Add(Make("Synergy", GuideFilterMode.Always, GearType.Fighter, GearType.Armor,
            "FIG × ARM：バーストインファイター", "闘気覚醒",
            "FIGHTER × ARMOR",
            "攻撃中のスーパーアーマーに加え、サブLv3「闘気覚醒」による広範囲蒼爆風バフで暴れ回ります。"));

        list.Add(Make("Synergy", GuideFilterMode.Always, GearType.Armor, GearType.Armor,
            "ARM × ARM：フォートレスフルバースト", "要塞火力",
            "ARMOR × ARMOR",
            "常時スーパーアーマー＆被ダメ軽減に加え、追尾ミサイルとハイパー・メガ・キャノンで全てを焼き払います。"));

        return list;
    }

    // ガイド項目生成用ヘルパー
    private static GuideEntryData Make(
        string categoryId,
        GuideFilterMode filterMode,
        GearType mainGear,
        GearType subGear,
        string title,
        string badge,
        string command,
        string description)
    {
        return new GuideEntryData
        {
            categoryId = categoryId,
            filterMode = filterMode,
            targetMainGear = mainGear,
            targetSubGear = subGear,
            title = title,
            badgeTemplate = badge,
            commandTemplate = command,
            descriptionTemplate = description
        };
    }
}