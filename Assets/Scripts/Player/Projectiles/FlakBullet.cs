using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// アーマーギアのサブ武器（フルチャージ）で発射される重力を受ける対空・落下爆撃弾。
/// 
/// 主な担当機能：
/// 1. 上空へ高初速で打ち上がり、対空攻撃を行いつつ重力で放物線落下する
/// 2. 上空通過時の画面外消滅を防ぎ、敵・壁・地面への着弾時に即爆発する
/// =========================================================================================
/// </summary>
public class FlakBullet : ProjectileBase
{
    [Header("重力放物線・爆発設定")]
    [SerializeField] private GameObject explosionPrefab;
    [SerializeField] private float launchSpeed = 22f;
    [SerializeField] private float gravity = 32f;
    [SerializeField] private float explosionScale = 1.15f;

    private Vector2 currentVelocity;

    // 上方向へ勢いよく打ち上げる初期速度をセット
    public override void Launch(Vector2 direction)
    {
        speed = launchSpeed;
        currentVelocity = direction.normalized * launchSpeed;
        base.Launch(direction);
    }

    // 毎フレーム重力を加算し、移動方向・速度・弾の向きを放物線へ更新
    protected override void OnUpdate()
    {
        currentVelocity.y -= gravity * Time.deltaTime;

        if (currentVelocity.sqrMagnitude > 0.0001f)
        {
            moveDirection = currentVelocity.normalized;
            speed = currentVelocity.magnitude;
            float angle = Mathf.Atan2(moveDirection.y, moveDirection.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
        }
    }

    // 上空へ高く打ち上がった際は画面上端で消滅させず、左右・下方向のみ画面外判定する
    protected override bool IsOutOfScreen()
    {
        Camera cam = Camera.main;
        if (cam == null) return false;

        Vector3 camPos = cam.transform.position;
        float h = cam.orthographicSize;
        float w = h * cam.aspect;

        bool outX = Mathf.Abs(transform.position.x - camPos.x) > w + outOfScreenMargin;
        bool outBottom = (transform.position.y - camPos.y) < -(h + outOfScreenMargin);
        return outX || outBottom;
    }

    // 壁・地面接触時に爆発
    protected override void OnHitWall(RaycastHit2D hit)
    {
        Burst();
    }

    // 敵命中時に爆発
    protected override void OnHitEnemy(Collider2D enemyCol)
    {
        Burst();
    }

    // 爆風とSEを生成して消滅
    private void Burst()
    {
        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.PlaySE(SoundType.Explosion);
        }
        if (explosionPrefab != null)
        {
            GameObject exp = Instantiate(explosionPrefab, transform.position, Quaternion.identity);
            exp.transform.localScale = Vector3.one * explosionScale;
            var fe = exp.GetComponent<FighterExplosion>();
            if (fe != null) fe.SetAttackProperty(AttackProperty.Normal);
        }
        Destroy(gameObject);
    }
}