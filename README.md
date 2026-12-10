# 2Dハイスピードアクション『ActGear2D』最新開発引き継ぎ資料

## 1. ゲームの概要と開発環境
- **コンセプト**：『ロックマンX』『ロックマンゼロ』『蒼き雷霆 ガンヴォルト』風の2Dハイスピードアクション。「メインギア」と「サブギア」（各3種・全9パターン）をリアルタイムに切り替えながら戦う。
- **開発環境**：Unity 6 (6000.6.3f1 / URP 2D) / Visual Studio 2026 / Input System / DOTween / Cinemachine 3.x / TextMeshPro
- **操作仕様**：
  - 移動・上下エイム（固定）：`WASD` / 矢印キー / 左スティック / 十字キー
  - ポーズ開閉（固定）：`Esc` / ゲームパッド `Start`
  - ポーズ内タブ切替（固定）：`Q` / `E` / ゲームパッド `LB` / `RB`
  - リバインド対象8アクション：`Jump`, `Dash`, `Attack`, `SubAttack`, `SwapMainNext`, `SwapMainPrev`, `SwapSubNext`, `SwapSubPrev`
  - **【次チャット最優先の改修方針（確定）】**：現在3プロファイル式（`KeyboardMouse` / `KeyboardOnly` / `Gamepad`）になっている `KeyConfigManager` を、**「`キーボード＆マウス`（各アクションにメイン枠・サブ枠の2枠制で両方同時有効、例：Attack=`J` / `Left Click`）」「`コントローラー`（`Gamepad` 1枠制）」の2タブ構成**へ統合・整理する（重複時スワップ・`PlayerPrefs` 保存・リセット可）。

---

## 2. 現在のプロジェクト・スクリプト構成（実装済み）

- **`Scripts/Player/Core`**：
  - `PlayerController`（メイン/サブ全武器参照・`IsMainAttacking` / `IsSubAttacking` 集約）
  - `PlayerMover`（汎用カスタム物理 `BeginCustomPhysics` / `SetCustomVelocity` / `EndCustomPhysics`、`wallKickUpMultiplier` 対応）
  - `PlayerHealth`（`HealFull`、ノックバック中やられ顔 `damagedSprite`、点滅なし技無敵 `TriggerActionInvincible` / `SetContinuousActionInvincible`、接触ジャスト回避制御）
  - `PlayerVisualController`
- **`Scripts/Player/Weapons`**：
  - 基底：`MeleeCombatBase`（`SwordCombat` / `FighterCombat` のチャージ・`0.2s` 期限付き先行入力・コンボ共通基盤）、`SubWeaponBase`（`0.2s` 期限付き先行入力・`ChargeFeedbackTarget`）
  - メイン：`SwordCombat`、`FighterCombat`、`FighterCounter`（分離済みジャスト見切り・スロー・瞬動カウンター）、`ArmorCombat`（ガトリング＋サブファイター時ショットガン＆ビームソード）、`AttackHitbox`（ヒット時打ち上げ・武器別エフェクト角度指定）
  - サブ：`BalanceSubWeapon`、`FighterSubWeapon`、`ArmorSubWeapon`
- **`Scripts/Player/Projectiles`**：
  - 基底：`ProjectileBase`（黒枠なしグローテクスチャ自動生成・コライダーサイズ正規化・`BulletGhost` 距離補間残像連携）
  - 弾・攻撃：`ChargeBullet`（加算半透明ベール残像・Lv3加速渦巻き敵/壁貫通）、`KiBullet`（波動拳風＋四角パーティクル）、`ArmorBullet`（細長曳光弾）、`ArmorShotgunBlast`（銃口白×黄緑エネルギー噴射＋トゲスパーク）、`ArmorBeamSword`（白×緑ビームソード・伸縮収納・扇状軌跡・敵ごと連続斬り・敵弾消し）、`HyperMegaCannon`（予兆十字回転・壁貫通白×シアン5ヒット極太ビーム＋画面揺れ）、`RocketBullet`、`NapalmBullet`（連続衝突CircleCast）、`FlakBullet`（重力放物線対空落下爆撃）、`HomingMissile`、`GroundWave`
