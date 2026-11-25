using UnityEngine;
using Unity.Cinemachine;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// アーマーギアのサブLv3必殺技「ハイパー・メガ・キャノン」の演出・判定・カメラ揺れを統括するクラス。
/// 
/// 主な担当機能：
/// 1. 発射前の予兆演出（十字キラリーン閃光＋回転）の生成・制御
/// 2. 真っ白な極太芯＋シアン発光外殻・先端ヘッド・粒子パーティクルの超高速展開描画
/// 3. 壁貫通・OverlapBoxによる正確な指定回数（5ヒット）多段ダメージ判定
/// 4. CinemachineImpulseSourceを用いた照射中の画面振動演出
/// =========================================================================================
/// </summary>
public class HyperMegaCannon : MonoBehaviour
{
    private float beamLength = 22f;
    private float beamHeight = 1.8f;
    private float extendDuration = 0.05f;
    private float widenDuration = 0.07f;
    private float fireDuration = 1.5f;
    private int totalHitCount = 5;
    private int damagePerHit = 2;
    private float shakeAmplitude = 0.28f;
    private float facingDir = 1f;
    private Material additiveMat;

    private Transform pivotTransform;
    private SpriteRenderer outerBeamSr;
    private SpriteRenderer innerCoreSr;
    private SpriteRenderer muzzleFlashSr;
    private ParticleSystem beamParticles;

    private CinemachineImpulseSource impulseSource;
    private float fireTimer = 0f;
    private float hitInterval = 0.3f;
    private float hitTimer = 0f;
    private int remainingHits = 0;
    private float shakeTimer = 0f;
    private bool isFiring = false;
    private bool isShuttingDown = false;

    private float currentLength = 0f;
    private float currentWidthRatio = 0f;

    private static Sprite cachedBeamGradSprite;
    private static Sprite cachedGlowCircleSprite;

    // 外部（ArmorSubWeapon）からパラメータを受け取って初期化
    public void Setup(
        float length,
        float height,
        float extendTime,
        float widenTime,
        float duration,
        int hitCount,
        int damage,
        float shake,
        float dir,
        Material additiveMaterial)
    {
        beamLength = length;
        beamHeight = height;
        extendDuration = Mathf.Max(0.01f, extendTime);
        widenDuration = Mathf.Max(0.01f, widenTime);
        fireDuration = Mathf.Max(0.1f, duration);
        totalHitCount = Mathf.Max(1, hitCount);
        damagePerHit = damage;
        shakeAmplitude = shake;
        facingDir = (dir >= 0f) ? 1f : -1f;
        additiveMat = additiveMaterial;

        SetupCameraShake();
    }

    // 発射前隙の予兆演出（十字キラリーン＋ちょい回転）を銃口に再生
    public void PlayChargeTelegraph(float telegraphDuration)
    {
        Sprite glow = GetGlowCircleSprite();

        GameObject glintRoot = new GameObject("ChargeGlint");
        glintRoot.transform.SetParent(transform);
        glintRoot.transform.localPosition = Vector3.zero;
        glintRoot.transform.localScale = Vector3.zero;

        CreateGlintBar(glintRoot.transform, glow, new Vector3(1.8f, 0.14f, 1f), Color.white, 15);
        CreateGlintBar(glintRoot.transform, glow, new Vector3(0.14f, 1.8f, 1f), Color.white, 15);
        CreateGlintBar(glintRoot.transform, glow, new Vector3(2.4f, 0.28f, 1f), new Color(0.1f, 0.92f, 1f), 14);
        CreateGlintBar(glintRoot.transform, glow, new Vector3(0.28f, 2.4f, 1f), new Color(0.1f, 0.92f, 1f), 14);
        CreateGlintBar(glintRoot.transform, glow, new Vector3(0.65f, 0.65f, 1f), Color.white, 16);

        float halfTime = telegraphDuration * 0.5f;
        Sequence seq = DOTween.Sequence();
        seq.Append(glintRoot.transform.DOScale(Vector3.one * 1.15f, halfTime).SetEase(Ease.OutQuad))
           .Join(glintRoot.transform.DORotate(new Vector3(0f, 0f, 35f * facingDir), telegraphDuration, RotateMode.FastBeyond360).SetEase(Ease.OutQuad))
           .Insert(halfTime, glintRoot.transform.DOScale(Vector3.one * 0.25f, halfTime).SetEase(Ease.InQuad))
           .OnComplete(() =>
           {
               if (glintRoot != null) Destroy(glintRoot);
           });
    }

