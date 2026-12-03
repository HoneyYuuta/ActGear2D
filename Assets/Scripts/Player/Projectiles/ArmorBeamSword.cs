using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// アーマー×ファイター時に銃口から展開される「ビームソード」クラス。
/// 
/// 主な担当機能：
/// 1. 銃口位置とエイム角度への追従、自律的な伸縮・収納・消滅制御
/// 2. 銃口根本から赤と白の鋭いスパークが激しく漏れ出すエネルギー噴出演出
/// 3. 壁遮蔽による刃先の自動ストップ制御
/// 4. 一定間隔での連続ヒット（Normal属性）および敵弾（EnemyBullet）の斬り消し
/// =========================================================================================
/// </summary>
public class ArmorBeamSword : MonoBehaviour
{
    private float maxLength = 4.5f;
    private float bladeWidth = 0.75f;
    private int damagePerHit = 2;
    private float hitInterval = 0.2f;
    private float hitStop = 0f;
    private float extendDuration = 0.12f;
    private float retractDuration = 0.12f;
    private Color outerColor = new Color(1f, 0.15f, 0.15f);
    private Material additiveMat;
    private LayerMask groundLayer;
    private bool pierceWall = false;

    private float currentExtendLength = 0f;
    private bool isRetracting = false;
    private float spikeEmitTimer = 0f;

    private SpriteRenderer outerBladeSr;
    private SpriteRenderer innerCoreSr;
    private SpriteRenderer muzzleOrbSr;
    private ParticleSystem bladeParticles;

    private readonly Dictionary<EnemyBase, float> enemyHitCooldowns = new Dictionary<EnemyBase, float>();

    private static Sprite cachedBladeSprite;
    private static Sprite cachedSpikeSprite;
    private static Sprite cachedGlowSprite;

    // 初期設定を行い、長さ0の状態から徐々に伸び始める
    public void Activate(
        float length,
        float width,
        int damage,
        float interval,
        float hitStopDuration,
        float extendTime,
        float retractTime,
        Color color,
        Material additiveMaterial,
        LayerMask wallLayer,
        bool canPierceWall)
    {
        maxLength = Mathf.Max(0.5f, length);
        bladeWidth = Mathf.Max(0.1f, width);
        damagePerHit = damage;
        hitInterval = Mathf.Max(0.05f, interval);
        hitStop = hitStopDuration;
        extendDuration = Mathf.Max(0.02f, extendTime);
        retractDuration = Mathf.Max(0.02f, retractTime);
        outerColor = color;
        additiveMat = additiveMaterial;
        groundLayer = wallLayer;
        pierceWall = canPierceWall;

        currentExtendLength = 0.05f;
        isRetracting = false;
        spikeEmitTimer = 0f;

        BuildBladeVisuals();
        UpdateBladeDimensions(currentExtendLength);
    }