- **`Scripts/Player/Gears` / `Input` / `States`**：
  - `GearData`（`wallKickUpMultiplier` 追加）、`GearManager`（`SetMainGear` / `SetSubGear` / SE連動）、`UnityPlayerInput`（`KeyConfigManager` 参照）
  - `PlayerState`、`PlayerStateMachine`、`PlayerGroundedState`（サブ武器ダッシュキャンセル含む）、`PlayerAirborneState`、`PlayerDashState`、`PlayerWallSlideState`、`PlayerHoverState`、`PlayerAirDashState`、`PlayerAirBoostState`
- **`Scripts/Enemy`**：
  - 基底：`EnemyBase`（`canBeLaunched` Inspector設定・`ApplyLaunch`・`AllowJustEvadeOnContact`・`EffectManager` & `SoundManager` 連動）、`EnemyGunController`（銃照準追従・突き出し・反動・収納）
  - 敵：`DummyEnemy`（接触ジャスト回避許可）、`SimpleBoss`、`PatrolEnemy`、`TurretEnemy`、`FlyingEnemy`（打ち上げ落下対応）、`ShieldEnemy`、`EnemyBullet`（マゼンタ丸光弾・残像なし）
- **`Scripts/Effects`**：
  - `EffectManager` & `PooledEffect`（8種 `UnscaledTime` プール）、`BulletGhost`（距離補間＋`SpawnSingle` 単発残像プール）、`CameraShakeExtension`（Cinemachine 3.x `Finalize` ステージ揺れ）、`FighterExplosion`（カスタム範囲/色/無敵対応）、`FirePillar`、`HoverAura`、`HitStopManager`（ポーズ干渉防止付き）、`GhostTrail`、`GhostInstance`
- **`Scripts/Stage` / `System` / `UI`**：
  - `BossRoomTrigger`、`EnemySpawner`（ロックマン式画面外リスポーン・ヒステリシス制御）
  - `GameSessionData`（`ETankCount`, `HasCheckpoint`, `CheckpointPosition`）、`KeyConfigManager`、`PauseManager`、`SoundManager`（16ch SEプール・`MASTER/BGM/SE` `PlayerPrefs` 保存・クリアジングル・スロー時BGMピッチ/音量低下、全アクションへ `PlaySE`/`PlayBGM` 組み込み済み）
  - `TitleUI`、`PlayerHUD`、`StageClearUI`、`ResultUI`、`GameOverUI`、`JustEvadeOverlayUI`
  - `PauseMenuUI`、`PauseDescriptionTable`、`DiagonalGradientBackground`、`PauseMenuSelectableItem`
- **`Assets/Materials`**：`SpriteAdditive.shader`（URP 2D `unity_SpriteColor` 対応加算シェーダー）、`Mat_AdditiveGlow`

---

## 3. 確定・実装済みの重要仕様

### 戦闘・アクション・演出
- **先行入力＆キャンセル**：メイン⇔サブおよび大技硬直は `0.2s` 期限付き先行入力で制御。コンボ途中段（剣1〜2・拳1〜4）のみ即時繋がり、サブファイター時はメイン・サブ問わずダッシュキャンセル可（ダッシュ攻撃中は時間切れ・ボタン離し・ジャンプで中断されず出し切り、全3形態で接触ダメージ無効・敵弾は被弾）。
- **バランス（剣・バスター）**：
  - サブファイター時コンボ：突き刺し引き抜き(2hit) ➔ V字斬り(2hit) ➔ すり抜け一閃斬り(1hit・`GuardBreak`・接触無敵・残像)。
  - バスター：加算合成＋半透明ベール残像。Lv3（つよチャ）は着弾後（敵撃破時も確実）4発の加速渦巻き拡散弾（敵・壁貫通）を放つ。
