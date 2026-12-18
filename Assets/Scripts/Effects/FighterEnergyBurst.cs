using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ファイター（昇竜拳・魔神拳）のフィニッシュで発生する、ショットガンと同質の鮮烈な
/// 「360°円状エネルギー爆発」の描画とダメージ・無敵発生を担当するエフェクトクラス。
/// 
/// 主な担当機能：
/// 1. 白芯球＋外殻発光円＋衝撃波リング＋全方位粒子バーストの円状エネルギー爆発演出
/// 2. 指定半径内の敵へ1回ずつダメージを与え、爆発ヒットによって敵の無敵時間を発生させる
/// =========================================================================================
/// </summary>
public class FighterEnergyBurst : MonoBehaviour
{
    private static Sprite cachedGlowSprite;
    private static Sprite cachedRingSprite;

    // 指定位置・半径・ダメージ・色で円状エネルギー爆発を発生させる
    public static void Spawn(
        Vector3 position,
        float radius,
        int damage,
        float hitStop,
        AttackProperty attackProperty,
        Color burstColor,
        Material additiveMat = null)
    {
        GameObject obj = new GameObject("FighterEnergyBurst");
        obj.transform.position = position;
        FighterEnergyBurst burst = obj.AddComponent<FighterEnergyBurst>();
        burst.Execute(radius, damage, hitStop, attackProperty, burstColor, additiveMat);
    }

    // 範囲ダメージ適用と円状エネルギー爆発演出の生成
    private void Execute(
        float radius,
        int damage,
        float hitStop,
        AttackProperty attackProperty,
        Color burstColor,
        Material additiveMat)
    {
        DealCircleDamage(radius, damage, hitStop, attackProperty, burstColor);
        BuildBurstVisuals(radius, burstColor, additiveMat);
        Destroy(gameObject, 0.45f);
    }

    // 円範囲内の敵に1回ずつヒットさせ、爆発側で敵の無敵時間を発生させる（-1f = 敵既定無敵）
    private void DealCircleDamage(float radius, int damage, float hitStop, AttackProperty attackProperty, Color burstColor)
    {
        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, radius);
        HashSet<EnemyBase> hitEnemies = new HashSet<EnemyBase>();
        Color sparkColor = Color.Lerp(burstColor, Color.white, 0.2f);

