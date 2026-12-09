using UnityEngine;

/// <summary>
/// A one-shot burst of particles when something breaks: rubber bits for a popped balloon,
/// shards and a dust puff for a smashed pot. Built in code, so no prefab is needed; the
/// burst cleans itself up when its particles are gone.
///
/// Usage: BreakBurst.Spawn(BreakBurst.Style.Balloon, position, color, spriteRenderer);
/// </summary>
public static class BreakBurst
{
    public enum Style
    {
        None,
        Balloon, // Light rubber scraps flying out in every direction, plus a few white sparkles.
        Pot,     // Heavier shards thrown up and falling, plus a soft dust puff.
    }

    private static Material _material;

    /// <summary>Spawns the burst. 'drawnLike' (optional) puts it in front of that sprite.</summary>
    public static void Spawn(Style style, Vector3 position, Color color, SpriteRenderer drawnLike = null)
    {
        if (style == Style.None)
            return;

        var root = new GameObject($"BreakBurst_{style}");
        root.transform.position = position;

        int layer = drawnLike != null ? drawnLike.sortingLayerID : 0;
        int order = drawnLike != null ? drawnLike.sortingOrder + 1 : 10;

        if (style == Style.Balloon)
        {
            Burst(root.transform, "Scraps", color, Shade(color, 0.85f), count: 14,
                speed: new Vector2(3f, 6.5f), size: new Vector2(0.08f, 0.18f), life: new Vector2(0.45f, 0.75f),
                gravity: 1.2f, upwardBias: 0f, layer, order);
            Burst(root.transform, "Sparkles", Color.white, new Color(1f, 1f, 1f, 0.7f), count: 5,
                speed: new Vector2(1.5f, 3f), size: new Vector2(0.05f, 0.1f), life: new Vector2(0.25f, 0.4f),
                gravity: 0f, upwardBias: 0f, layer, order + 1);
        }
        else
        {
            Burst(root.transform, "Shards", color, Shade(color, 0.7f), count: 12,
                speed: new Vector2(3f, 6f), size: new Vector2(0.12f, 0.26f), life: new Vector2(0.7f, 1.0f),
                gravity: 3.2f, upwardBias: 3f, layer, order);
            Color dust = Color.Lerp(color, Color.white, 0.55f);
            dust.a = 0.55f;
            Burst(root.transform, "Dust", dust, new Color(dust.r, dust.g, dust.b, 0.3f), count: 7,
                speed: new Vector2(0.6f, 1.6f), size: new Vector2(0.35f, 0.6f), life: new Vector2(0.4f, 0.7f),
                gravity: -0.15f, upwardBias: 0.5f, layer, order - 1);
        }

        Object.Destroy(root, 2f);
    }

    /// <summary>
    /// The average visible color of a sprite (ignores transparent pixels). Works even when the
    /// texture isn't Read/Write enabled, by copying it to a tiny GPU texture first.
    /// Returns 'fallback' if it can't tell.
    /// </summary>
    public static Color AverageColor(SpriteRenderer sr, Color fallback)
    {
        if (sr == null || sr.sprite == null || sr.sprite.texture == null)
            return fallback;

        Sprite sprite = sr.sprite;
        Texture2D tex = sprite.texture;
        const int size = 16;

        RenderTexture previous = RenderTexture.active;
        RenderTexture rt = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32);
        var small = new Texture2D(size, size, TextureFormat.RGBA32, false);
        try
        {
            Rect r = sprite.textureRect; // Throws for tightly packed atlas sprites: then we use the fallback.
            Vector2 scale = new Vector2(r.width / tex.width, r.height / tex.height);
            Vector2 offset = new Vector2(r.x / tex.width, r.y / tex.height);
            Graphics.Blit(tex, rt, scale, offset);
            RenderTexture.active = rt;
            small.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            small.Apply();

            Color sum = Color.clear;
            float weight = 0f;
            foreach (Color c in small.GetPixels())
            {
                // Skip see-through pixels and the dark outline, so the color is the "body" color.
                if (c.a < 0.5f || c.maxColorComponent < 0.25f)
                    continue;
                sum += c;
                weight += 1f;
            }
            if (weight < 1f)
                return fallback;
            Color avg = sum / weight;
            avg.a = 1f;
            return avg * sr.color;
        }
        catch
        {
            return fallback;
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            Object.Destroy(small);
        }
    }

    // ------------------------------------------------------------------ Helpers

    private static void Burst(Transform parent, string name, Color a, Color b, int count,
        Vector2 speed, Vector2 size, Vector2 life, float gravity, float upwardBias, int layer, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.duration = 0.1f;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
        main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(a, b);
        main.gravityModifier = gravity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = count + 4;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.2f;

        if (upwardBias != 0f)
        {
            ParticleSystem.VelocityOverLifetimeModule vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.y = new ParticleSystem.MinMaxCurve(upwardBias, upwardBias);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        }

        ParticleSystem.RotationOverLifetimeModule rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-6f, 6f);

        // Shrink and fade out at the end, so nothing pops out of existence.
        ParticleSystem.SizeOverLifetimeModule sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.3f));

        ParticleSystem.ColorOverLifetimeModule colorOverLife = ps.colorOverLifetime;
        colorOverLife.enabled = true;
        var fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
        colorOverLife.color = fade;

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.material = Material;
        renderer.sortingLayerID = layer;
        renderer.sortingOrder = order;

        ps.Play();
    }

    private static Material Material
    {
        get
        {
            if (_material == null)
                _material = new Material(Shader.Find("Sprites/Default")) { name = "BreakBurst (runtime)" };
            return _material;
        }
    }

    private static Color Shade(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);
}
