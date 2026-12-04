using UnityEngine;
using Unity.Cinemachine; // Unity 6 Cinemachine

/// <summary>
/// ボス部屋の入り口に置き、侵入時にカメラ枠切り替え・シャッター閉鎖・ボス起動を行う
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class BossRoomTrigger : MonoBehaviour
{
    [Header("カメラ切り替え")]
    [SerializeField] private CinemachineConfiner2D confiner2D;  // CinemachineCameraのConfiner
    [SerializeField] private Collider2D bossCameraBounds;       // CameraBounds_Bossのコライダー

    [Header("シャッター（退路を塞ぐ壁）")]
    [SerializeField] private GameObject entranceShutter;        // 入り口を塞ぐ壁

    [Header("起動するボス")]
    [SerializeField] private SimpleBoss boss;

    private bool hasTriggered = false;

    void Awake()
    {
        GetComponent<Collider2D>().isTrigger = true;
        // シャッターは最初は開けておく（非表示）
        if (entranceShutter != null) entranceShutter.SetActive(false);
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (hasTriggered) return;

        // プレイヤーが入ってきたら発動！
        if (other.CompareTag("Player") || other.GetComponent<PlayerController>() != null)
        {
            hasTriggered = true;
            EnterBossRoom();
        }
    }

    private void EnterBossRoom()
    {
        Debug.Log("【ボス部屋突入！】カメラロック ＆ シャッター閉鎖！");

        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.PlayBGM(BGMType.Boss);
        }

        // 1. カメラの境界をボス部屋枠に切り替える！
        if (confiner2D != null && bossCameraBounds != null)
        {
            confiner2D.BoundingShape2D = bossCameraBounds;
            confiner2D.InvalidateBoundingShapeCache(); // キャッシュを即時再計算
        }

        // 2. シャッターを閉めて退路を断つ！
        if (entranceShutter != null)
        {
            entranceShutter.SetActive(true);
        }

        // 3. ボス起動！
        if (boss != null)
        {
            boss.ActivateBoss();
        }
    }
}