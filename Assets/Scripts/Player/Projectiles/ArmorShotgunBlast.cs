using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// アーマー×ファイター時の銃口エネルギー爆発ブラスト（エネルギーショットガン）の描画と判定を行うクラス。
/// 
/// 主な担当機能：
/// 1. 銃口位置と上下エイム角度に連動した、白芯＋黄緑先細り噴射および銃口上下トゲ閃光の生成
/// 2. 壁遮蔽を考慮した広範囲OverlapBoxによる即着ダメージ判定（AttackProperty.Normal）
/// 3. エネルギー粒子の飛散演出と短時間での自動フェード消滅
/// =========================================================================================
/// </summary>
public class ArmorShotgunBlast : MonoBehaviour
{
    private float range = 4.2f;
    private float width = 1.6f;
    private int damage = 3;
    private float hitStop = 0f;
    private float visualDuration = 0.14f;
    private Color outerColor = new Color(0.65f, 1f, 0.1f);
    private Material additiveMat;

    private static Sprite cachedBlastSprite;
    private static Sprite cachedSpikeSprite;
    private static Sprite cachedGlowSprite;

    // 発射パラメータを受け取り、壁チェック・範囲判定・エネルギー爆発演出を同時実行
    public void Fire(
        Vector2 origin,
        Vector2 shootDir,
        Vector2 attackerPos,
        float blastRange,
        float blastWidth,
        int blastDamage,
        float blastHitStop,
        float duration,
        Color blastColor,
        Material additiveMaterial,
        LayerMask groundLayer,
        bool pierceWall)
    {
        range = blastRange;
        width = blastWidth;
        damage = blastDamage;
        hitStop = blastHitStop;
        visualDuration = Mathf.Max(0.05f, duration);
        outerColor = blastColor;
        additiveMat = additiveMaterial;

        Vector2 dir = shootDir.normalized;
        float angleDeg = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;

        transform.position = origin;
        transform.rotation = Quaternion.Euler(0f, 0f, angleDeg);

        // 壁貫通しない場合は銃口から前方の壁までの距離で止める
        float actualRange = range;
        if (!pierceWall)
        {
            RaycastHit2D wallHit = Physics2D.Raycast(origin, dir, range, groundLayer);
            if (wallHit.collider != null)
            {
                actualRange = Mathf.Max(0.25f, wallHit.distance);
            }
        }

        DealBlastDamage(origin, dir, angleDeg, actualRange, attackerPos);
        BuildBlastVisuals(actualRange);

        Destroy(gameObject, visualDuration + 0.25f);
    }

