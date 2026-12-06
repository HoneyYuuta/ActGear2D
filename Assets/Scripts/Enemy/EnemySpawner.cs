using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ロックマン式の「画面外敵リスポーン」を管理するスポナーコンポーネント。
/// 
/// 主な担当機能：
/// 1. 敵プレハブ指定、または子オブジェクトの既存敵をテンプレート化した自動複製スポーン
/// 2. 画面内への再接近で復活、一度完全に画面外へ出るまで再湧きしないヒステリシス制御
/// 3. 倒されず画面外へ離れた敵の自動リセット（初期位置からの再出現）
/// 4. Sceneビュー上へのスポーン地点および判定範囲のギズモ可視化
/// =========================================================================================
/// </summary>
public class EnemySpawner : MonoBehaviour
{
    [Header("スポーン対象（空なら子オブジェクトの敵を自動テンプレート化）")]
    [SerializeField] private GameObject enemyPrefab;

    [Header("画面外判定マージン（メートル）")]
    [Tooltip("カメラ端からこの距離以内に入ったらスポーンする（Spawn < Despawn にすること）")]
    [SerializeField] private float spawnMargin = 1.5f;
    [Tooltip("カメラ端からこの距離より外に出たらリセット／再スポーン許可する")]
    [SerializeField] private float despawnMargin = 3.5f;

    private GameObject spawnSource;
    private GameObject activeEnemy;
    private EnemyBase activeEnemyBase;
    private bool canSpawn = true;

    private Vector3 spawnPosition;
    private Quaternion spawnRotation;

    // テンプレート（プレハブまたは子オブジェクトの敵）を確定して初期待機状態へ
    void Awake()
    {
        if (enemyPrefab != null)
        {
            spawnSource = enemyPrefab;
            spawnPosition = transform.position;
            spawnRotation = transform.rotation;
        }
        else
        {
            // プレハブ未指定時は子に置かれた既存の敵を非アクティブ化して複製元にする
            EnemyBase childEnemy = GetComponentInChildren<EnemyBase>(true);
            if (childEnemy != null)
            {
                spawnSource = childEnemy.gameObject;
                spawnPosition = spawnSource.transform.position;
                spawnRotation = spawnSource.transform.rotation;
                spawnSource.SetActive(false);
            }
            else
            {
                spawnPosition = transform.position;
                spawnRotation = transform.rotation;
            }
        }
    }

    // 毎フレームのカメラ距離判定によるスポーン・画面外リセット制御
    void Update()
    {
        if (spawnSource == null) return;

        Camera cam = Camera.main;
        if (cam == null) return;

        // 1. 現在このスポナーから出した敵が存在している場合
        if (activeEnemy != null)
        {
            // 死亡縮小演出中（HP0以下）でない生きた敵が、初期位置と本体ともにリセット範囲外へ出たらリセット
            bool isAlive = (activeEnemyBase == null || activeEnemyBase.CurrentHp > 0);
            if (isAlive && IsOutsideDespawnZone(cam, activeEnemy.transform.position) && IsOutsideDespawnZone(cam, spawnPosition))
            {
                Destroy(activeEnemy);
                activeEnemy = null;
                activeEnemyBase = null;
                canSpawn = true;
            }
            return;
        }

        // 2. 敵が存在しない（倒された・未生成）場合
        if (!canSpawn)
        {
            // スポーン地点が一度完全に画面外（リセット範囲外）へ出たら再スポーンを許可
            if (IsOutsideDespawnZone(cam, spawnPosition))
            {
                canSpawn = true;
            }
        }
        else
        {
            // 再スポーン許可状態で、カメラがスポーン起動範囲に近づいたら新品を出現させる
            if (IsInsideSpawnZone(cam, spawnPosition))
            {
                SpawnEnemy();
                canSpawn = false;
            }
        }
    }

    // 複製元から新品の敵を生成して起動
    private void SpawnEnemy()
    {
        activeEnemy = Instantiate(spawnSource, spawnPosition, spawnRotation);
        activeEnemy.SetActive(true);
        activeEnemyBase = activeEnemy.GetComponent<EnemyBase>();
    }

    // 指定座標がスポーン起動範囲（カメラ視野 ＋ spawnMargin）内にあるか判定
    private bool IsInsideSpawnZone(Camera cam, Vector3 worldPos)
    {
        Vector3 camPos = cam.transform.position;
        float halfH = cam.orthographicSize;
        float halfW = halfH * cam.aspect;

        return Mathf.Abs(worldPos.x - camPos.x) <= (halfW + spawnMargin) &&
               Mathf.Abs(worldPos.y - camPos.y) <= (halfH + spawnMargin);
    }

    // 指定座標がリセット範囲（カメラ視野 ＋ despawnMargin）より外に出たか判定
    private bool IsOutsideDespawnZone(Camera cam, Vector3 worldPos)
    {
        Vector3 camPos = cam.transform.position;
        float halfH = cam.orthographicSize;
        float halfW = halfH * cam.aspect;

        return Mathf.Abs(worldPos.x - camPos.x) > (halfW + despawnMargin) ||
               Mathf.Abs(worldPos.y - camPos.y) > (halfH + despawnMargin);
    }

    // Sceneビュー上でスポーン位置を見やすく表示
    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.2f, 1f, 0.4f, 0.8f);
        Gizmos.DrawWireCube(transform.position, new Vector3(0.8f, 0.8f, 0f));
    }
}