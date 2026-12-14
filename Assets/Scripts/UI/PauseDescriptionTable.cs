using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class PauseDescriptionEntry
{
    public string id;
    [TextArea(2, 4)] public string description;
}

[Serializable]
public class SynergyDescriptionEntry
{
    public GearType mainGear;
    public GearType subGear;
    public string synergyTitle;
    [TextArea(2, 4)] public string synergyDetail;
}

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ポーズメニューの下部説明帯やギア組み合わせシナジーの解説文を一元管理するデータテーブル。
/// 
/// 主な担当機能：
/// 1. 各UI項目・操作説明用のIDに紐づく説明文の提供（未登録時の既定文フォールバック付き）
/// 2. メインギア×サブギア全9パターンのシナジー名と解説文の提供
/// =========================================================================================
/// </summary>
[CreateAssetMenu(fileName = "PauseDescriptionTable", menuName = "ActGear/PauseDescriptionTable")]
public class PauseDescriptionTable : ScriptableObject
{
    [Header("項目別 説明データ一覧")]
    [SerializeField] private List<PauseDescriptionEntry> descriptions = new List<PauseDescriptionEntry>();

    [Header("ギアシナジー 解説データ一覧（9パターン）")]
    [SerializeField] private List<SynergyDescriptionEntry> synergies = new List<SynergyDescriptionEntry>();

    // IDに応じた説明文を返す（未設定時は標準テキストにフォールバック）
    public string GetDescription(string id)
    {
        if (!string.IsNullOrEmpty(id))
        {
            foreach (var entry in descriptions)
            {
                if (entry.id == id && !string.IsNullOrEmpty(entry.description))
                {
                    return entry.description;
                }
            }
        }
        return GetDefaultDescription(id);
    }

    // メイン×サブギアに応じたシナジー名と効果説明を返す
    public void GetSynergyInfo(GearType main, GearType sub, out string title, out string detail)
    {
        foreach (var entry in synergies)
        {
            if (entry.mainGear == main && entry.subGear == sub)
            {
                title = entry.synergyTitle;
                detail = entry.synergyDetail;
                return;
            }
        }
        GetDefaultSynergy(main, sub, out title, out detail);
    }

    // ギア展開中にカーソルが合っているギア単体のコンセプト説明をメイン・サブ別に返す
    public string GetGearConceptDescription(GearType gear, bool isMainGear = true)
    {
        string prefix = isMainGear ? "MainGearConcept" : "SubGearConcept";
        string id = $"{prefix}_{gear}";

        foreach (var entry in descriptions)
        {
            if (entry.id == id && !string.IsNullOrEmpty(entry.description))
            {
                return entry.description;
            }
        }

        if (isMainGear)
        {
            return gear switch
            {
                GearType.Balance => "MAIN [BALANCE]：標準的な機動力と、3段斬り・チャージ斬りを扱う万能セイバーを装備します。",
                GearType.Fighter => "MAIN [FIGHTER]：高い機動力と、連続拳・昇竜・急降下を繰り出す高速格闘を装備します。",
                GearType.Armor => "MAIN [ARMOR]：重厚な動作と、上下エイム可能な連射ガトリングを装備します。",
                _ => "メインギアを選択して決定します。"
            };
        }

        return gear switch
        {
            GearType.Balance => "SUB [BALANCE]：チャージ短縮＋水鉄砲バスターと空中機動（ホバー／2段／ブースト）を付与します。",
            GearType.Fighter => "SUB [FIGHTER]：ダッシュ硬直キャンセル＋気功弾やダッシュ攻撃・コンボ変化を解放します。",
            GearType.Armor => "SUB [ARMOR]：スーパーアーマー系能力＋赤チャージ（Lv3）と重火器サブ兵装を解放します。",
            _ => "サブギアを選択して決定します。"
        };
    }

    // テーブル未登録時の既定説明文
    private string GetDefaultDescription(string id)
    {
        return id switch
        {
            "Resume" => "ポーズを閉じてゲームを再開します。",
            "ETank" => "E缶を1個消費して、HPを全回復します。",
            "MainGear" => "左右入力でメインギア（武器・基本性能）を切り替えます。",
            "SubGear" => "左右入力でサブギア（特殊能力・サブ武器）を切り替えます。",
            "Escape" => "リトライ・リスタート・タイトルへ戻る操作を選択します。",
            "EscapeRetry" => "直前の中間ポイント（未通過時は開始地点）からやり直します。",
            "EscapeRestart" => "ステージの最初から完全にやり直します。",
            "EscapeTitle" => "ステージを中断してタイトル画面へ戻ります。",
            "OptionMaster" => "ゲーム全体のマスター音量を調整します。",
            "OptionBgm" => "BGMの再生音量を調整します。",
            "OptionSe" => "効果音（SE）の再生音量を調整します。",
            _ => "項目を選択して詳細を確認・変更できます。"
        };
    }

    // シナジー未登録時の既定テキスト
    private void GetDefaultSynergy(GearType main, GearType sub, out string title, out string detail)
    {
        if (main == GearType.Balance && sub == GearType.Balance)
        {
            title = "エアリアル・マスター";
            detail = "空中ホバー ＋ 弾消し360°回転斬り。チャージ速度も上昇。";
        }
        else if (main == GearType.Fighter && sub == GearType.Balance)
        {
            title = "スカイ・ストライカー";
            detail = "空中2段ジャンプ＆空中ダッシュ ＋ 空中ボディブロー。";
        }
        else if (main == GearType.Armor && sub == GearType.Balance)
        {
            title = "ヘヴィ・ブースター";
            detail = "8方向空中ブースト＆超加速突進 ＋ 空中ホバーガトリング。";
        }
        else if (main == GearType.Balance && sub == GearType.Fighter)
        {
            title = "ミラージュ・フェンサー";
            detail = "無敵すり抜け一閃のミラージュスラッシュ ＋ 高速3段剣術。";
        }
        else if (main == GearType.Fighter && sub == GearType.Fighter)
        {
            title = "カウンター・グラップラー";
            detail = "ジャスト見切り瞬動カウンター ＋ 空中トス叩きつけ＆飛び蹴り。";
        }
        else if (main == GearType.Armor && sub == GearType.Fighter)
        {
            title = "アサルト・ブレイカー";
            detail = "タメなしシールドタックル ＋ 移動撃ちショットガン＆ビームソード。";
        }
        else if (main == GearType.Balance && sub == GearType.Armor)
        {
            title = "ランナー・ガード";
            detail = "移動中スーパーアーマー ＋ 全武器Lv3つよチャージ解放。";
        }
        else if (main == GearType.Fighter && sub == GearType.Armor)
        {
            title = "バースト・インファイター";
            detail = "攻撃中スーパーアーマー ＋ 闘気覚醒（広範囲爆発）解放。";
        }
        else
        {
            title = "フォートレス・フルバースト";
            detail = "常時スーパーアーマー＆被ダメ軽減 ＋ 追尾マイクロミサイル＆メガ粒子砲。";
        }
    }
}