    // 銃口前方の広範囲にいるすべての敵へ1回ずつダメージを与える
    private void DealBlastDamage(Vector2 origin, Vector2 dir, float angleDeg, float actualRange, Vector2 attackerPos)
    {
        Vector2 boxCenter = origin + dir * (actualRange * 0.5f);
        Vector2 boxSize = new Vector2(actualRange, width);

        Collider2D[] hits = Physics2D.OverlapBoxAll(boxCenter, boxSize, angleDeg);
        HashSet<EnemyBase> hitEnemies = new HashSet<EnemyBase>();

        foreach (var col in hits)
        {
            var enemy = col.GetComponent<EnemyBase>();
            if (enemy != null && !hitEnemies.Contains(enemy))
            {
                hitEnemies.Add(enemy);
                Vector2 effectPos = col.ClosestPoint(origin);
                enemy.TakeDamage(
                    damage,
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

    // 銃口の先細りエネルギー噴射と上下トゲ閃光・飛散粒子を構築してアニメーション再生
    private void BuildBlastVisuals(float actualRange)
    {
        Sprite blastSprite = GetBlastConeSprite();
        Sprite spikeSprite = GetSpikeSprite();
        Sprite glowSprite = GetGlowSprite();

        GameObject outerObj = new GameObject("BlastOuter");
        outerObj.transform.SetParent(transform);
        outerObj.transform.localPosition = Vector3.zero;
        outerObj.transform.localRotation = Quaternion.identity;
        var outerSr = outerObj.AddComponent<SpriteRenderer>();
        outerSr.sprite = blastSprite;
        outerSr.color = outerColor;
        outerSr.sortingOrder = 12;
        if (additiveMat != null) outerSr.sharedMaterial = additiveMat;

        GameObject coreObj = new GameObject("BlastCore");
        coreObj.transform.SetParent(transform);
        coreObj.transform.localPosition = Vector3.zero;
        coreObj.transform.localRotation = Quaternion.identity;
        var coreSr = coreObj.AddComponent<SpriteRenderer>();
        coreSr.sprite = blastSprite;
        coreSr.color = Color.white;
        coreSr.sortingOrder = 13;
        if (additiveMat != null) coreSr.sharedMaterial = additiveMat;

        outerObj.transform.localScale = new Vector3(0.1f, width * 0.3f, 1f);
        coreObj.transform.localScale = new Vector3(0.1f, width * 0.18f, 1f);

        Sequence seq = DOTween.Sequence();
        seq.Append(outerObj.transform.DOScale(new Vector3(actualRange, width, 1f), visualDuration * 0.3f).SetEase(Ease.OutExpo))
           .Join(coreObj.transform.DOScale(new Vector3(actualRange * 0.9f, width * 0.52f, 1f), visualDuration * 0.3f).SetEase(Ease.OutExpo))
           .Append(outerObj.transform.DOScaleY(0f, visualDuration * 0.7f).SetEase(Ease.InQuad))
           .Join(coreObj.transform.DOScaleY(0f, visualDuration * 0.7f).SetEase(Ease.InQuad))
           .Join(outerSr.DOFade(0f, visualDuration * 0.7f))
           .Join(coreSr.DOFade(0f, visualDuration * 0.7f))
           .SetLink(gameObject);

        float[] muzzleAngles = new float[] { 65f, 95f, 125f, -65f, -95f, -125f };
        foreach (float ang in muzzleAngles)
        {
            CreateMuzzleSpike(spikeSprite, ang, width * Random.Range(0.45f, 0.72f));
        }

        GameObject muzzleOrb = new GameObject("MuzzleOrb");
        muzzleOrb.transform.SetParent(transform);
        muzzleOrb.transform.localPosition = Vector3.zero;
        muzzleOrb.transform.localScale = Vector3.one * (width * 0.7f);
        var orbSr = muzzleOrb.AddComponent<SpriteRenderer>();
        orbSr.sprite = glowSprite;
        orbSr.color = Color.white;
        orbSr.sortingOrder = 14;
        if (additiveMat != null) orbSr.sharedMaterial = additiveMat;
        orbSr.DOFade(0f, visualDuration).SetLink(gameObject);
        muzzleOrb.transform.DOScale(Vector3.zero, visualDuration).SetEase(Ease.InQuad).SetLink(gameObject);

        CreateBlastParticles(glowSprite, actualRange);
    }

    // 銃口から上下へ飛び出すトゲ状スパークの1本を生成
    private void CreateMuzzleSpike(Sprite spikeSprite, float angleDeg, float length)
    {
        GameObject spike = new GameObject("MuzzleSpike");
        spike.transform.SetParent(transform);
        spike.transform.localPosition = Vector3.zero;
        spike.transform.localRotation = Quaternion.Euler(0f, 0f, angleDeg);
        spike.transform.localScale = new Vector3(0.05f, width * 0.25f, 1f);

        var sr = spike.AddComponent<SpriteRenderer>();
        sr.sprite = spikeSprite;
        sr.color = Color.Lerp(outerColor, Color.white, 0.25f);
        sr.sortingOrder = 12;
        if (additiveMat != null) sr.sharedMaterial = additiveMat;

        Sequence s = DOTween.Sequence();
        s.Append(spike.transform.DOScale(new Vector3(length, width * 0.22f, 1f), visualDuration * 0.25f).SetEase(Ease.OutQuad))
         .Append(spike.transform.DOScaleY(0f, visualDuration * 0.65f).SetEase(Ease.InQuad))
         .Join(sr.DOFade(0f, visualDuration * 0.65f))
         .SetLink(gameObject);
    }

    // 銃口から前方へ散る黄緑粒子パーティクルを構築
    private void CreateBlastParticles(Sprite glowSprite, float actualRange)
    {
        GameObject psObj = new GameObject("BlastParticles");
        psObj.transform.SetParent(transform);
        psObj.transform.localPosition = Vector3.zero;
        psObj.transform.localRotation = Quaternion.identity;

        var ps = psObj.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 0.2f;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.10f, 0.20f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(actualRange * 2.5f, actualRange * 4.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.26f);
        main.startColor = Color.Lerp(outerColor, Color.white, 0.2f);

        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;
        emission.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, 14) });

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 26f;
        shape.radius = 0.08f;
        shape.rotation = new Vector3(0f, 90f, 0f);

        var sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f)));

        var texAnim = ps.textureSheetAnimation;
        texAnim.enabled = true;
        texAnim.mode = ParticleSystemAnimationMode.Sprites;
        texAnim.AddSprite(glowSprite);

        var psRenderer = ps.GetComponent<ParticleSystemRenderer>();
        if (psRenderer != null)
        {
            psRenderer.renderMode = ParticleSystemRenderMode.Stretch;
            psRenderer.lengthScale = 2.5f;
            psRenderer.sortingOrder = 14;
            if (additiveMat != null) psRenderer.sharedMaterial = additiveMat;
        }

        ps.Play(true);
    }

    // 銃口左端ピボット(0, 0.5)・右端が弾頭のように尖るエネルギー噴射スプライトを生成
    private static Sprite GetBlastConeSprite()
    {
        if (cachedBlastSprite != null) return cachedBlastSprite;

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
                // 左端はやや丸み・右端(u=1)に向けて砲弾のように細く尖る輪郭
                float halfProfile = Mathf.Sqrt(Mathf.Clamp01(1f - u * u)) * 0.85f + 0.15f * (1f - u);
                float leftRound = (u < 0.08f) ? Mathf.Sqrt(u / 0.08f) : 1f;
                float edgeDist = ny / Mathf.Max(0.02f, halfProfile * leftRound);
                float alpha = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.35f, 1.0f, edgeDist));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        tex.Apply();

        cachedBlastSprite = Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0f, 0.5f), w);
        return cachedBlastSprite;
    }

    // 銃口上下のトゲトゲ閃光用の鋭角スプライトを生成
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

    // 銃口発光コア・粒子用のぼかし円スプライトを生成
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