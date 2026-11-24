using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ファイターギアのサブ攻撃「気功弾」クラス。
/// セミ（高速・小・長射程）とフル（低速・大・短射程）の性能切り替え、
/// および二重発光の波動エネルギー球＋揺らめく気オーラ（ParticleSystem）による波動拳演出を担当。
/// =========================================================================================
/// </summary>
public class KiBullet : ProjectileBase
{
    [Header("【セミチャージ設定】")]
    [SerializeField] private float semiSpeed = 24f;
    [SerializeField] private int semiDamage = 2;
    [SerializeField] private float semiLifeTime = 1.5f;
    [SerializeField] private Vector2 semiVisualScale = new Vector2(0.46f, 0.38f);
    [SerializeField] private Color semiOuterColor = new Color(0.25f, 0.9f, 1f);

    [Header("【フルチャージ設定】")]
    [SerializeField] private float fullSpeed = 9f;
    [SerializeField] private int fullDamage = 4;
    [SerializeField] private float fullLifeTime = 0.6f;
    [SerializeField] private Vector2 fullVisualScale = new Vector2(0.90f, 0.76f);
    [SerializeField] private Color fullOuterColor = new Color(0.15f, 0.55f, 1f);

    [Header("波動オーラパーティクル（未設定時は自動生成）")]
    [SerializeField] private ParticleSystem auraParticles;
    [SerializeField] private Material auraParticleMaterial;

    private Material defaultParticleMat;
    private bool isFullChargeBullet = false;
    protected override AttackProperty BulletAttackProperty => isFullChargeBullet ? AttackProperty.GuardBreak : AttackProperty.Normal;
    protected override EffectType HitEffectType => EffectType.KiExplosion;

    // 初期マテリアルを退避してから基底初期化を実行
    protected override void Awake()
    {
        base.Awake();
        if (sr != null) defaultParticleMat = sr.sharedMaterial;
    }

    // 気功弾の発射初期化（波動拳風の丸エネルギー球と気オーラを適用）
    public void Launch(Vector2 direction, bool isFullCharge)
    {
        isFullChargeBullet = isFullCharge;

        Vector2 targetScale;
        Color outerColor;

        if (isFullCharge)
        {
            speed = fullSpeed;
            damage = fullDamage;
            lifeTime = fullLifeTime;
            bulletRadius = 0.35f;
            targetScale = fullVisualScale;
            outerColor = fullOuterColor;
            transform.position += new Vector3(0f, 0.15f, 0f);
        }
        else
        {
            speed = semiSpeed;
            damage = semiDamage;
            lifeTime = semiLifeTime;
            bulletRadius = 0.18f;
            targetScale = semiVisualScale;
            outerColor = semiOuterColor;
        }

        transform.localScale = new Vector3(targetScale.x, targetScale.y, 1f);
        SyncColliderSize(targetScale);

        base.Launch(direction);
        ApplyGlowVisuals(outerColor, Color.white, new Vector2(0.58f, 0.58f), enableTrail: false);
        InitContinuousTrail(0f);

        SetupAndPlayAuraParticles(outerColor, isFullCharge);
    }

    // 周囲で揺らめき後ろへ気の粒が散る波動オーラパーティクルを構築・再生
    private void SetupAndPlayAuraParticles(Color auraColor, bool isFullCharge)
    {
        if (auraParticles == null)
        {
            Transform existing = transform.Find("KiAuraParticles");
            if (existing != null)
            {
                auraParticles = existing.GetComponent<ParticleSystem>();
            }
            else
            {
                GameObject psObj = new GameObject("KiAuraParticles");
                psObj.transform.SetParent(transform);
                psObj.transform.localPosition = Vector3.zero;
                psObj.transform.localRotation = Quaternion.identity;
                psObj.transform.localScale = Vector3.one;
                auraParticles = psObj.AddComponent<ParticleSystem>();
            }
        }

        auraParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = auraParticles.main;
        auraParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        main.duration = 1f;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.14f, 0.24f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.46f);
        main.startColor = Color.Lerp(auraColor, Color.white, 0.25f);

        var emission = auraParticles.emission;
        emission.enabled = true;
        emission.rateOverTime = isFullCharge ? 60f : 42f;

        var shape = auraParticles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.28f;

        var noise = auraParticles.noise;
        noise.enabled = true;
        noise.strength = 0.7f;
        noise.frequency = 3.5f;
        noise.scrollSpeed = 2.0f;

        var colorOverLife = auraParticles.colorOverLifetime;
        colorOverLife.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new GradientColorKey[]
            {
                new GradientColorKey(Color.Lerp(auraColor, Color.white, 0.4f), 0f),
                new GradientColorKey(auraColor, 1f)
            },
            new GradientAlphaKey[]
            {
                new GradientAlphaKey(0.75f, 0f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        colorOverLife.color = new ParticleSystem.MinMaxGradient(grad);

        var sizeOverLife = auraParticles.sizeOverLifetime;
        sizeOverLife.enabled = true;
        AnimationCurve sizeCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.1f));
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

        var texAnim = auraParticles.textureSheetAnimation;
        texAnim.enabled = true;
        texAnim.mode = ParticleSystemAnimationMode.Sprites;
        if (texAnim.spriteCount == 0)
        {
            texAnim.AddSprite(GetGlowSprite());
        }

        var psRenderer = auraParticles.GetComponent<ParticleSystemRenderer>();
        if (psRenderer != null && sr != null)
        {
            Material psMat = (auraParticleMaterial != null) ? auraParticleMaterial : defaultParticleMat;
            if (psMat != null) psRenderer.sharedMaterial = psMat;
            psRenderer.sortingLayerID = sr.sortingLayerID;
            psRenderer.sortingOrder = sr.sortingOrder - 1;
        }

        auraParticles.Clear(true);
        auraParticles.Play(true);
    }

    // 盾に弾かれた際は気オーラを止めて跳弾する
    protected override void Deflect()
    {
        if (auraParticles != null) auraParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        base.Deflect();
    }
}