        foreach (var col in hits)
        {
            var enemy = col.GetComponent<EnemyBase>();
            if (enemy != null && !hitEnemies.Contains(enemy))
            {
                hitEnemies.Add(enemy);
                Vector2 effectPos = col.ClosestPoint(transform.position);
                enemy.TakeDamage(
                    damage,
                    hitStop: hitStop,
                    ignoreInvincible: true,
                    customInvincibleTime: -1f,
                    hitSourcePos: transform.position,
                    attackProperty: attackProperty,
                    hitEffectPos: effectPos,
                    effectColor: sparkColor
                );
            }
        }
    }

    // 白芯球・蒼外殻円・衝撃波リング・全方位粒子パーティクルを構築
    private void BuildBurstVisuals(float radius, Color burstColor, Material additiveMat)
    {
        Sprite glow = GetGlowSprite();
        Sprite ring = GetRingSprite();
        float diameter = radius * 2f;
        float duration = 0.22f;

        // 1. 外側の高彩度エネルギー円球
        GameObject outerObj = new GameObject("BurstOuter");
        outerObj.transform.SetParent(transform);
        outerObj.transform.localPosition = Vector3.zero;
        outerObj.transform.localScale = Vector3.one * (diameter * 0.2f);
        var outerSr = outerObj.AddComponent<SpriteRenderer>();
        outerSr.sprite = glow;
        outerSr.color = burstColor;
        outerSr.sortingOrder = 13;
        if (additiveMat != null) outerSr.sharedMaterial = additiveMat;

        // 2. 中心の真っ白な超発光コア円球
        GameObject coreObj = new GameObject("BurstCore");
        coreObj.transform.SetParent(transform);
        coreObj.transform.localPosition = Vector3.zero;
        coreObj.transform.localScale = Vector3.one * (diameter * 0.15f);
        var coreSr = coreObj.AddComponent<SpriteRenderer>();
        coreSr.sprite = glow;
        coreSr.color = Color.white;
        coreSr.sortingOrder = 14;
        if (additiveMat != null) coreSr.sharedMaterial = additiveMat;

        // 3. 外周へパッと広がる円状衝撃波リング
        GameObject ringObj = new GameObject("BurstRing");
        ringObj.transform.SetParent(transform);
        ringObj.transform.localPosition = Vector3.zero;
        ringObj.transform.localScale = Vector3.one * (diameter * 0.25f);
        var ringSr = ringObj.AddComponent<SpriteRenderer>();
        ringSr.sprite = ring;
        ringSr.color = Color.Lerp(burstColor, Color.white, 0.35f);
        ringSr.sortingOrder = 15;
        if (additiveMat != null) ringSr.sharedMaterial = additiveMat;

        Sequence seq = DOTween.Sequence();
        seq.Append(outerObj.transform.DOScale(Vector3.one * (diameter * 1.15f), duration * 0.32f).SetEase(Ease.OutExpo))
           .Join(coreObj.transform.DOScale(Vector3.one * (diameter * 0.72f), duration * 0.28f).SetEase(Ease.OutExpo))
           .Append(outerObj.transform.DOScale(Vector3.zero, duration * 0.68f).SetEase(Ease.InQuad))
           .Join(coreObj.transform.DOScale(Vector3.zero, duration * 0.55f).SetEase(Ease.InQuad))
           .Join(outerSr.DOFade(0f, duration * 0.68f))
           .Join(coreSr.DOFade(0f, duration * 0.55f))
           .SetLink(gameObject);

        ringObj.transform.DOScale(Vector3.one * (diameter * 1.35f), duration).SetEase(Ease.OutQuad).SetLink(gameObject);
        ringSr.DOFade(0f, duration).SetEase(Ease.InQuad).SetLink(gameObject);

        CreateRadialParticles(glow, radius, burstColor, additiveMat);
    }

    // 360°全方位へ散るエネルギー粒子パーティクルを構築
    private void CreateRadialParticles(Sprite glow, float radius, Color burstColor, Material additiveMat)
    {
        GameObject psObj = new GameObject("BurstParticles");
        psObj.transform.SetParent(transform);
        psObj.transform.localPosition = Vector3.zero;

        var ps = psObj.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 0.25f;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.14f, 0.26f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(radius * 3.0f, radius * 6.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.34f);
        main.startColor = Color.Lerp(burstColor, Color.white, 0.25f);

        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;
        emission.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, 18) });

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.1f;

        var sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f)));

        var texAnim = ps.textureSheetAnimation;
        texAnim.enabled = true;
        texAnim.mode = ParticleSystemAnimationMode.Sprites;
        texAnim.AddSprite(glow);

        var psRenderer = ps.GetComponent<ParticleSystemRenderer>();
        if (psRenderer != null)
        {
            psRenderer.sortingOrder = 15;
            if (additiveMat != null) psRenderer.sharedMaterial = additiveMat;
        }

        ps.Play(true);
    }

    // ぼかし発光円スプライト生成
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
                float alpha = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.32f, 1.0f, dist));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        tex.Apply();

        cachedGlowSprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
        return cachedGlowSprite;
    }

    // 衝撃波用円環リングスプライト生成
    private static Sprite GetRingSprite()
    {
        if (cachedRingSprite != null) return cachedRingSprite;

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
                float ringDist = Mathf.Abs(dist - 0.80f);
                float alpha = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.02f, 0.16f, ringDist));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        tex.Apply();

        cachedRingSprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
        return cachedRingSprite;
    }
}