    // 収納モードへ移行し、徐々に長さを縮めて消滅する
    public void StartRetract()
    {
        isRetracting = true;
        if (bladeParticles != null)
        {
            bladeParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    // 強制即時破棄（ダッシュキャンセル・ギアチェンジ用）
    public void ForceStopImmediate()
    {
        Destroy(gameObject);
    }

    // 銃側からの更新が途絶えても自律して縮小・破棄を行う
    void Update()
    {
        if (isRetracting)
        {
            float retractSpeed = maxLength / retractDuration;
            currentExtendLength = Mathf.MoveTowards(currentExtendLength, 0f, retractSpeed * Time.deltaTime);
            UpdateBladeDimensions(currentExtendLength);

            if (currentExtendLength <= 0.01f)
            {
                Destroy(gameObject);
            }
        }
    }

    // 毎フレーム銃口に追従しつつ、伸縮・壁制限・連続斬撃・弾消し・根本エネルギー漏れを更新
    public void UpdateSwordTransformAndHit(Vector2 origin, Vector2 dir, Vector2 attackerPos)
    {
        Vector2 normalizedDir = dir.normalized;
        float angleDeg = Mathf.Atan2(normalizedDir.y, normalizedDir.x) * Mathf.Rad2Deg;

        transform.position = origin;
        transform.rotation = Quaternion.Euler(0f, 0f, angleDeg);

        if (isRetracting) return;

        // 徐々に刃を伸ばす
        float extendSpeed = maxLength / extendDuration;
        currentExtendLength = Mathf.MoveTowards(currentExtendLength, maxLength, extendSpeed * Time.deltaTime);

        // 壁に遮られる場合は壁手前までの長さで描画・判定する
        float actualLength = currentExtendLength;
        if (!pierceWall)
        {
            RaycastHit2D wallHit = Physics2D.Raycast(origin, normalizedDir, currentExtendLength, groundLayer);
            if (wallHit.collider != null)
            {
                actualLength = Mathf.Max(0.15f, wallHit.distance);
            }
        }

        UpdateBladeDimensions(actualLength);
        CheckSwordHits(origin, normalizedDir, angleDeg, actualLength, attackerPos);
        UpdateMuzzleEnergyLeak();
    }

    // 銃口の根本から激しく溢れ出るトゲスパーク演出を継続生成
    private void UpdateMuzzleEnergyLeak()
    {
        spikeEmitTimer -= Time.deltaTime;
        if (spikeEmitTimer <= 0f)
        {
            spikeEmitTimer = Random.Range(0.035f, 0.055f);
            Sprite spikeSprite = GetSpikeSprite();

            float[] baseAngles = new float[] { 75f, 105f, -75f, -105f };
            float chosenAngle = baseAngles[Random.Range(0, baseAngles.Length)] + Random.Range(-20f, 20f);
            float spikeLength = bladeWidth * Random.Range(0.65f, 1.15f);

            CreateMuzzleSpike(spikeSprite, chosenAngle, spikeLength);
        }
    }

    // 銃口から飛び散るトゲスパークの1本を生成
    private void CreateMuzzleSpike(Sprite spikeSprite, float angleDeg, float length)
    {
        GameObject spike = new GameObject("LeakSpike");
        spike.transform.SetParent(transform);
        spike.transform.localPosition = Vector3.zero;
        spike.transform.localRotation = Quaternion.Euler(0f, 0f, angleDeg);
        spike.transform.localScale = new Vector3(0.05f, bladeWidth * 0.22f, 1f);

        var sr = spike.AddComponent<SpriteRenderer>();
        sr.sprite = spikeSprite;
        sr.color = Color.Lerp(outerColor, Color.white, Random.Range(0.15f, 0.45f));
        sr.sortingOrder = 13;
        if (additiveMat != null) sr.sharedMaterial = additiveMat;

        float duration = Random.Range(0.08f, 0.13f);
        Sequence s = DOTween.Sequence();
        s.Append(spike.transform.DOScale(new Vector3(length, bladeWidth * 0.18f, 1f), duration * 0.35f).SetEase(Ease.OutQuad))
         .Append(spike.transform.DOScaleY(0f, duration * 0.65f).SetEase(Ease.InQuad))
         .Join(sr.DOFade(0f, duration * 0.65f))
         .SetLink(gameObject)
         .OnComplete(() =>
         {
             if (spike != null) Destroy(spike);
         });
    }

    // 刃の範囲内の敵へ一定間隔でダメージを与え、敵弾を斬り消す
    private void CheckSwordHits(Vector2 origin, Vector2 dir, float angleDeg, float actualLength, Vector2 attackerPos)
    {
        if (actualLength < 0.2f) return;

        Vector2 boxCenter = origin + dir * (actualLength * 0.5f);
        Vector2 boxSize = new Vector2(actualLength, bladeWidth);

        Collider2D[] hits = Physics2D.OverlapBoxAll(boxCenter, boxSize, angleDeg);
        float now = Time.time;

        foreach (var col in hits)
        {
            var bullet = col.GetComponent<EnemyBullet>();
            if (bullet != null)
            {
                if (EffectManager.Instance != null)
                {
                    EffectManager.Instance.Play(EffectType.WallHit, bullet.transform.position, 0.8f);
                }
                Destroy(bullet.gameObject);
                continue;
            }

            var enemy = col.GetComponent<EnemyBase>();
            if (enemy != null && enemy.CurrentHp > 0)
            {
                if (!enemyHitCooldowns.TryGetValue(enemy, out float nextHitTime) || now >= nextHitTime)
                {
                    enemyHitCooldowns[enemy] = now + hitInterval;
                    Vector2 effectPos = col.ClosestPoint(origin);
                    enemy.TakeDamage(
                        damagePerHit,
                        hitStop: hitStop,
                        ignoreInvincible: false,
                        customInvincibleTime: -1f,
                        hitSourcePos: attackerPos,
                        attackProperty: AttackProperty.Normal,
                        hitEffectPos: effectPos
                    );
                }
            }
        }
    }

    // ビームソードの赤外殻・白芯・銃口光球・粒子を構築
    private void BuildBladeVisuals()
    {
        Sprite bladeSprite = GetBladeSprite();
        Sprite glowSprite = GetGlowSprite();

        GameObject outerObj = new GameObject("BladeOuter");
        outerObj.transform.SetParent(transform);
        outerObj.transform.localPosition = Vector3.zero;
        outerObj.transform.localRotation = Quaternion.identity;
        outerBladeSr = outerObj.AddComponent<SpriteRenderer>();
        outerBladeSr.sprite = bladeSprite;
        outerBladeSr.color = outerColor;
        outerBladeSr.sortingOrder = 12;
        if (additiveMat != null) outerBladeSr.sharedMaterial = additiveMat;

        GameObject innerObj = new GameObject("BladeCore");
        innerObj.transform.SetParent(transform);
        innerObj.transform.localPosition = Vector3.zero;
        innerObj.transform.localRotation = Quaternion.identity;
        innerCoreSr = innerObj.AddComponent<SpriteRenderer>();
        innerCoreSr.sprite = bladeSprite;
        innerCoreSr.color = Color.white;
        innerCoreSr.sortingOrder = 13;
        if (additiveMat != null) innerCoreSr.sharedMaterial = additiveMat;

        GameObject muzzleObj = new GameObject("BladeMuzzleOrb");
        muzzleObj.transform.SetParent(transform);
        muzzleObj.transform.localPosition = Vector3.zero;
        muzzleOrbSr = muzzleObj.AddComponent<SpriteRenderer>();
        muzzleOrbSr.sprite = glowSprite;
        muzzleOrbSr.color = Color.white;
        muzzleOrbSr.sortingOrder = 14;
        if (additiveMat != null) muzzleOrbSr.sharedMaterial = additiveMat;

        CreateBladeParticles(glowSprite);
    }

    // 刃および根本から赤いエネルギー粒が激しく散るパーティクルを構築
    private void CreateBladeParticles(Sprite glowSprite)
    {
        GameObject psObj = new GameObject("BladeParticles");
        psObj.transform.SetParent(transform);
        psObj.transform.localPosition = new Vector3(maxLength * 0.4f, 0f, 0f);
        psObj.transform.localRotation = Quaternion.identity;

        bladeParticles = psObj.AddComponent<ParticleSystem>();
        bladeParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = bladeParticles.main;
        main.duration = 1f;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.12f, 0.25f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2.0f, 6.0f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.26f);
        main.startColor = Color.Lerp(outerColor, Color.white, 0.2f);

        var emission = bladeParticles.emission;
        emission.enabled = true;
        emission.rateOverTime = 70f;

        var shape = bladeParticles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(maxLength, bladeWidth * 0.65f, 0.1f);

        var sizeOverLife = bladeParticles.sizeOverLifetime;
        sizeOverLife.enabled = true;
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f)));

        var texAnim = bladeParticles.textureSheetAnimation;
        texAnim.enabled = true;
        texAnim.mode = ParticleSystemAnimationMode.Sprites;
        texAnim.AddSprite(glowSprite);

        var psRenderer = bladeParticles.GetComponent<ParticleSystemRenderer>();
        if (psRenderer != null)
        {
            psRenderer.sortingOrder = 14;
            if (additiveMat != null) psRenderer.sharedMaterial = additiveMat;
        }

        bladeParticles.Play(true);
    }

    // 現在の長さとエネルギー脈動をスプライトに反映
    private void UpdateBladeDimensions(float length)
    {
        float pulse = isRetracting ? 1f : (1f + Mathf.Sin(Time.time * 42f) * 0.08f);
        float lengthRatio = Mathf.Clamp01(length / maxLength);
        float activeWidth = bladeWidth * pulse * Mathf.Lerp(0.35f, 1f, lengthRatio);

        if (outerBladeSr != null)
        {
            outerBladeSr.transform.localScale = new Vector3(length, activeWidth, 1f);
        }
        if (innerCoreSr != null)
        {
            innerCoreSr.transform.localScale = new Vector3(length * 0.94f, activeWidth * 0.52f, 1f);
        }
        if (muzzleOrbSr != null)
        {
            float orbSize = activeWidth * 0.95f;
            muzzleOrbSr.transform.localScale = new Vector3(orbSize, orbSize, 1f);
        }
    }

    // 鋭いビームサーベル形状のスプライトを生成
    private static Sprite GetBladeSprite()
    {
        if (cachedBladeSprite != null) return cachedBladeSprite;

        int w = 64;
        int h = 64;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        for (int y = 0; y < h; y++)
        {
            float ny = Mathf.Abs((y - (h - 1) * 0.5f) / ((h - 1) * 0.5f));
            for (int x = 0; x < w; x++)
            {
                float u = (float)x / (w - 1);
                float tipProfile = (u > 0.72f) ? Mathf.Lerp(1f, 0.02f, Mathf.InverseLerp(0.72f, 1f, u)) : 1f;
                float edgeDist = ny / tipProfile;
                float alpha = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.32f, 1.0f, edgeDist));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        tex.Apply();

        cachedBladeSprite = Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0f, 0.5f), w);
        return cachedBladeSprite;
    }

    // 銃口トゲスパーク用の鋭角スプライトを生成
    private static Sprite GetSpikeSprite()
    {
        if (cachedSpikeSprite != null) return cachedSpikeSprite;

        int w = 32;
        int h = 32;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        for (int y = 0; y < h; y++)
        {
            float ny = Mathf.Abs((y - (h - 1) * 0.5f) / ((h - 1) * 0.5f));
            for (int x = 0; x < w; x++)
            {
                float u = (float)x / (w - 1);
                float halfProfile = 1f - u;
                float edgeDist = ny / Mathf.Max(0.02f, halfProfile);
                float alpha = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.2f, 1.0f, edgeDist));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        tex.Apply();

        cachedSpikeSprite = Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0f, 0.5f), w);
        return cachedSpikeSprite;
    }

    // 銃口・粒子用のぼかし円スプライトを生成
    private static Sprite GetGlowSprite()
    {
        if (cachedGlowSprite != null) return cachedGlowSprite;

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

        cachedGlowSprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
        return cachedGlowSprite;
    }
}