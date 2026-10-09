using UnityEngine;
using DG.Tweening;

public class SwordCombat : MonoBehaviour
{
    [Header("コンボ設定")]
    [SerializeField] private float comboResetTime = 0.5f;
    [SerializeField] private float stepForwardForce = 0.15f;
    [SerializeField] private AttackHitbox hitbox; // ★当たり判定への参照

    private Animator anim;
    private IPlayerInput playerInput;
    private GearManager gearManager;
    private PlayerMover mover;

    private int comboStep = 0;
    private float comboTimer = 0f;

    void Awake()
    {
        anim = GetComponent<Animator>();
        playerInput = GetComponentInParent<IPlayerInput>();
        gearManager = GetComponentInParent<GearManager>();
        mover = GetComponentInParent<PlayerMover>();

        if (hitbox == null) hitbox = GetComponentInChildren<AttackHitbox>();

        if (gearManager != null)
        {
            gearManager.OnGearChanged += (gear) => CancelAttack();
        }
    }

    void Update()
    {
        if (comboStep > 0)
        {
            comboTimer -= Time.deltaTime;
            if (comboTimer <= 0f)
            {
                ResetCombo();
            }
        }

        if (playerInput != null && playerInput.AttackPressed)
        {
            PerformComboAttack();
        }
    }

    private void PerformComboAttack()
    {
        comboStep++;
        if (comboStep > 3) comboStep = 1;

        comboTimer = comboResetTime;

        anim.Play($"Sword_Slash{comboStep}", 0, 0f);

        // ★振った瞬間に当たり判定を一瞬ONにする！
        if (hitbox != null)
        {
            hitbox.Activate();
        }

        if (mover != null)
        {
            float dir = mover.FacingDirection;
            Transform playerRoot = mover.transform;
            playerRoot.DOKill(complete: true);
            playerRoot.DOPunchPosition(new Vector3(dir * stepForwardForce, 0f, 0f), 0.1f, vibrato: 1);
        }
    }

    public void ResetCombo()
    {
        comboStep = 0;
        if (hitbox != null) hitbox.Deactivate();
        anim.Play("Sword_Idle", 0, 0f);
    }

    public void CancelAttack()
    {
        comboStep = 0;
        comboTimer = 0f;
        if (hitbox != null) hitbox.Deactivate();
        if (anim != null) anim.Play("Sword_Idle", 0, 0f);
    }
}