- **ファイター（拳・気功）**：
  - セミチャ：ホップ ➔ 真下急降下 ➔ 着地叩きつけ＆超短射程衝撃波（闘気時は前後2発・延長）。
  - フルチャ（昇竜拳 `Fighter_FullCharge`）：発生中点滅なし無敵、地上前入力で低高度前寄り軌道、空中発動時は横移動自由。闘気時は上昇頂点で蒼範囲爆発。
  - つよチャ（魔神拳）：`majinkenExplosionDelay` 遅延爆発対応。
  - ダッシュ攻撃（飛び蹴り `Fighter_DashAttack`）：ホップ ➔ 斜め下超スピード飛び蹴り。
  - サブファイター高速3段コンボ：ワンツー(2hit) ➔ ラッシュ(3hit) ➔ ミニ昇竜(トス・完全無敵) ➔ 落下パンチ(叩きつけ・完全無敵・`GuardBreak`) ➔ 着地バックホップ（足場なし時は一定時間で空中復帰）。`FlyingEnemy` も一時重力化してトス・叩きつけ対応。
  - 闘気纏い：ダメージ加算なし・蒼色広範囲低ダメ爆風でリーチ補強、5段目は終わり際爆発、サブギアをアーマー以外に切替で即強制終了、残り2秒で両拳高速点滅。
  - ジャスト回避スロー：スロー中もジャンプ・サブ攻撃可（禁止はダッシュ攻撃のみ）。接触ジャスト回避は `DummyEnemy` のみ許可。
  - サブ拳：掌打での本体前進を削除し、気功弾（波動拳風＋四角パーティクル）にもノンチャと同じ硬直を適用。
- **アーマー（銃・重火器）**：
  - ロケット前隙/後隙追加、ナパーム連続衝突検知、フラック重力放物線対空落下爆撃、メガキャノン（予兆十字回転 ➔ 壁貫通白×シアン5ヒット極太ビーム＋画面揺れ）。
  - サブファイター時：移動撃ち可能な上下エイム対応銃口ブラスト（連打検知バッファで等間隔連射・1発目のみ前隙・連打終了時のみ後隙）＋ 長押しで白×緑エネルギービームソード（徐々に伸縮・敵ごと一定間隔連続ヒット・弾消し・扇状軌跡・高速エイム）。
  - `GearData.wallKickUpMultiplier` で壁蹴りジャンプ力をギア別調整可。

---

## 4. ポーズメニューの現在の進捗と確定仕様

### ステップ1〜3の実装状況（`SampleScene` にて動作確認済み）
- **レイアウト構成**：
  - 左上にゲーム本編の `PlayerHUD`（HPバー・MAIN/SUB表示）をそのまま生かし、`HeaderTabs`（`STATUS | GUIDE | KEY CONFIG | OPTION`）は右上に配置。
  - `Background` は `DiagonalGradientBackground`（大部分がメインギアカラー、右下がサブギアカラー）。
  - 下部に `FooterDescriptionBar`（`PauseDescriptionTable` 連動の説明帯）。
- **① `Panel_Status`（実装・動作確認済み）**：
  - 左側：`MAIN GEAR`（押下で3枠スロット展開・左右キー/クリック回転・決定閉じ）、`SUB GEAR`（同3枠スロット）、`LIFE TANK`（下に所持アイコン表示・0個時EMPTY、使用でHP全回復）、下に小さめアイコンで `ESCAPE`（家アイコン）＆ `RESUME`（再生アイコン）。
  - 右側：`RightCard`（シナジー名・解説のみ表示）。
  - `EscapeSubPanel`（`RETRY` 中間ポイント / `RESTART` 最初から / `TITLE` / `BACK`）＋ `ConfirmDialogPanel`（`YES / NO`、初期 `NO`）。
- **④ `Panel_Option`（実装・動作確認済み）**：
  - `MASTER` / `BGM` / `SE` スライダー（0〜1、`SoundManager` 連動・`PlayerPrefs` 保存）。

### 確定しているステップ4のUI設計（次チャットで実装する内容）
- **② 操作説明画面（`Panel_Guide`）**：
  - **左側（約35%）**：技・操作一覧（`ScrollRect` で**マウスホイール高速スクロール対応**、**カテゴリ見出し**を挿入でき、**Inspector の `List` で順番並べ替え可能**）。カーソル選択／ホバーで右と下が即時切り替わる。
  - **右側（約65%）**：大きめの **`VideoPlayer` 動画プレビュー枠** ＋ コマンド入力タイミング表示。
  - **下側**：`FooterDescriptionBar`（または詳細欄）に技の特徴・発動条件・使い方を表示（データテーブル連動）。
- **③ キーコンフィグ画面（`Panel_KeyConfig`）**：
  - 上部に `[ KEYBOARD & MOUSE ]` と `[ GAMEPAD ]` の**2タブ切替** ＋ `[ 初期設定に戻す ]` ボタン。
  - リスト：8アクションを表示。`KEYBOARD & MOUSE` 時は各アクションに**メイン枠・サブ枠の2枠**、選択して決定で入力待ちポップアップ（重複時スワップ、`Esc`/`Start` でキャンセル、移動・ポーズ操作は固定）。