    // 予兆バーパーツの1本を生成
    private void CreateGlintBar(Transform parent, Sprite sprite, Vector3 scale, Color color, int order)
    {
        GameObject bar = new GameObject("Bar");
        bar.transform.SetParent(parent);
        bar.transform.localPosition = Vector3.zero;
        bar.transform.localScale = scale;

        var sr = bar.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingOrder = order;
        if (additiveMat != null) sr.sharedMaterial = additiveMat;
    }

    // ビーム照射開始（超高速で画面先へ伸びて極太に広がる）
    public void StartFiring()
    {
        if (isFiring || isShuttingDown) return;

        isFiring = true;
        fireTimer = 0f;
        remainingHits = totalHitCount;
        hitInterval = fireDuration / totalHitCount;
        hitTimer = 0.03f;
        shakeTimer = 0f;

        BuildBeamVisuals();
        TriggerShake(1.4f);
    }

    // 照射終了またはサブギア切替時の強制停止（細く収束して消滅）
    public void StopFiring()
    {
        if (isShuttingDown) return;

        isFiring = false;
        isShuttingDown = true;

        if (beamParticles != null)
        {
            beamParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        if (pivotTransform != null)
        {
            Sequence closeSeq = DOTween.Sequence();
            closeSeq.Append(DOTween.To(() => currentWidthRatio, x => currentWidthRatio = x, 0f, 0.1f).SetEase(Ease.InQuad))
                    .OnUpdate(ApplyBeamDimensions)
                    .OnComplete(() => Destroy(gameObject));
        }
        else
        {
            Destroy(gameObject);
        }
    }

    // 毎フレームの展開アニメーション・脈動・多段ヒット・画面揺れ更新
    void Update()
    {
        if (!isFiring || isShuttingDown) return;

        fireTimer += Time.deltaTime;

        // 横と縦の超高速展開
        currentLength = Mathf.Clamp01(fireTimer / extendDuration) * beamLength;
        currentWidthRatio = Mathf.Clamp01(fireTimer / widenDuration);
        ApplyBeamDimensions();

        // 多段ヒット（合計5ヒットを等間隔で壁貫通判定）
        if (remainingHits > 0)
        {
            hitTimer -= Time.deltaTime;
            if (hitTimer <= 0f)
            {
                PerformBeamHit();
                remainingHits--;
                hitTimer = hitInterval;
            }
        }

        // 照射中の継続画面揺れ
        shakeTimer -= Time.deltaTime;
        if (shakeTimer <= 0f)
        {
            TriggerShake(1f);
            shakeTimer = 0.08f;
        }
    }

    // ビーム本体の白芯・シアン外殻・銃口フラッシュ・粒子パーティクルを構築
    private void BuildBeamVisuals()
    {
        GameObject pivotObj = new GameObject("BeamPivot");
        pivotObj.transform.SetParent(transform);
        pivotObj.transform.localPosition = Vector3.zero;
        pivotObj.transform.localScale = new Vector3(facingDir, 1f, 1f);
        pivotTransform = pivotObj.transform;

        Sprite beamGrad = GetBeamGradientSprite();
        Sprite glowCircle = GetGlowCircleSprite();

        // 外側のシアン発光ビーム（ピボットを左端0,0.5にして右へ伸ばす）
        GameObject outerObj = new GameObject("OuterCyanBeam");
        outerObj.transform.SetParent(pivotTransform);
        outerObj.transform.localPosition = Vector3.zero;
        outerBeamSr = outerObj.AddComponent<SpriteRenderer>();
        outerBeamSr.sprite = beamGrad;
        outerBeamSr.color = new Color(0.05f, 0.90f, 1f, 0.92f);
        outerBeamSr.sortingOrder = 12;
        if (additiveMat != null) outerBeamSr.sharedMaterial = additiveMat;

        // 中心の極太ホワイトコア
        GameObject innerObj = new GameObject("InnerWhiteCore");
        innerObj.transform.SetParent(pivotTransform);
        innerObj.transform.localPosition = Vector3.zero;
        innerCoreSr = innerObj.AddComponent<SpriteRenderer>();
        innerCoreSr.sprite = beamGrad;
        innerCoreSr.color = Color.white;
        innerCoreSr.sortingOrder = 13;
        if (additiveMat != null) innerCoreSr.sharedMaterial = additiveMat;

        // 銃口のエネルギー発射球
        GameObject muzzleObj = new GameObject("MuzzleFlashOrb");
        muzzleObj.transform.SetParent(pivotTransform);
        muzzleObj.transform.localPosition = Vector3.zero;
        muzzleFlashSr = muzzleObj.AddComponent<SpriteRenderer>();
        muzzleFlashSr.sprite = glowCircle;
        muzzleFlashSr.color = Color.white;
        muzzleFlashSr.sortingOrder = 14;
        if (additiveMat != null) muzzleFlashSr.sharedMaterial = additiveMat;

        CreateBeamParticles();
        ApplyBeamDimensions();
    }

    // ビームの全長に沿って散るシアン粒子パーティクルを構築
    private void CreateBeamParticles()
    {
        GameObject psObj = new GameObject("BeamParticles");
        psObj.transform.SetParent(pivotTransform);
        psObj.transform.localPosition = new Vector3(beamLength * 0.5f, 0f, 0f);
        psObj.transform.localScale = Vector3.one;

        beamParticles = psObj.AddComponent<ParticleSystem>();
        beamParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = beamParticles.main;
        main.duration = fireDuration;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.30f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 6.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.28f);
        main.startColor = new Color(0.25f, 0.95f, 1f);

        var emission = beamParticles.emission;
        emission.enabled = true;
        emission.rateOverTime = 85f;

        var shape = beamParticles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(beamLength, beamHeight * 0.7f, 0.1f);

        var colorOverLife = beamParticles.colorOverLifetime;
        colorOverLife.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.1f, 0.9f, 1f), 1f) },
            new GradientAlphaKey[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) }
        );
        colorOverLife.color = new ParticleSystem.MinMaxGradient(grad);

        var texAnim = beamParticles.textureSheetAnimation;
        texAnim.enabled = true;
        texAnim.mode = ParticleSystemAnimationMode.Sprites;
        texAnim.AddSprite(GetGlowCircleSprite());

        var psRenderer = beamParticles.GetComponent<ParticleSystemRenderer>();
        if (psRenderer != null)
        {
            psRenderer.sortingOrder = 14;
            if (outerBeamSr != null && outerBeamSr.sharedMaterial != null)
            {
                psRenderer.sharedMaterial = outerBeamSr.sharedMaterial;
            }
        }

        beamParticles.Play(true);
    }

    // 現在の長さと太さ（エネルギー脈動込み）を各スプライトへ反映
    private void ApplyBeamDimensions()
    {
        float pulse = isFiring ? (1f + Mathf.Sin(Time.time * 48f) * 0.08f) : 1f;
        float actualHeight = beamHeight * currentWidthRatio * pulse;

        if (outerBeamSr != null)
        {
            outerBeamSr.transform.localScale = new Vector3(currentLength, actualHeight, 1f);
        }
        if (innerCoreSr != null)
        {
            innerCoreSr.transform.localScale = new Vector3(currentLength, actualHeight * 0.56f, 1f);
        }
        if (muzzleFlashSr != null)
        {
            float orbSize = actualHeight * 1.15f;
            muzzleFlashSr.transform.localScale = new Vector3(orbSize, orbSize, 1f);
        }
    }

    // 壁を貫通してビーム全域の敵へ1ヒット分のダメージを与える
    private void PerformBeamHit()
    {
        Vector2 boxSize = new Vector2(beamLength, beamHeight);
        Vector2 boxCenter = (Vector2)transform.position + new Vector2(facingDir * (beamLength * 0.5f), 0f);

        Collider2D[] hits = Physics2D.OverlapBoxAll(boxCenter, boxSize, 0f);
        foreach (var col in hits)
        {
            var enemy = col.GetComponent<EnemyBase>();
            if (enemy != null && enemy.CurrentHp > 0)
            {
                Vector2 effectPos = col.ClosestPoint(new Vector2(col.transform.position.x, transform.position.y));
                enemy.TakeDamage(
                    damagePerHit,
                    hitStop: 0f,
                    ignoreInvincible: true,
                    customInvincibleTime: -1f,
                    hitSourcePos: transform.position,
                    attackProperty: AttackProperty.GuardBreak,
                    hitEffectPos: effectPos
                );
            }
        }
    }

    // Cinemachine 3.x のカメラ振動コンポーネント（ImpulseSource＆Listener）を自動確保
    private void SetupCameraShake()
    {
        var cam = FindAnyObjectByType<CinemachineCamera>();
        if (cam != null && cam.GetComponent<CinemachineImpulseListener>() == null)
        {
            cam.gameObject.AddComponent<CinemachineImpulseListener>();
        }

        impulseSource = GetComponent<CinemachineImpulseSource>();
        if (impulseSource == null) impulseSource = gameObject.AddComponent<CinemachineImpulseSource>();

        impulseSource.ImpulseDefinition.ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Explosion;
        impulseSource.ImpulseDefinition.ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Uniform;
        impulseSource.ImpulseDefinition.ImpulseDuration = 0.16f;
    }

    // ランダム方向への短いカメラ振動インパルスを発生
    private void TriggerShake(float multiplier)
    {
        if (impulseSource == null || shakeAmplitude <= 0f) return;
        Vector3 dir = new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), 0f).normalized;
        impulseSource.GenerateImpulse(dir * (shakeAmplitude * multiplier));
    }

    // 上下側面が滑らかに溶け先端側が丸く尖るピボット左端(0, 0.5)のビームテクスチャを生成
    private static Sprite GetBeamGradientSprite()
    {
        if (cachedBeamGradSprite != null) return cachedBeamGradSprite;

        int w = 64;
        int h = 64;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        for (int y = 0; y < h; y++)
        {
            float dy = Mathf.Abs((y - (h - 1) * 0.5f) / ((h - 1) * 0.5f));
            float yAlpha = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.35f, 1.0f, dy));

            for (int x = 0; x < w; x++)
            {
                float u = (float)x / (w - 1);
                float tipAlpha = (u > 0.88f) ? Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.88f, 1.0f, u)) : 1f;
                float startAlpha = (u < 0.03f) ? Mathf.InverseLerp(0f, 0.03f, u) : 1f;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, yAlpha * tipAlpha * startAlpha));
            }
        }
        tex.Apply();

        cachedBeamGradSprite = Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0f, 0.5f), w);
        return cachedBeamGradSprite;
    }

    // 予兆星光・銃口フラッシュ・粒子用の純白ぼかし円スプライトを生成
    private static Sprite GetGlowCircleSprite()
    {
        if (cachedGlowCircleSprite != null) return cachedGlowCircleSprite;

        int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        float center = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - center) / center;
                float dy = (y - center) / center;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.35f, 1.0f, dist));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        tex.Apply();

        cachedGlowCircleSprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
        return cachedGlowCircleSprite;
    }
}