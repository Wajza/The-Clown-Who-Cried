using UnityEngine;

/// <summary>
/// The look of Pip's Tear Burst: a bright flash at Pip, a shockwave ring that races out to the
/// burst's real radius (so the player sees what it reaches), a ring of sparkles riding the wave,
/// and teardrops flying out. Built in code, cleans itself up.
///
/// Usage: TearBurstVfx.Play(center, radius);  (TearGauge calls it when the burst goes off.)
/// </summary>
public static class TearBurstVfx
{
    private static readonly Color Tear = new Color(0.55f, 0.82f, 1f, 1f);
    private static readonly Color TearDeep = new Color(0.3f, 0.55f, 0.95f, 1f);
    private const int SortingOrder = 60; // In front of Pip and enemies.
    private static Material _material;

    public static void Play(Vector2 center, float radius)
    {
        var root = new GameObject("TearBurstVfx");
        root.transform.position = center;

        // 1. Flash at Pip.
        Particles(root.transform, "Flash", Color.white, new Color(0.8f, 0.92f, 1f, 0.8f), 4,
            speed: Vector2.zero, size: new Vector2(2f, 3f), life: new Vector2(0.15f, 0.22f), gravity: 0f, edge: false, radius: 0.1f);

        // 2. Sparkles riding the shockwave out to the burst radius.
        float waveTime = 0.35f;
        Particles(root.transform, "WaveSparkles", Color.white, Tear, 48,
            speed: new Vector2(radius / waveTime * 0.9f, radius / waveTime), size: new Vector2(0.12f, 0.25f),
            life: new Vector2(waveTime, waveTime * 1.1f), gravity: 0f, edge: true, radius: 0.3f);

        // 3. Teardrops flying out and falling.
        Particles(root.transform, "Teardrops", Tear, TearDeep, 22,
            speed: new Vector2(4f, 9f), size: new Vector2(0.15f, 0.3f), life: new Vector2(0.5f, 0.8f), gravity: 1.5f, edge: false, radius: 0.4f);

        // 4. The shockwave ring itself.
        var ring = new GameObject("Shockwave");
        ring.transform.SetParent(root.transform, false);
        ring.AddComponent<ShockwaveRing>().Init(radius, waveTime, Material, Tear, SortingOrder);

        Object.Destroy(root, 1.5f);
    }

    private static void Particles(Transform parent, string name, Color a, Color b, int count, Vector2 speed,
        Vector2 size, Vector2 life, float gravity, bool edge, float radius)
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
        shape.radius = radius;
        shape.radiusThickness = edge ? 0f : 1f;

        ParticleSystem.SizeOverLifetimeModule sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));

        ParticleSystem.ColorOverLifetimeModule colorOverLife = ps.colorOverLifetime;
        colorOverLife.enabled = true;
        var fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
        colorOverLife.color = fade;

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.material = Material;
        renderer.sortingOrder = SortingOrder;

        ps.Play();
    }

    private static Material Material
    {
        get
        {
            if (_material == null)
                _material = new Material(Shader.Find("Sprites/Default")) { name = "TearBurstVfx (runtime)" };
            return _material;
        }
    }
}