---

## 5. 次のチャットでやること（優先順）

1. **ステップ3の小調整確認（エディタ作業）**：
   - `SynergyTitle` と `ConfirmMessage` の TextMeshPro `Font Asset` を日本語フォントに変更（文字化け解消）。
   - `Panel_Option` のラベル（`MASTER`/`BGM`/`SE`）と `%` 表示テキストの分離、`SampleScene` への `SoundManager` プレハブ配置。
2. **案A：`KeyConfigManager` の2タブ（2枠制）統合整理**（`UnityPlayerInput` 連携含む）。
3. **ステップ4（`Panel_Guide` ＆ `Panel_KeyConfig`）のコード作成と UI構築ガイド**。
4. **未着手タスク**：
   - 敵第2弾その2：突進エネミー（`ChargerEnemy`）
   - 中間チェックポイント旗（`GameSessionData.SetCheckpoint` 連携）＆ ステージ内E缶配置（2個、`GameSessionData.ETankCount` 連携）＆ 残機システム
   - ステージトラップ（奈落の穴・ダメージ／即死トゲ）
   - ギア切替コンボ要素の考案、仮スプライト・アニメーションのブラッシュアップ

---

## 6. AIアシスタントへの開発ルール（引き継ぎ規約）
- **事前すり合わせの鉄則**：実装前に必ず話し合って仕様を決める。不明点は推測せず質問する。
- **簡潔・明瞭な出力**：聞かれたことと必要な情報だけに絞る。
- **コード提示形式**：変更・作成ファイル名を必ず明記。新規作成・全体書き換え時は「完全版コード」、部分修正時は**「関数丸ごと差し替え（変更のある関数のみ）」**で提示。コード内に目印記号（「★」「修正」「追加」など）は一切書かない。
- クラス冒頭 `<summary>`、各関数・ブロックに `//` 1行コメント。Inspector・エディタ作業手順は分かりやすく明記する。

## 補足：Animator・シェーダー・プロジェクト設定メモ

- **専用シェーダー＆アセット**：
  - `Assets/Materials/SpriteAdditive.shader`（URP 2D `unity_SpriteColor` 対応加算シェーダー）
  - `Mat_AdditiveGlow`（弾・ショットガン・ビームソード共用マテリアル）
  - `PauseDescriptionTable`（ポーズ画面下部説明＆シナジー解説データ）
- **Animator 運用ルール ＆ モーション進捗**：
  - 全攻撃ステートは遷移矢印を繋がず（独立ステート）、`Loop Time: OFF`、スクリプトからの `anim.Play` で再生。
  - 多段ヒットの当たり判定はアニメーションクリップ内で `Collider2D.enabled` のキーフレームを直接 ON/OFF して制御。
  - 作成済み：`Sword_FighterSlash1〜3`、`Fighter_FullCharge`、[他に作成済みのものがあれば追記]
  - 未作成（仮モーション再生中）：`Armor_Shotgun`、[未作成のものがあれば追記]
- **レイヤー・フォント設定**：
  - 地形・壁レイヤー：`Ground`
  - TMP日本語フォント：`[使用している日本語Font Asset名を記入]`
- **シーン内マネージャー＆UI階層（`SampleScene`）**：
  - マネージャー：`EffectManager`、`PauseManager`、`SoundManager`（`TitleScene` 等と `DontDestroyOnLoad` 共用）
  - `Canvas` 内並び順（奥 ➔ 手前）：`JustEvadeOverlay` ➔ `PauseMenuPanel` ➔ `PlayerHUD` ➔ `GameOverPanel` ➔ `ClearText`
  - `PauseMenuPanel` 配下：`Background` / `HeaderTabs`（右上寄せ4タブ）/ `BodyContainer`（`Panel_Status` / `Panel_Guide` / `Panel_KeyConfig` / `Panel_Option`）/ `FooterDescriptionBar` / `EscapeSubPanel` / `ConfirmDialogPanel`
- **主な `GearData` 調整メモ（任意）**：
  - Balance / Fighter / Armor の移動速度・重力・`wallKickUpMultiplier` は各 `.asset` の Inspector 値を正とする。